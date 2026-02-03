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
    private readonly IRoomConnectionService? _connectionService;
    private readonly IRoomNotificationService? _notificationService;
    private readonly IRouletteAnimationService? _animationService;
    private readonly IServiceProvider _serviceProvider;
    private const int DefaultVetoPoints = 3;
    private const int DefaultCountdownDuration = 30; // seconds
    
    // Lock for participant creation to prevent GUID collisions in high-concurrency scenarios
    private static readonly object _participantCreationLock = new object();

    public RoomService(
        ApplicationDbContext context, 
        ILogger<RoomService> logger,
        IServiceProvider serviceProvider,
        IRoomConnectionService? connectionService = null,
        IRoomNotificationService? notificationService = null,
        IRouletteAnimationService? animationService = null)
    {
        _context = context;
        _logger = logger;
        _serviceProvider = serviceProvider;
        _connectionService = connectionService;
        _notificationService = notificationService;
        _animationService = animationService;
    }

    public async Task<RoomState> GetRoomStateAsync(Guid roomId)
    {
        var room = await _context.VotingRooms
            .Include(r => r.List)
            .Include(r => r.Participants)
            .Include(r => r.CastedVetos)
                .ThenInclude(v => v.Movie)
            .FirstOrDefaultAsync(r => r.RoomId == roomId);

        if (room == null)
            throw new InvalidOperationException("Room not found");

        // Filter active vetos in memory (SQLite doesn't support filtered includes)
        var activeVetos = room.CastedVetos.Where(v => v.IsActive).ToList();

        // Load recent actions with pagination support
        var recentActions = await _context.RoomActions
            .Where(a => a.RoomId == roomId)
            .OrderByDescending(a => a.OccurredAt)
            .Take(100) // Load last 100 actions initially
            .Include(a => a.Initiator)
            .ToListAsync();

        var currentCandidate = await GetCurrentCandidateAsync(roomId);
        var isWinner = await GetIsWinnerAsync(roomId);
        var countdown = await GetCountdownStateAsync(roomId);
        
        // Check animation service for real-time countdown state (overrides database check)
        var animationState = _animationService?.GetAnimationState(roomId);
        var isCountdownActive = animationState?.Countdown != null && animationState.Countdown.Phase != CountdownPhase.Idle;
        var countdownEndsAt = isCountdownActive ? countdown.EndsAt : null;
        
        // Get active veto for current candidate
        bool isCandidateVetoed = false;
        string? vetoedByDisplayName = null;
        Guid? vetoedByParticipantId = null;
        
        if (currentCandidate != null)
        {
            var activeVeto = activeVetos.FirstOrDefault(v => v.MovieId == currentCandidate.MovieId);
            if (activeVeto != null)
            {
                isCandidateVetoed = true;
                vetoedByParticipantId = activeVeto.ParticipantId;
                var vetoer = room.Participants.FirstOrDefault(p => p.ParticipantId == activeVeto.ParticipantId);
                vetoedByDisplayName = vetoer?.DisplayName;
            }
        }
        
        // Load all movies from the list for roulette display
        // CRITICAL: Order by AddedAt to ensure deterministic order across all clients
        var availableMovies = await _context.MovieListItems
            .Where(item => item.MovieListId == room.ListId)
            .OrderBy(item => item.AddedAt)  // Deterministic ordering for sync
            .Include(item => item.Movie)
            .Select(item => new RoomMovieDto
            {
                MovieId = item.Movie.MovieId,
                Title = item.Movie.Title,
                ReleaseYear = item.Movie.ReleaseYear,
                PosterPath = item.Movie.PreviewImageUrl,
                Genres = item.Movie.Genres,
                Runtime = item.Movie.Runtime,
                Tagline = item.Movie.Tagline,
                Overview = item.Movie.Description,
                VoteAverage = item.Movie.VoteAverage.HasValue ? (decimal?)item.Movie.VoteAverage.Value : null,
                ImdbId = item.Movie.ImdbId
            })
            .ToListAsync();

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
                    JoinedAt = p.JoinedAt,
                    IsConnected = _connectionService?.IsParticipantConnected(p.ParticipantId) ?? false
                }).ToList(),
            CurrentCandidate = currentCandidate,
            IsCandidateVetoed = isCandidateVetoed,
            VetoedByDisplayName = vetoedByDisplayName,
            VetoedByParticipantId = vetoedByParticipantId,
            IsWinner = isWinner,
            IsCountdownActive = isCountdownActive,
            CountdownEndsAt = countdownEndsAt,
            CountdownDurationSeconds = DefaultCountdownDuration,
            DefaultVetoPoints = DefaultVetoPoints,
            AvailableMovies = availableMovies,
            RecentActions = recentActions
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
    
    public async Task<List<RoomActionDto>> GetOlderActionsAsync(Guid roomId, DateTime beforeTime, int count)
    {
        var actions = await _context.RoomActions
            .Where(a => a.RoomId == roomId && a.OccurredAt < beforeTime)
            .OrderByDescending(a => a.OccurredAt)
            .Take(count)
            .Include(a => a.Initiator)
            .ToListAsync();
        
        return actions.Select(a => new RoomActionDto
        {
            ActionId = a.ActionId,
            ActionType = a.ActionType,
            OccurredAt = a.OccurredAt,
            InitiatorDisplayName = a.Initiator?.DisplayName,
            Metadata = a.Metadata
        }).ToList();
    }

    public async Task<RoomState> JoinRoomAsync(Guid roomId, string displayName, string? userId, string connectionId)
    {
        // Clear tracked entities to prevent stale data from being saved
        _context.ChangeTracker.Clear();
        
        var room = await _context.VotingRooms
            .Include(r => r.Participants)
            .FirstOrDefaultAsync(r => r.RoomId == roomId);

        if (room == null)
        {
            // Room doesn't exist - create it
            // In 1:1 architecture, roomId IS the listId - verify list exists
            try
            {
                var list = await _context.MovieLists.FindAsync(roomId);
                if (list == null)
                {
                    throw new InvalidOperationException($"List {roomId} not found. Cannot create room for nonexistent list.");
                }

                room = new VotingRoom
                {
                    RoomId = roomId,      // RoomId = ListId (1:1 relationship)
                    ListId = roomId,      // Both are the same GUID
                    RoomCode = roomId.ToString().Substring(0, 6).ToUpper(),
                    CreatedAt = DateTime.UtcNow,
                    IsActive = true
                };
                _context.VotingRooms.Add(room);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("FOREIGN KEY constraint failed") == true)
            {
                // Foreign key constraint failed - the MovieList doesn't exist
                // Remove the room from context to prevent further issues
                if (room != null)
                {
                    _context.VotingRooms.Remove(room);
                }
                throw new InvalidOperationException($"List {roomId} not found. Cannot create room for nonexistent list.", ex);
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
                    // Determine if should be master:
                    // 1. No existing participants at all, OR
                    // 2. There's an existing master but they're not connected
                    var existingParticipants = _context.RoomParticipants
                        .Where(p => p.RoomId == roomId)
                        .ToList();
                    
                    // If no connection service, treat all participants as connected (backwards compatibility for tests)
                    var connectedParticipants = existingParticipants
                        .Where(p => _connectionService == null || _connectionService.IsParticipantConnected(p.ParticipantId))
                        .ToList();
                    
                    var hasConnectedMaster = connectedParticipants.Any(p => p.IsMaster);
                    var shouldBecomeMaster = !hasConnectedMaster;
                    
                    participant = new RoomParticipant
                    {
                        ParticipantId = Guid.NewGuid(),
                        RoomId = roomId,
                        UserId = userId,
                        DisplayName = displayName,
                        IsMaster = shouldBecomeMaster,
                        VetoPointsRemaining = DefaultVetoPoints,
                        JoinedAt = DateTime.UtcNow
                    };

                    _context.RoomParticipants.Add(participant);
                    _context.SaveChanges(); // Synchronous within lock
                    
                    if (shouldBecomeMaster)
                    {
                        _logger.LogInformation("New participant {ParticipantId} ({DisplayName}) became master in room {RoomId} (no connected master)", 
                            participant.ParticipantId, displayName, roomId);
                    }
                }
            }
        }
        else
        {
            // Participant already exists (rejoining)
            // Update display name in case it changed since last join
            if (participant.DisplayName != displayName)
            {
                participant.DisplayName = displayName;
                await _context.SaveChangesAsync();
                _logger.LogInformation("Updated display name for rejoining participant {ParticipantId} to '{DisplayName}'", 
                    participant.ParticipantId, displayName);
            }
            
            // If rejoining and no connected master exists, make this participant the master
            var otherParticipants = _context.RoomParticipants
                .Where(p => p.RoomId == roomId && p.ParticipantId != participant.ParticipantId)
                .ToList();
            
            // If no connection service, treat all participants as connected (backwards compatibility for tests)
            var connectedOthers = otherParticipants
                .Where(p => _connectionService == null || _connectionService.IsParticipantConnected(p.ParticipantId))
                .ToList();
            
            var hasOtherConnectedMaster = connectedOthers.Any(p => p.IsMaster);
            
            if (!hasOtherConnectedMaster && !participant.IsMaster)
            {
                // Clear master from any disconnected participants
                foreach (var p in otherParticipants.Where(p => p.IsMaster))
                {
                    p.IsMaster = false;
                }
                
                participant.IsMaster = true;
                await _context.SaveChangesAsync();
                _logger.LogInformation("Rejoining participant {ParticipantId} ({DisplayName}) became master in room {RoomId} (no other connected master)", 
                    participant.ParticipantId, displayName, roomId);
            }
        }

        // Register this connection with the connection service
        _connectionService?.AddConnection(connectionId, roomId, participant.ParticipantId);

        await LogActionAsync(roomId, "ParticipantJoined", participant.ParticipantId);
        
        var roomState = await GetRoomStateAsync(roomId);
        
        // Notify all subscribers of the updated room state
        if (_notificationService != null)
        {
            await _notificationService.NotifyRoomStateChangedAsync(roomId, roomState);
        }
        
        return roomState;
    }

    public async Task<RoomState> LeaveRoomAsync(Guid roomId, Guid participantId, string connectionId)
    {
        // Clear tracked entities to prevent stale data from being saved
        _context.ChangeTracker.Clear();
        
        // Remove this connection from the connection service
        _connectionService?.RemoveConnection(connectionId);
        
        // CRITICAL: Check if participant has already reconnected (race condition during rapid F5)
        // If they've reconnected, abort leave - this is just a transient disconnect
        var hasReconnected = _connectionService?.IsParticipantConnected(participantId) ?? false;
        if (hasReconnected)
        {
            _logger.LogInformation(
                "Participant {ParticipantId} reconnected before leave completed - aborting leave operation for connection {ConnectionId}",
                participantId, connectionId);
            return await GetRoomStateAsync(roomId);
        }
        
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

        // If master is leaving, transfer role to oldest remaining CONNECTED participant
        // Note: This will be called by Hub when ALL connections for this participant disconnect
        if (participant.IsMaster)
        {
            // Get all potential successors (not the leaving participant)
            var candidates = await _context.RoomParticipants
                .Where(p => p.RoomId == roomId && p.ParticipantId != participantId)
                .OrderBy(p => p.JoinedAt)
                .ToListAsync();

            // Filter to only connected participants
            // If no connection service, treat all participants as connected (backwards compatibility for tests)
            var connectedCandidates = candidates
                .Where(p => _connectionService == null || _connectionService.IsParticipantConnected(p.ParticipantId))
                .ToList();

            var newMaster = connectedCandidates.FirstOrDefault();

            participant.IsMaster = false;

            if (newMaster != null)
            {
                newMaster.IsMaster = true;
                _logger.LogInformation("Master role transferred from {OldMaster} to {NewMaster} in room {RoomId}", 
                    participant.ParticipantId, newMaster.ParticipantId, roomId);
            }
            else
            {
                _logger.LogInformation("No connected participants to transfer master role to in room {RoomId}", roomId);
            }
        }

        await _context.SaveChangesAsync();
        await LogActionAsync(roomId, "ParticipantLeft", participantId);

        // Return updated room state - wrap in try/catch for edge cases
        try
        {
            var roomState = await GetRoomStateAsync(roomId);
            
            // Notify all subscribers of the updated room state
            if (_notificationService != null)
            {
                await _notificationService.NotifyRoomStateChangedAsync(roomId, roomState);
            }
            
            return roomState;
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

        // Block spin during countdown
        var animState = _animationService?.GetAnimationState(roomId);
        if (animState?.Countdown != null && animState.Countdown.Phase != CountdownPhase.Idle)
            throw new InvalidOperationException("Cannot spin during countdown");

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
        
        // Clear previous candidate when starting new spin (but don't broadcast yet)
        // Candidate will be set by animation completion callback
        await SetCurrentCandidateAsync(roomId, null, isWinner: false);

        // Select random movie
        var random = new Random();
        var selectedMovieId = movieIds[random.Next(movieIds.Count)];

        // Calculate target position for animation (movie index in ordered list)
        var orderedMovies = room.List.MovieListItems
            .OrderBy(m => m.AddedAt)
            .Select(m => m.MovieId)
            .ToList();
        var targetIndex = orderedMovies.IndexOf(selectedMovieId);
        
        // Get current animation position to ensure forward spin
        var currentState = _animationService?.GetAnimationState(roomId);
        var currentPos = currentState?.Position ?? 0.0;
        var movieCount = orderedMovies.Count;
        
        // Calculate target with wrapping - always spin forward
        double targetPosition = targetIndex;
        var normalizedCurrent = currentPos % movieCount;
        
        // If target is behind current position, add full cycle to spin forward
        if (targetIndex <= normalizedCurrent)
        {
            targetPosition = currentPos - normalizedCurrent + targetIndex + movieCount;
        }
        else
        {
            targetPosition = currentPos - normalizedCurrent + targetIndex;
        }
        
        // Start spin animation (3.8 seconds to target)
        // Capture services and provider in local variables to avoid closure issues
        var notificationSvc = _notificationService;
        var logger = _logger;
        var serviceProvider = _serviceProvider;
        var spinParticipantId = participantId; // Capture for callback
        
        _logger.LogInformation("About to register callback - notificationSvc null: {NotifNull}, logger null: {LoggerNull}, serviceProvider null: {SpNull}", 
            notificationSvc == null, logger == null, serviceProvider == null);
        
        _animationService?.StartSpinAnimation(
            roomId, 
            targetPosition, 
            durationMs: 3800,
            selectedMovieId: selectedMovieId,
            onComplete: async (landedPosition) =>
            {
                try
                {
                    // Calculate which movie the animation actually landed on
                    var movieCount = orderedMovies.Count;
                    var movieIndex = ((landedPosition % movieCount) + movieCount) % movieCount;
                    var actualMovieId = orderedMovies[movieIndex];
                    
                    // Check for null services
                    if (notificationSvc == null)
                    {
                        logger?.LogError("NotificationService is null in spin complete callback for room {RoomId}", roomId);
                        return;
                    }
                    
                    if (serviceProvider == null)
                    {
                        logger?.LogError("ServiceProvider is null in spin complete callback for room {RoomId}", roomId);
                        return;
                    }
                    
                    // Log the WheelSpun action now that we know the final result
                    using (var scope = serviceProvider.CreateScope())
                    {
                        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                        
                        // Deactivate any active vetoes for the previous candidate (new spin = fresh start)
                        var activeVetoes = await context.CastedVetos
                            .Where(v => v.RoomId == roomId && v.IsActive)
                            .ToListAsync();
                        foreach (var veto in activeVetoes)
                        {
                            veto.IsActive = false;
                        }
                        
                        var action = new RoomAction
                        {
                            RoomId = roomId,
                            InitiatedBy = spinParticipantId,
                            ActionType = "WheelSpun",
                            OccurredAt = DateTime.UtcNow,
                            Metadata = JsonSerializer.Serialize(new { MovieId = actualMovieId }),
                            TargetMovieId = actualMovieId
                        };
                        context.RoomActions.Add(action);
                        await context.SaveChangesAsync();
                    }
                    
                    // Get updated room state and broadcast using ORIGINAL notification service
                    // CRITICAL: notificationSvc is already the original instance, so this is safe
                    using (var broadcastScope = serviceProvider.CreateScope())
                    {
                        var roomService = broadcastScope.ServiceProvider.GetRequiredService<IRoomService>();
                        var updatedState = await roomService.GetRoomStateAsync(roomId);
                        // Use original notificationSvc instance (preserves connection tracking)
                        await notificationSvc.NotifyRoomStateChangedAsync(roomId, updatedState);
                    }
                }
                catch (Exception ex)
                {
                    logger?.LogError(ex, "Exception in spin complete callback for room {RoomId}, position {Position}", roomId, landedPosition);
                }
            });
        
        _logger.LogInformation(
            "Starting spin animation for room {RoomId}: {CurrentPos:F2} → {TargetPos:F2} (movie index {MovieIndex})",
            roomId, currentPos, targetPosition, targetIndex);

        // Don't log WheelSpun action yet - wait for animation to complete and log in callback with final result
        await _context.SaveChangesAsync();

        // Return current state (without candidate)
        return await GetRoomStateAsync(roomId);
    }

    public async Task<RoomState> CancelSpinAsync(Guid roomId, Guid participantId)
    {
        await ValidateMasterAsync(roomId, participantId);

        // Block spin cancel during countdown
        var animState = _animationService?.GetAnimationState(roomId);
        if (animState?.Countdown != null && animState.Countdown.Phase != CountdownPhase.Idle)
            throw new InvalidOperationException("Cannot cancel spin during countdown");

        // Return animation to idle state (only affects animation, not candidate)
        var currentState = animState;
        if (currentState != null)
        {
            _animationService?.StartIdleAnimation(roomId, currentState.Position);
        }

        await LogActionAsync(roomId, "SpinCancelled", participantId);
        
        // No need to broadcast - animation state already broadcasts, candidate stays as is
        return await GetRoomStateAsync(roomId);
    }

    public async Task<RoomState> StartCountdownAsync(Guid roomId, Guid participantId, int durationSeconds)
    {
        await ValidateMasterAsync(roomId, participantId);

        var currentCandidate = await GetCurrentCandidateAsync(roomId);
        if (currentCandidate == null)
            throw new InvalidOperationException("Cannot start countdown: no candidate selected");

        // Check if countdown already active (via AnimationService)
        var currentState = _animationService?.GetAnimationState(roomId);
        if (currentState?.Countdown != null)
            throw new InvalidOperationException("Cannot start countdown: countdown already active");
        
        // Check if wheel is actively spinning (SpinPaused is OK - wheel stopped showing candidate)
        if (currentState?.Type == AnimationType.SpinAccelerating || 
            currentState?.Type == AnimationType.SpinBlur || 
            currentState?.Type == AnimationType.SpinDecelerating)
            throw new InvalidOperationException("Cannot start countdown: wheel is spinning");

        // Check for active vetoes
        var activeVetoCount = await _context.CastedVetos
            .Where(v => v.RoomId == roomId && v.IsActive)
            .CountAsync();

        if (activeVetoCount > 0)
            throw new InvalidOperationException("Cannot start countdown: active vetoes must be cleared first");

        // Start countdown via AnimationService with callback to log completion and broadcast
        // CRITICAL: Capture original service instances to avoid scoped service connection tracking bugs
        var serviceProvider = _serviceProvider;
        var logger = _logger;
        var notificationService = _notificationService; // Use original instance, not scoped
        
        _animationService?.StartCountdown(roomId, async () =>
        {
            try
            {
                logger?.LogInformation("Countdown completed for room {RoomId} - logging completion action", roomId);
                
                // Log action to database
                using (var scope = serviceProvider.CreateScope())
                {
                    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    
                    // Get current candidate
                    var candidateAction = await context.RoomActions
                        .Where(a => a.RoomId == roomId && a.ActionType == "WheelSpun")
                        .OrderByDescending(a => a.OccurredAt)
                        .FirstOrDefaultAsync();
                    
                    if (candidateAction?.TargetMovieId != null)
                    {
                        // Get movie title for metadata
                        var movie = await context.Movies
                            .Where(m => m.MovieId == candidateAction.TargetMovieId)
                            .Select(m => m.Title)
                            .FirstOrDefaultAsync();
                        
                        // Log completion action (winner state derived from this)
                        var action = new RoomAction
                        {
                            RoomId = roomId,
                            ActionType = "CountdownCompleted",
                            OccurredAt = DateTime.UtcNow,
                            TargetMovieId = candidateAction.TargetMovieId,
                            Metadata = System.Text.Json.JsonSerializer.Serialize(new
                            {
                                MovieId = candidateAction.TargetMovieId,
                                MovieTitle = movie,
                                IsWinner = true,
                                ActiveVetoes = 0
                            })
                        };
                        context.RoomActions.Add(action);
                        await context.SaveChangesAsync();
                        
                        logger?.LogInformation("Countdown completed - candidate {MovieId} logged as winner in room {RoomId}", candidateAction.TargetMovieId, roomId);
                    }
                }
                
                // Broadcast updated state using ORIGINAL service instance (preserves connection tracking)
                using (var broadcastScope = serviceProvider.CreateScope())
                {
                    var context = broadcastScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    context.ChangeTracker.Clear(); // Force fresh read from database
                    
                    var roomService = broadcastScope.ServiceProvider.GetRequiredService<IRoomService>();
                    var updatedState = await roomService.GetRoomStateAsync(roomId);
                    
                    logger?.LogInformation("Countdown broadcast state - Participants: {Count}, Master: {Master}", 
                        updatedState.Participants.Count, 
                        updatedState.Participants.FirstOrDefault(p => p.IsMaster)?.DisplayName ?? "NONE");
                    
                    // Use original notification service, NOT scoped one
                    if (notificationService != null)
                    {
                        await notificationService.NotifyRoomStateChangedAsync(roomId, updatedState);
                        logger?.LogInformation("Broadcasted countdown completion for room {RoomId}", roomId);
                    }
                }
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Error in countdown completion callback for room {RoomId}", roomId);
            }
        });
        
        // Log action
        await LogActionAsync(roomId, "CountdownStarted", participantId);
        
        return await GetRoomStateAsync(roomId);
    }

    public async Task<RoomState> CancelCountdownAsync(Guid roomId, Guid participantId)
    {
        await ValidateMasterAsync(roomId, participantId);
        
        // Check if wheel is actively spinning (SpinPaused is OK)
        var currentState = _animationService?.GetAnimationState(roomId);
        if (currentState?.Type == AnimationType.SpinAccelerating || 
            currentState?.Type == AnimationType.SpinBlur || 
            currentState?.Type == AnimationType.SpinDecelerating)
            throw new InvalidOperationException("Cannot cancel countdown: wheel is spinning");

        // Cancel countdown via AnimationService (sets flag, doesn't stop)
        _animationService?.CancelCountdown(roomId);
        
        // Log action
        await LogActionAsync(roomId, "CountdownCancelled", participantId);
        
        return await GetRoomStateAsync(roomId);
    }

    public async Task<RoomState> CastVetoAsync(Guid roomId, Guid participantId)
    {
        // Clear tracked entities to force fresh read from database
        _context.ChangeTracker.Clear();
        
        var participant = await _context.RoomParticipants
            .FirstOrDefaultAsync(p => p.ParticipantId == participantId);

        if (participant == null)
            throw new InvalidOperationException("Participant not found");

        var currentCandidate = await GetCurrentCandidateAsync(roomId);
        if (currentCandidate == null)
            throw new InvalidOperationException("Cannot cast veto: no candidate selected");

        if (participant.VetoPointsRemaining <= 0)
            throw new InvalidOperationException("Cannot cast veto: no veto points remaining");

        // CONCURRENT VETO PROTECTION: Check if this candidate is already vetoed
        var existingVeto = await _context.CastedVetos
            .Where(v => v.RoomId == roomId && v.MovieId == currentCandidate.MovieId && v.IsActive)
            .FirstOrDefaultAsync();
        
        if (existingVeto != null)
        {
            throw new InvalidOperationException("Cannot cast veto: candidate is already vetoed");
        }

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
        
        var roomState = await GetRoomStateAsync(roomId);
        
        // Notify all subscribers of the updated room state
        if (_notificationService != null)
        {
            await _notificationService.NotifyRoomStateChangedAsync(roomId, roomState);
        }
        
        return roomState;
    }

    public async Task<RoomState> ResetVoteResultsAsync(Guid roomId, Guid participantId)
    {
        await ValidateMasterAsync(roomId, participantId);

        // Clear winner flag
        await SetCurrentCandidateAsync(roomId, (await GetCurrentCandidateAsync(roomId))?.MovieId, isWinner: false);

        // Clear tracked entities to force fresh read from database
        _context.ChangeTracker.Clear();
        
        // Get active vetoes for refund
        var activeVetoes = await _context.CastedVetos
            .Where(v => v.RoomId == roomId && v.IsActive)
            .ToListAsync();

        var refundDetails = new List<object>();

        foreach (var veto in activeVetoes)
        {
            veto.IsActive = false;
            veto.RefundedAt = DateTime.UtcNow;

            // Refund point (up to max) - reload participant from database to get fresh state
            var vetoParticipant = await _context.RoomParticipants
                .FirstOrDefaultAsync(p => p.ParticipantId == veto.ParticipantId);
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

        var roomState = await GetRoomStateAsync(roomId);
        
        // Notify all subscribers of the updated room state
        if (_notificationService != null)
        {
            await _notificationService.NotifyRoomStateChangedAsync(roomId, roomState);
        }
        
        return roomState;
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

        var roomState = await GetRoomStateAsync(roomId);
        
        // Notify all subscribers of the updated room state
        if (_notificationService != null)
        {
            await _notificationService.NotifyRoomStateChangedAsync(roomId, roomState);
        }
        
        return roomState;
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
        // Clear tracked entities to force fresh read from database
        _context.ChangeTracker.Clear();
        
        var participant = await _context.RoomParticipants
            .AsNoTracking()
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
        // Get most recent WheelSpun action - use AsNoTracking to avoid stale cached data
        var lastSpin = await _context.RoomActions
            .AsNoTracking()
            .Where(a => a.RoomId == roomId && a.ActionType == "WheelSpun")
            .OrderByDescending(a => a.OccurredAt)
            .FirstOrDefaultAsync();

        if (lastSpin == null || string.IsNullOrEmpty(lastSpin.Metadata))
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
                            Runtime = movie.Runtime,
                            Tagline = movie.Tagline,
                            Overview = movie.Description,
                            VoteAverage = movie.VoteAverage.HasValue ? (decimal?)movie.VoteAverage.Value : null,
                            ImdbId = movie.ImdbId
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
        {
            return false;
        }
        
        // Check if there was a reset OR new spin after the countdown completion
        var lastReset = await _context.RoomActions
            .Where(a => a.RoomId == roomId && (a.ActionType == "VoteResultsReset" || a.ActionType == "RoomReset" || a.ActionType == "WheelSpun"))
            .OrderByDescending(a => a.OccurredAt)
            .FirstOrDefaultAsync();

        if (lastReset != null && lastReset.OccurredAt > lastComplete.OccurredAt)
        {
            // Winner state cleared by reset or new candidate selection
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(lastComplete.Metadata);
            if (doc.RootElement.TryGetProperty("IsWinner", out var isWinnerElement))
            {
                _logger.LogInformation("GetIsWinnerAsync: Found IsWinner property with kind: {Kind}", isWinnerElement.ValueKind);
                
                if (isWinnerElement.ValueKind == JsonValueKind.True)
                    return true;
                if (isWinnerElement.ValueKind == JsonValueKind.False)
                    return false;
                    
                // Fallback for string representation
                var strValue = isWinnerElement.GetString();
                if (bool.TryParse(strValue, out var parsedBool))
                    return parsedBool;
            }
            else
            {
                _logger.LogWarning("GetIsWinnerAsync: IsWinner property not found in metadata. Available properties: {Properties}", 
                    string.Join(", ", doc.RootElement.EnumerateObject().Select(p => p.Name)));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetIsWinnerAsync: Error parsing metadata");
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

    public async Task<RoomState> UpdateDisplayNameAsync(Guid roomId, Guid participantId, string newDisplayName)
    {
        var participant = await _context.RoomParticipants
            .FirstOrDefaultAsync(p => p.ParticipantId == participantId && p.RoomId == roomId);

        if (participant == null)
            throw new InvalidOperationException("Participant not found");

        if (string.IsNullOrWhiteSpace(newDisplayName))
            throw new ArgumentException("Display name cannot be empty", nameof(newDisplayName));

        participant.DisplayName = newDisplayName.Trim();
        await _context.SaveChangesAsync();

        await LogActionAsync(roomId, "DisplayNameUpdated", participantId, metadata: $"{{\"NewDisplayName\":\"{newDisplayName.Trim()}\"}}");

        var roomState = await GetRoomStateAsync(roomId);
        
        // Notify all subscribers of the updated room state
        if (_notificationService != null)
        {
            await _notificationService.NotifyRoomStateChangedAsync(roomId, roomState);
        }
        
        return roomState;
    }
}
