using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MoviePickerApp.Data;
using MoviePickerApp.Models;
using System.Text.Json;

namespace MoviePickerApp.Services;

public class RoomService : IRoomService
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<RoomService> _logger;
    private const int DefaultVetoPoints = 3;
    private const int DefaultCountdownDuration = 30; // seconds
    
    // Lock for participant creation to prevent GUID collisions in high-concurrency scenarios
    private static readonly object _participantCreationLock = new object();

    public RoomService(ApplicationDbContext context, ILogger<RoomService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<RoomState> GetRoomStateAsync(Guid roomId)
    {
        var room = await _context.VotingRooms
            .Include(r => r.List)
            .Include(r => r.Participants)
            .Include(r => r.CastedVetos.Where(v => v.IsActive))
                .ThenInclude(v => v.Movie)
            .Include(r => r.RoomActions.OrderByDescending(a => a.OccurredAt).Take(20))
                .ThenInclude(a => a.Initiator)
            .FirstOrDefaultAsync(r => r.RoomId == roomId);

        if (room == null)
            throw new InvalidOperationException("Room not found");

        var currentCandidate = await GetCurrentCandidateAsync(roomId);
        var isWinner = await GetIsWinnerAsync(roomId);
        var countdown = await GetCountdownStateAsync(roomId);

        return new RoomState
        {
            RoomId = room.RoomId,
            ListName = room.List.Title,
            Participants = room.Participants
                .OrderBy(p => p.JoinedAt)
                .Select(p => new RoomParticipantDto
                {
                    ParticipantId = p.ParticipantId,
                    UserId = p.UserId,
                    DisplayName = p.DisplayName,
                    IsMaster = p.IsMaster,
                    VetoPointsRemaining = p.VetoPointsRemaining,
                    JoinedAt = p.JoinedAt
                }).ToList(),
            CurrentCandidate = currentCandidate,
            IsWinner = isWinner,
            IsCountdownActive = countdown.IsActive,
            CountdownEndsAt = countdown.EndsAt,
            CountdownDurationSeconds = DefaultCountdownDuration,
            DefaultVetoPoints = DefaultVetoPoints,
            RecentActions = room.RoomActions
                .Select(a => new RoomActionDto
                {
                    ActionId = a.ActionId,
                    ActionType = a.ActionType,
                    OccurredAt = a.OccurredAt,
                    InitiatorDisplayName = a.Initiator?.DisplayName,
                    Metadata = a.Metadata
                }).ToList()
        };
    }

    public async Task<RoomState> JoinRoomAsync(Guid roomId, string displayName, string? userId)
    {
        var room = await _context.VotingRooms
            .Include(r => r.Participants)
            .FirstOrDefaultAsync(r => r.RoomId == roomId);

        if (room == null)
        {
            // Room doesn't exist - auto-create it for better UX
            // This handles edge cases like bookmarked URLs to deleted rooms
            try
            {
                var newList = new MovieList
                {
                    ListId = Guid.NewGuid(),
                    OwnerId = userId ?? "guest",
                    Title = $"Room {roomId.ToString().Substring(0, 8)}",
                    CreatedAt = DateTime.UtcNow
                };
                _context.MovieLists.Add(newList);

                room = new VotingRoom
                {
                    RoomId = roomId,
                    ListId = newList.ListId,
                    RoomCode = roomId.ToString().Substring(0, 6).ToUpper(),
                    CreatedAt = DateTime.UtcNow,
                    IsActive = true
                };
                _context.VotingRooms.Add(room);
                await _context.SaveChangesAsync();
            }
            catch (Exception ex) when (ex is ArgumentException || ex.Message.Contains("same key has already been added"))
            {
                // Concurrency conflict - another connection already created this room
                // This is expected in high-concurrency scenarios (e.g., 10 users joining simultaneously)
                // ArgumentException from InMemory provider or similar from other providers
                // Just reload the room that was created by the other connection
                _logger.LogDebug(ex, "Room {RoomId} creation conflict - another thread created it first. Reloading.", roomId);
            }
            
            // Reload with includes (whether we created it or another connection did)
            room = await _context.VotingRooms
                .Include(r => r.Participants)
                .FirstAsync(r => r.RoomId == roomId);
        }

        // Check for existing participant by userId (registered users) or displayName (guests)
        RoomParticipant? participant = null;
        if (userId != null)
        {
            // Registered user: match by userId
            participant = room.Participants.FirstOrDefault(p => p.UserId == userId);
        }
        else
        {
            // Guest user: match by displayName in this room
            // NOTE: This is temporary until we implement unique display names globally
            participant = room.Participants.FirstOrDefault(p => p.DisplayName == displayName && p.UserId == null);
        }

        // Create new participant if doesn't exist
        if (participant == null)
        {
            // Use lock to prevent GUID collisions when multiple threads create participants simultaneously
            lock (_participantCreationLock)
            {
                // Double-check pattern: verify participant still doesn't exist after acquiring lock
                // CRITICAL: Query the database again, not the in-memory collection
                if (userId != null)
                {
                    // Registered user: check by userId
                    participant = _context.RoomParticipants
                        .FirstOrDefault(p => p.RoomId == roomId && p.UserId == userId);
                }
                else
                {
                    // Guest user: check by displayName AND null userId
                    participant = _context.RoomParticipants
                        .FirstOrDefault(p => p.RoomId == roomId && p.DisplayName == displayName && p.UserId == null);
                }
                
                if (participant == null)
                {
                    // Determine if should be master: first participant OR no existing master
                    var existingMaster = _context.RoomParticipants
                        .FirstOrDefault(p => p.RoomId == roomId && p.IsMaster);
                    var isFirstParticipant = existingMaster == null;
                    
                    participant = new RoomParticipant
                    {
                        ParticipantId = Guid.NewGuid(),
                        RoomId = roomId,
                        UserId = userId,
                        DisplayName = displayName,
                        IsMaster = isFirstParticipant,
                        VetoPointsRemaining = DefaultVetoPoints,
                        JoinedAt = DateTime.UtcNow
                    };

                    _context.RoomParticipants.Add(participant);
                    _context.SaveChanges(); // Synchronous within lock
                }
            }
        }
        // Else: participant already exists (rejoining), just return state

        await LogActionAsync(roomId, "ParticipantJoined", participant.ParticipantId);
        return await GetRoomStateAsync(roomId);
    }

    public async Task<RoomState> LeaveRoomAsync(Guid roomId, Guid participantId)
    {
        // Check if room still exists first (auto-created rooms might be deleted, edge case)
        var roomExists = await _context.VotingRooms.AnyAsync(r => r.RoomId == roomId);
        if (!roomExists)
        {
            // Room doesn't exist anymore - this is an edge case but not an error
            // Return a minimal "empty" room state to satisfy callers
            return new RoomState
            {
                RoomId = roomId,
                ListName = "Room Not Found",
                Participants = new List<RoomParticipantDto>(),
                CurrentCandidate = null,
                IsWinner = false,
                IsCountdownActive = false,
                CountdownEndsAt = null,
                DefaultVetoPoints = DefaultVetoPoints,
                RecentActions = new List<RoomActionDto>()
            };
        }

        var participant = await _context.RoomParticipants
            .FirstOrDefaultAsync(p => p.ParticipantId == participantId);

        if (participant == null)
        {
            // Participant doesn't exist - this is OK (idempotent operation)
            // Since room exists, we can safely return current state
            try
            {
                return await GetRoomStateAsync(roomId);
            }
            catch
            {
                // If somehow GetRoomStateAsync fails (race condition?), return minimal state
                return new RoomState
                {
                    RoomId = roomId,
                    ListName = "Room Found",
                    Participants = new List<RoomParticipantDto>(),
                    CurrentCandidate = null,
                    IsWinner = false,
                    IsCountdownActive = false,
                    CountdownEndsAt = null,
                    DefaultVetoPoints = DefaultVetoPoints,
                    RecentActions = new List<RoomActionDto>()
                };
            }
        }

        // If master is leaving, transfer role to oldest remaining participant
        // Note: This will be called by Hub when ALL connections for this participant disconnect
        if (participant.IsMaster)
        {
            var newMaster = await _context.RoomParticipants
                .Where(p => p.RoomId == roomId && p.ParticipantId != participantId)
                .OrderBy(p => p.JoinedAt)
                .FirstOrDefaultAsync();

            if (newMaster != null)
            {
                participant.IsMaster = false;
                newMaster.IsMaster = true;
            }
            else
            {
                participant.IsMaster = false;
            }
        }

        await _context.SaveChangesAsync();
        await LogActionAsync(roomId, "ParticipantLeft", participantId);

        // Return updated room state - wrap in try/catch for edge cases
        try
        {
            return await GetRoomStateAsync(roomId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not get room state after participant {ParticipantId} left room {RoomId}. Room may have been deleted.", participantId, roomId);
            // Return minimal state if room was deleted between checks (race condition)
            return new RoomState
            {
                RoomId = roomId,
                ListName = "Room Not Found",
                Participants = new List<RoomParticipantDto>(),
                CurrentCandidate = null,
                IsWinner = false,
                IsCountdownActive = false,
                CountdownEndsAt = null,
                DefaultVetoPoints = DefaultVetoPoints,
                RecentActions = new List<RoomActionDto>()
            };
        }
    }

    public async Task<RoomState> SpinWheelAsync(Guid roomId, Guid participantId)
    {
        await ValidateMasterAsync(roomId, participantId);

        var room = await _context.VotingRooms
            .Include(r => r.List)
                .ThenInclude(l => l.MovieListItems)
                    .ThenInclude(mli => mli.Movie)
            .FirstOrDefaultAsync(r => r.RoomId == roomId);

        if (room == null)
            throw new InvalidOperationException("Room not found");

        var movieIds = room.List.MovieListItems.Select(mli => mli.MovieId).ToList();
        if (!movieIds.Any())
            throw new InvalidOperationException("No movies in list");

        // Clear previous active vetoes (no refund)
        var previousVetoes = await _context.CastedVetos
            .Where(v => v.RoomId == roomId && v.IsActive)
            .ToListAsync();

        foreach (var veto in previousVetoes)
        {
            veto.IsActive = false;
        }

        // Select random movie
        var random = new Random();
        var selectedMovieId = movieIds[random.Next(movieIds.Count)];

        // Store selection in room metadata (we'll use RoomAction for this)
        await SetCurrentCandidateAsync(roomId, selectedMovieId, isWinner: false);

        await _context.SaveChangesAsync();
        await LogActionAsync(roomId, "WheelSpun", participantId, new { MovieId = selectedMovieId });

        return await GetRoomStateAsync(roomId);
    }

    public async Task<RoomState> CancelSpinAsync(Guid roomId, Guid participantId)
    {
        await ValidateMasterAsync(roomId, participantId);

        // Clear current candidate
        await SetCurrentCandidateAsync(roomId, null, isWinner: false);
        await _context.SaveChangesAsync();

        await LogActionAsync(roomId, "SpinCancelled", participantId);
        return await GetRoomStateAsync(roomId);
    }

    public async Task<RoomState> StartCountdownAsync(Guid roomId, Guid participantId, int durationSeconds)
    {
        await ValidateMasterAsync(roomId, participantId);

        var currentCandidate = await GetCurrentCandidateAsync(roomId);
        if (currentCandidate == null)
            throw new InvalidOperationException("Cannot start countdown: no candidate selected");

        var countdown = await GetCountdownStateAsync(roomId);
        if (countdown.IsActive)
            throw new InvalidOperationException("Cannot start countdown: countdown already active");

        // Check for active vetoes
        var activeVetoCount = await _context.CastedVetos
            .Where(v => v.RoomId == roomId && v.IsActive)
            .CountAsync();

        if (activeVetoCount > 0)
            throw new InvalidOperationException("Cannot start countdown: active vetoes must be cleared first");

        var endsAt = DateTime.UtcNow.AddSeconds(durationSeconds);
        await SetCountdownStateAsync(roomId, true, endsAt);
        await _context.SaveChangesAsync();

        await LogActionAsync(roomId, "CountdownStarted", participantId, new { DurationSeconds = durationSeconds, EndsAt = endsAt });
        return await GetRoomStateAsync(roomId);
    }

    public async Task<RoomState> CancelCountdownAsync(Guid roomId, Guid participantId)
    {
        await ValidateMasterAsync(roomId, participantId);

        await SetCountdownStateAsync(roomId, false, null);
        await _context.SaveChangesAsync();

        await LogActionAsync(roomId, "CountdownCancelled", participantId);
        return await GetRoomStateAsync(roomId);
    }

    public async Task<RoomState> CastVetoAsync(Guid roomId, Guid participantId)
    {
        var participant = await _context.RoomParticipants
            .FirstOrDefaultAsync(p => p.ParticipantId == participantId);

        if (participant == null)
            throw new InvalidOperationException("Participant not found");

        var currentCandidate = await GetCurrentCandidateAsync(roomId);
        if (currentCandidate == null)
            throw new InvalidOperationException("Cannot cast veto: no candidate selected");

        if (participant.VetoPointsRemaining <= 0)
            throw new InvalidOperationException("Cannot cast veto: no veto points remaining");

        var countdown = await GetCountdownStateAsync(roomId);
        var isPreemptive = !countdown.IsActive;

        // Decrement points
        participant.VetoPointsRemaining--;

        // Create veto record
        var veto = new CastedVeto
        {
            VetoId = Guid.NewGuid(),
            RoomId = roomId,
            ParticipantId = participantId,
            MovieId = currentCandidate.MovieId,
            VetoedAt = DateTime.UtcNow,
            IsPreemptive = isPreemptive,
            CandidateStateAtVeto = countdown.IsActive ? "countdown" : "candidate",
            IsActive = true
        };

        _context.CastedVetos.Add(veto);
        await _context.SaveChangesAsync();

        await LogActionAsync(roomId, "VetoCast", participantId, new { MovieId = currentCandidate.MovieId, IsPreemptive = isPreemptive });
        return await GetRoomStateAsync(roomId);
    }

    public async Task<RoomState> ResetVoteResultsAsync(Guid roomId, Guid participantId)
    {
        await ValidateMasterAsync(roomId, participantId);

        // Clear winner flag
        await SetCurrentCandidateAsync(roomId, (await GetCurrentCandidateAsync(roomId))?.MovieId, isWinner: false);

        // Get active vetoes for refund
        var activeVetoes = await _context.CastedVetos
            .Where(v => v.RoomId == roomId && v.IsActive)
            .ToListAsync();

        var refundDetails = new List<object>();

        foreach (var veto in activeVetoes)
        {
            veto.IsActive = false;
            veto.RefundedAt = DateTime.UtcNow;

            // Refund point (up to max)
            var vetoParticipant = await _context.RoomParticipants.FindAsync(veto.ParticipantId);
            if (vetoParticipant != null)
            {
                var oldPoints = vetoParticipant.VetoPointsRemaining;
                vetoParticipant.VetoPointsRemaining = Math.Min(vetoParticipant.VetoPointsRemaining + 1, DefaultVetoPoints);
                
                refundDetails.Add(new
                {
                    ParticipantId = veto.ParticipantId,
                    OldPoints = oldPoints,
                    NewPoints = vetoParticipant.VetoPointsRemaining
                });
            }
        }

        await _context.SaveChangesAsync();
        await LogActionAsync(roomId, "VoteResultsReset", participantId, new { Refunds = refundDetails });

        return await GetRoomStateAsync(roomId);
    }

    public async Task<RoomState> ResetRoomAsync(Guid roomId, Guid participantId)
    {
        await ValidateMasterAsync(roomId, participantId);

        // Clear candidate and winner
        await SetCurrentCandidateAsync(roomId, null, isWinner: false);

        // Stop countdown
        await SetCountdownStateAsync(roomId, false, null);

        // Clear active vetoes (no refund)
        var activeVetoes = await _context.CastedVetos
            .Where(v => v.RoomId == roomId && v.IsActive)
            .ToListAsync();

        foreach (var veto in activeVetoes)
        {
            veto.IsActive = false;
        }

        // Reset all participants to default points
        var participants = await _context.RoomParticipants
            .Where(p => p.RoomId == roomId)
            .ToListAsync();

        foreach (var p in participants)
        {
            p.VetoPointsRemaining = DefaultVetoPoints;
        }

        await _context.SaveChangesAsync();
        await LogActionAsync(roomId, "RoomReset", participantId);

        return await GetRoomStateAsync(roomId);
    }

    public async Task<RoomState> SetVetoPointsAsync(Guid roomId, Guid participantId, Guid targetParticipantId, int newPoints)
    {
        await ValidateMasterAsync(roomId, participantId);

        var target = await _context.RoomParticipants.FindAsync(targetParticipantId);
        if (target == null)
            throw new InvalidOperationException("Target participant not found");

        var oldPoints = target.VetoPointsRemaining;
        target.VetoPointsRemaining = newPoints;
        await _context.SaveChangesAsync();

        await LogActionAsync(roomId, "VetoPointsSet", participantId, new
        {
            TargetParticipantId = targetParticipantId,
            OldPoints = oldPoints,
            NewPoints = newPoints
        });

        return await GetRoomStateAsync(roomId);
    }

    public async Task<RoomState> TransferMasterAsync(Guid roomId, Guid participantId, Guid targetParticipantId)
    {
        await ValidateMasterAsync(roomId, participantId);

        var target = await _context.RoomParticipants.FindAsync(targetParticipantId);
        if (target == null)
            throw new InvalidOperationException("Target participant not found");

        var currentMaster = await _context.RoomParticipants.FindAsync(participantId);
        if (currentMaster == null)
            throw new InvalidOperationException("Current master not found");

        currentMaster.IsMaster = false;
        target.IsMaster = true;
        await _context.SaveChangesAsync();

        await LogActionAsync(roomId, "MasterTransferred", participantId, new
        {
            OldMasterId = participantId,
            NewMasterId = targetParticipantId
        });

        return await GetRoomStateAsync(roomId);
    }

    public async Task<RoomState> CompleteCountdownAsync(Guid roomId)
    {
        var countdown = await GetCountdownStateAsync(roomId);
        if (!countdown.IsActive)
            throw new InvalidOperationException("Cannot complete countdown: countdown not active");

        var activeVetoCount = await _context.CastedVetos
            .Where(v => v.RoomId == roomId && v.IsActive)
            .CountAsync();

        var isWinner = activeVetoCount == 0;
        var currentCandidate = await GetCurrentCandidateAsync(roomId);
        
        if (currentCandidate != null)
        {
            await SetCurrentCandidateAsync(roomId, currentCandidate.MovieId, isWinner);
        }

        await SetCountdownStateAsync(roomId, false, null);
        await _context.SaveChangesAsync();

        await LogActionAsync(roomId, "CountdownCompleted", null, new
        {
            MovieId = currentCandidate?.MovieId,
            MovieTitle = currentCandidate?.Title,
            IsWinner = isWinner,
            ActiveVetoes = activeVetoCount
        });

        return await GetRoomStateAsync(roomId);
    }

    #region Private Helper Methods

    private async Task ValidateMasterAsync(Guid roomId, Guid participantId)
    {
        var participant = await _context.RoomParticipants
            .FirstOrDefaultAsync(p => p.ParticipantId == participantId && p.RoomId == roomId);

        if (participant == null)
            throw new InvalidOperationException("Participant not found");

        if (!participant.IsMaster)
            throw new InvalidOperationException("Only the master can perform this action");
    }

    private async Task LogActionAsync(Guid roomId, string actionType, Guid? participantId, object? metadata = null)
    {
        var action = new RoomAction
        {
            ActionId = Guid.NewGuid(),
            RoomId = roomId,
            InitiatedBy = participantId,
            ActionType = actionType,
            OccurredAt = DateTime.UtcNow,
            Metadata = metadata != null ? JsonSerializer.Serialize(metadata) : null
        };

        _context.RoomActions.Add(action);
        await _context.SaveChangesAsync();
    }

    private async Task<RoomMovieDto?> GetCurrentCandidateAsync(Guid roomId)
    {
        // Get most recent WheelSpun action
        var lastSpin = await _context.RoomActions
            .Where(a => a.RoomId == roomId && a.ActionType == "WheelSpun")
            .OrderByDescending(a => a.OccurredAt)
            .FirstOrDefaultAsync();

        if (lastSpin == null || string.IsNullOrEmpty(lastSpin.Metadata))
            return null;

        // Check if it was cancelled
        var lastCancel = await _context.RoomActions
            .Where(a => a.RoomId == roomId && a.ActionType == "SpinCancelled")
            .OrderByDescending(a => a.OccurredAt)
            .FirstOrDefaultAsync();

        if (lastCancel != null && lastCancel.OccurredAt > lastSpin.OccurredAt)
            return null;

        // Check if room was reset
        var lastReset = await _context.RoomActions
            .Where(a => a.RoomId == roomId && (a.ActionType == "RoomReset"))
            .OrderByDescending(a => a.OccurredAt)
            .FirstOrDefaultAsync();

        if (lastReset != null && lastReset.OccurredAt > lastSpin.OccurredAt)
            return null;

        try
        {
            using var doc = JsonDocument.Parse(lastSpin.Metadata);
            if (doc.RootElement.TryGetProperty("MovieId", out var movieIdElement))
            {
                var movieIdStr = movieIdElement.GetString();
                if (movieIdStr != null && Guid.TryParse(movieIdStr, out var movieId))
                {
                    var movie = await _context.Movies.FindAsync(movieId);
                    if (movie != null)
                    {
                        return new RoomMovieDto
                        {
                            MovieId = movie.MovieId,
                            Title = movie.Title,
                            ReleaseYear = movie.ReleaseYear ?? 0,
                            PosterPath = movie.PreviewImageUrl,
                            Genres = movie.Genres,
                            Runtime = movie.Runtime
                        };
                    }
                }
            }
        }
        catch
        {
            return null;
        }

        return null;
    }

    private async Task SetCurrentCandidateAsync(Guid roomId, Guid? movieId, bool isWinner)
    {
        // We store this state via action metadata
        // The actual state is derived from actions, no database field needed
        // This method exists for consistency but doesn't need to do anything
        // beyond what SpinWheelAsync already does
        await Task.CompletedTask;
    }

    private async Task<bool> GetIsWinnerAsync(Guid roomId)
    {
        // Check most recent CountdownCompleted action
        var lastComplete = await _context.RoomActions
            .Where(a => a.RoomId == roomId && a.ActionType == "CountdownCompleted")
            .OrderByDescending(a => a.OccurredAt)
            .FirstOrDefaultAsync();

        if (lastComplete == null || string.IsNullOrEmpty(lastComplete.Metadata))
            return false;

        // Check if reset happened after
        var lastReset = await _context.RoomActions
            .Where(a => a.RoomId == roomId && (a.ActionType == "VoteResultsReset" || a.ActionType == "RoomReset"))
            .OrderByDescending(a => a.OccurredAt)
            .FirstOrDefaultAsync();

        if (lastReset != null && lastReset.OccurredAt > lastComplete.OccurredAt)
            return false;

        try
        {
            using var doc = JsonDocument.Parse(lastComplete.Metadata);
            if (doc.RootElement.TryGetProperty("IsWinner", out var isWinnerElement))
            {
                if (isWinnerElement.ValueKind == JsonValueKind.True)
                    return true;
                if (isWinnerElement.ValueKind == JsonValueKind.False)
                    return false;
                    
                // Fallback for string representation
                var strValue = isWinnerElement.GetString();
                if (bool.TryParse(strValue, out var parsedBool))
                    return parsedBool;
            }
        }
        catch
        {
            return false;
        }

        return false;
    }

    private async Task<(bool IsActive, DateTime? EndsAt)> GetCountdownStateAsync(Guid roomId)
    {
        // Check most recent countdown actions
        var lastCountdownAction = await _context.RoomActions
            .Where(a => a.RoomId == roomId && (a.ActionType == "CountdownStarted" || a.ActionType == "CountdownCancelled" || a.ActionType == "CountdownCompleted" || a.ActionType == "RoomReset"))
            .OrderByDescending(a => a.OccurredAt)
            .FirstOrDefaultAsync();

        if (lastCountdownAction == null)
            return (false, null);

        if (lastCountdownAction.ActionType == "CountdownStarted")
        {
            try
            {
                using var doc = JsonDocument.Parse(lastCountdownAction.Metadata ?? "{}");
                if (doc.RootElement.TryGetProperty("EndsAt", out var endsAtElement))
                {
                    if (endsAtElement.TryGetDateTime(out var endsAt))
                    {
                        return (true, endsAt);
                    }
                    
                    // Fallback: try parsing as string
                    var endsAtStr = endsAtElement.GetString();
                    if (endsAtStr != null && DateTime.TryParse(endsAtStr, out var parsedEndsAt))
                    {
                        return (true, parsedEndsAt);
                    }
                }
            }
            catch
            {
                return (false, null);
            }
        }

        return (false, null);
    }

    private async Task SetCountdownStateAsync(Guid roomId, bool isActive, DateTime? endsAt)
    {
        // State is stored via actions, this is handled by the calling methods
        await Task.CompletedTask;
    }

    #endregion
}
