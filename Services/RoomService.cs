using Microsoft.EntityFrameworkCore;
using MoviePickerApp.Data;
using MoviePickerApp.Models;
using System.Text.Json;

namespace MoviePickerApp.Services;

public class RoomService : IRoomService
{
    private readonly ApplicationDbContext _context;
    private const int DefaultVetoPoints = 3;
    private const int DefaultCountdownDuration = 30; // seconds

    public RoomService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<RoomState> GetRoomStateAsync(Guid roomId)
    {
        var room = await _context.VotingRooms
            .Include(r => r.List)
            .Include(r => r.Participants.Where(p => p.IsConnected))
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
                    IsConnected = p.IsConnected,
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
            throw new InvalidOperationException("Room not found");

        // Check for existing participant by userId
        RoomParticipant? participant = null;
        if (userId != null)
        {
            participant = room.Participants.FirstOrDefault(p => p.UserId == userId);
            if (participant != null)
            {
                // Rejoin - reactivate existing participant
                participant.IsConnected = true;
                participant.LastActivityAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                
                await LogActionAsync(roomId, "ParticipantJoined", participant.ParticipantId);
                return await GetRoomStateAsync(roomId);
            }
        }

        // New participant
        var isFirstParticipant = !room.Participants.Any(p => p.IsConnected);
        participant = new RoomParticipant
        {
            ParticipantId = Guid.NewGuid(),
            RoomId = roomId,
            UserId = userId,
            DisplayName = displayName,
            IsMaster = isFirstParticipant,
            VetoPointsRemaining = DefaultVetoPoints,
            JoinedAt = DateTime.UtcNow,
            LastActivityAt = DateTime.UtcNow,
            IsConnected = true
        };

        _context.RoomParticipants.Add(participant);
        await _context.SaveChangesAsync();

        await LogActionAsync(roomId, "ParticipantJoined", participant.ParticipantId);
        return await GetRoomStateAsync(roomId);
    }

    public async Task<RoomState> LeaveRoomAsync(Guid roomId, Guid participantId)
    {
        var participant = await _context.RoomParticipants
            .FirstOrDefaultAsync(p => p.ParticipantId == participantId);

        if (participant == null)
            throw new InvalidOperationException("Participant not found");

        participant.IsConnected = false;
        participant.LastActivityAt = DateTime.UtcNow;

        // If master is leaving, transfer role
        if (participant.IsMaster)
        {
            var newMaster = await _context.RoomParticipants
                .Where(p => p.RoomId == roomId && p.IsConnected && p.ParticipantId != participantId)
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

        return await GetRoomStateAsync(roomId);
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
        if (target == null || !target.IsConnected)
            throw new InvalidOperationException("Target participant must be active");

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
