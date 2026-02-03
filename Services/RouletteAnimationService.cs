using System.Collections.Concurrent;

namespace MoviePickerApp.Services;

/// <summary>
/// Server-authoritative roulette animation service.
/// Maintains per-room animation state and broadcasts updates at ~30 FPS.
/// </summary>
public class RouletteAnimationService : IRouletteAnimationService, IDisposable
{
    private readonly ConcurrentDictionary<Guid, RoomAnimation> _animations = new();
    private readonly IRoomNotificationService _notificationService;
    private readonly ILogger<RouletteAnimationService> _logger;
    
    // Animation configuration constants - tune these to adjust animation feel
    private const double IdleSpeed = 0.15; // Normal idle drift speed (cards/sec)
    private const double IdleAcceleration = 1.5; // How fast to normalize to idle speed
    private const double SpinBlurSpeed = 30.0; // Target speed during blur phase
    private const double SpinAcceleration = 40.0; // How fast to accelerate to blur
    private const double SpinDamping = 0.99; // Exponential damping (0.95-0.98) - lower = faster slowdown
    private const double SpinBlurDuration = 1.5; // Seconds at blur speed before decelerating
    private const double CenteringForce = 1.0; // Magnet force pulling toward center (cards/sec^2)
    private const double CenteringSnapDistance = 0.02; // Snap when this close to center
    private const double PauseDuration = 10.0; // Seconds to pause showing selected movie
    private const int UpdateIntervalMs = 33; // ~30 FPS
    
    /// <summary>
    /// Internal state for a room's animation.
    /// </summary>
    private class RoomAnimation
    {
        public AnimationState State { get; set; } = new();
        public System.Threading.Timer? Timer { get; set; }
        public DateTime LastUpdate { get; set; } = DateTime.UtcNow;
        public DateTime? BlurStartTime { get; set; } // When blur phase started
        public bool HasRandomJumped { get; set; } // Did random jump yet
        public Guid? SelectedMovieId { get; set; } // Movie selected for current spin
        public Func<int, Task>? OnSpinCompleteCallback { get; set; } // Callback when spin completes (passes landed position)
        
        // Countdown state tracking
        public int? CountdownSecondsRemaining { get; set; } // Last displayed second
        public Func<Task>? OnCountdownCompleteCallback { get; set; } // Callback for auto-selection
    }
    
    public RouletteAnimationService(
        IRoomNotificationService notificationService,
        ILogger<RouletteAnimationService> logger)
    {
        _notificationService = notificationService;
        _logger = logger;
    }
    
    public AnimationState? GetAnimationState(Guid roomId)
    {
        return _animations.TryGetValue(roomId, out var anim) ? anim.State : null;
    }
    
    public void StartIdleAnimation(Guid roomId, double initialPosition = 0.0)
    {
        var anim = _animations.GetOrAdd(roomId, _ => new RoomAnimation());
        
        // ALWAYS force state to Idle - no conditions, just comply
        // But keep current speed/position for smooth transition
        anim.State.Type = AnimationType.Idle;
        anim.State.TargetPosition = null;
        anim.State.UpdatedAt = DateTime.UtcNow;
        anim.BlurStartTime = null;
        anim.HasRandomJumped = false;
        
        // Only set position if this is initial setup (timer doesn't exist)
        if (anim.Timer == null)
        {
            anim.State.Position = initialPosition;
            anim.State.Speed = 0.0;
            anim.LastUpdate = DateTime.UtcNow;
        }
        
        _logger.LogInformation("Forced to Idle state for room {RoomId} at position {Position:F2} with speed {Speed:F2}", 
            roomId, anim.State.Position, anim.State.Speed);
        
        // Create timer only if it doesn't exist yet
        if (anim.Timer == null)
        {
            anim.Timer = new System.Threading.Timer(
                callback: _ => UpdateAndBroadcast(roomId),
                state: null,
                dueTime: 0,
                period: UpdateIntervalMs
            );
            _logger.LogInformation("Started animation timer for room {RoomId}", roomId);
        }
    }
    
    public void StopAnimation(Guid roomId)
    {
        if (_animations.TryRemove(roomId, out var anim))
        {
            anim.Timer?.Dispose();
            _logger.LogInformation("Stopped animation for room {RoomId}", roomId);
        }
    }
    
    public void StartSpinAnimation(Guid roomId, double targetPosition, int durationMs, Guid? selectedMovieId = null, Func<int, Task>? onComplete = null)
    {
        if (!_animations.TryGetValue(roomId, out var anim))
        {
            _logger.LogWarning("Cannot start spin animation - no animation exists for room {RoomId}", roomId);
            return;
        }
        
        // ALWAYS force state to SpinAccelerating - no conditions, just comply
        // Keep current speed/position for smooth transition
        anim.State.Type = AnimationType.SpinAccelerating;
        anim.State.TargetPosition = targetPosition;
        anim.State.UpdatedAt = DateTime.UtcNow;
        anim.BlurStartTime = null;
        anim.HasRandomJumped = false;
        anim.SelectedMovieId = selectedMovieId;
        anim.OnSpinCompleteCallback = onComplete;
        
        _logger.LogInformation(
            "Forced to SpinAccelerating for room {RoomId}: current pos {CurrentPos:F2} speed {Speed:F2}, target {TargetPos:F2}, movie {MovieId}",
            roomId, anim.State.Position, anim.State.Speed, targetPosition, selectedMovieId);
    }
    
    /// <summary>
    /// Update animation position based on type and broadcast to all clients.
    /// Called by timer at ~30 FPS.
    /// State machine with smooth speed normalization using dt.
    /// </summary>
    private void UpdateAndBroadcast(Guid roomId)
    {
        if (!_animations.TryGetValue(roomId, out var anim)) return;
        
        var now = DateTime.UtcNow;
        var dt = (now - anim.LastUpdate).TotalSeconds;
        anim.LastUpdate = now;
        
        // Cap delta to prevent huge jumps if timer is delayed
        dt = Math.Min(dt, 0.1);
        
        // UPDATE COUNTDOWN STATE FIRST (if active)
        if (anim.State.Countdown != null)
        {
            UpdateCountdownState(anim, now, dt);
        }
        
        // THEN UPDATE ROULETTE STATE
        switch (anim.State.Type)
        {
            case AnimationType.Idle:
                // Normalize speed to IdleSpeed - faster deceleration for high speeds
                // This makes canceling during fast spin feel responsive
                if (anim.State.Speed < IdleSpeed)
                {
                    anim.State.Speed = Math.Min(
                        anim.State.Speed + IdleAcceleration * dt,
                        IdleSpeed);
                }
                else if (anim.State.Speed > IdleSpeed)
                {
                    // Deceleration proportional to speed difference (high speeds slow faster)
                    var speedDiff = anim.State.Speed - IdleSpeed;
                    var deceleration = IdleAcceleration + (speedDiff * 2.0); // Extra decel for high speeds
                    anim.State.Speed = Math.Max(
                        anim.State.Speed - deceleration * dt,
                        IdleSpeed);
                }
                
                // Move at current speed
                anim.State.Position += anim.State.Speed * dt;
                
                _logger.LogDebug(
                    "[IDLE] Room {RoomId} | Pos: {Pos:F4} | Speed: {Speed:F4}",
                    roomId, anim.State.Position, anim.State.Speed);
                break;
                
            case AnimationType.SpinAccelerating:
                // Gradually accelerate to blur speed
                anim.State.Speed = Math.Min(
                    anim.State.Speed + SpinAcceleration * dt,
                    SpinBlurSpeed);
                
                anim.State.Position += anim.State.Speed * dt;
                
                _logger.LogDebug(
                    "[ACCEL] Room {RoomId} | Pos: {Pos:F4} | Speed: {Speed:F4}",
                    roomId, anim.State.Position, anim.State.Speed);
                
                // Transition to blur phase when speed reached
                if (anim.State.Speed >= SpinBlurSpeed)
                {
                    anim.State.Type = AnimationType.SpinBlur;
                    anim.BlurStartTime = now;
                    _logger.LogInformation(
                        "[ACCEL->BLUR] Room {RoomId} reached blur speed {Speed:F2} cards/sec at pos {Pos:F4}",
                        roomId, anim.State.Speed, anim.State.Position);
                }
                break;
                
            case AnimationType.SpinBlur:
                // Maintain blur speed
                anim.State.Position += anim.State.Speed * dt;
                
                _logger.LogDebug(
                    "[BLUR] Room {RoomId} | Pos: {Pos:F4} | Speed: {Speed:F4}",
                    roomId, anim.State.Position, anim.State.Speed);
                
                // Do random jump once during blur phase
                if (!anim.HasRandomJumped && anim.BlurStartTime.HasValue)
                {
                    var blurElapsed = (now - anim.BlurStartTime.Value).TotalSeconds;
                    if (blurElapsed >= SpinBlurDuration / 2.0)
                    {
                        var random = new Random();
                        var jump = random.Next(30, 80);
                        anim.State.Position += jump;
                        anim.HasRandomJumped = true;
                        
                        _logger.LogInformation(
                            "[BLUR-JUMP] Room {RoomId} random jump: +{Jump} positions -> new pos {Pos:F4}",
                            roomId, jump, anim.State.Position);
                    }
                }
                
                // Transition to deceleration after blur duration
                if (anim.BlurStartTime.HasValue)
                {
                    var blurElapsed = (now - anim.BlurStartTime.Value).TotalSeconds;
                    if (blurElapsed >= SpinBlurDuration)
                    {
                        anim.State.Type = AnimationType.SpinDecelerating;
                        _logger.LogInformation(
                            "[BLUR->DECEL] Room {RoomId} starting deceleration from {Speed:F2} cards/sec at pos {Pos:F4}",
                            roomId, anim.State.Speed, anim.State.Position);
                    }
                }
                break;
                
            case AnimationType.SpinDecelerating:
                // Apply exponential damping (like real roulette friction)
                // Speed decreases by percentage each frame - creates dramatic slowdown at end
                anim.State.Speed = anim.State.Speed * Math.Pow(SpinDamping, dt * 30); // Normalize to ~30fps
                
                anim.State.Position += anim.State.Speed * dt;
                
                _logger.LogDebug(
                    "[DECEL] Room {RoomId} | Pos: {Pos:F4} | Speed: {Speed:F4}",
                    roomId, anim.State.Position, anim.State.Speed);
                
                // Transition to centering when speed reaches very low threshold
                if (anim.State.Speed <= 0.05)
                {
                    anim.State.Type = AnimationType.SpinCentering;
                    _logger.LogInformation(
                        "[DECEL->CENTER] Room {RoomId} speed reached {Speed:F4}, entering centering at pos {Pos:F4}",
                        roomId, anim.State.Speed, anim.State.Position);
                }
                break;
                
            case AnimationType.SpinCentering:
                // Snap to nearest integer position (each integer represents a card center)
                var targetCenter = Math.Round(anim.State.Position, MidpointRounding.AwayFromZero);
                var distance = targetCenter - anim.State.Position;
                var absDistance = Math.Abs(distance);
                
                _logger.LogDebug(
                    "[CENTER] Room {RoomId} | Pos: {Pos:F4} | Speed: {Speed:F4} | Target: {Target:F0} | Dist: {Dist:F4}",
                    roomId, anim.State.Position, anim.State.Speed, targetCenter, distance);
                
                // Check if close enough to snap
                if (absDistance <= CenteringSnapDistance)
                {
                    // Snap to exact center position
                    anim.State.Position = targetCenter;
                    anim.State.Speed = 0;
                    anim.State.Type = AnimationType.SpinPaused;
                    anim.BlurStartTime = now; // Reuse for pause timing
                    
                    _logger.LogInformation(
                        "[CENTER->PAUSE] Room {RoomId} SNAPPED to position {Pos:F0} - pausing for {Pause:F1}s",
                        roomId, targetCenter, PauseDuration);
                    
                    // Trigger completion callback with the ACTUAL landed position (not the original target)
                    if (anim.SelectedMovieId.HasValue && anim.OnSpinCompleteCallback != null)
                    {
                        // Calculate which movie index we actually landed on (wrap around movie count)
                        var landedPosition = (int)targetCenter;
                        var callback = anim.OnSpinCompleteCallback; // Capture callback before clearing
                        
                        // Clear callback immediately so it only fires once
                        anim.OnSpinCompleteCallback = null;
                        
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                await callback(landedPosition);
                                _logger.LogInformation("[SPIN-COMPLETE] Room {RoomId} revealed position {Position}", roomId, landedPosition);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Error in spin complete callback for room {RoomId}", roomId);
                            }
                        });
                    }
                }
                else
                {
                    // Apply magnetic force toward center (like spring/magnet)
                    // Force is proportional to distance (closer = stronger pull)
                    var force = CenteringForce * distance; // positive or negative
                    anim.State.Speed += force * dt; // Adjust speed based on force
                    
                    // Move with current speed
                    anim.State.Position += anim.State.Speed * dt;
                    
                    // Prevent overshooting by checking if we crossed the target
                    if ((distance > 0 && anim.State.Position > targetCenter) ||
                        (distance < 0 && anim.State.Position < targetCenter))
                    {
                        anim.State.Position = targetCenter;
                        anim.State.Speed = 0;
                    }
                }
                break;
                
            case AnimationType.SpinPaused:
                // No movement during pause
                if (!anim.BlurStartTime.HasValue)
                {
                    anim.BlurStartTime = now; // Start pause timer if not set
                }
                
                var pauseElapsed = (now - anim.BlurStartTime.Value).TotalSeconds;
                
                _logger.LogDebug(
                    "[PAUSE] Room {RoomId} | Pos: {Pos:F4} | Paused for {Elapsed:F1}/{Total:F1}s",
                    roomId, anim.State.Position, pauseElapsed, PauseDuration);
                
                if (pauseElapsed >= PauseDuration)
                {
                    // Return to idle (will gradually accelerate to idle speed)
                    anim.State.Type = AnimationType.Idle;
                    anim.State.Speed = 0; // Start from zero for smooth acceleration
                    anim.State.TargetPosition = null;
                    anim.BlurStartTime = null;
                    anim.HasRandomJumped = false; // Reset for next spin
                    
                    _logger.LogInformation(
                        "[PAUSE->IDLE] Room {RoomId} returning to idle from position {Pos:F2}",
                        roomId, anim.State.Position);
                }
                break;
                
            case AnimationType.Paused:
                // No movement (debug/test state)
                break;
        }
        
        anim.State.UpdatedAt = now;
        
        // Fire-and-forget broadcast - don't block timer waiting for UI rendering
        _ = Task.Run(async () =>
        {
            try
            {
                await _notificationService.NotifyAnimationStateChangedAsync(roomId, anim.State);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error broadcasting animation state for room {RoomId}", roomId);
            }
        });
    }
    
    public void StartCountdown(Guid roomId, Func<Task>? onComplete = null)
    {
        if (!_animations.TryGetValue(roomId, out var anim))
        {
            _logger.LogWarning("Cannot start countdown - no animation for room {RoomId}", roomId);
            return;
        }
        
        // Don't start if already active
        if (anim.State.Countdown != null)
        {
            _logger.LogWarning("Countdown already active for room {RoomId}", roomId);
            return;
        }
        
        // Force idle state - cancel any active spin
        if (anim.State.Type != AnimationType.Idle)
        {
            anim.State.Type = AnimationType.Idle;
            anim.State.Speed = 0.3;
            anim.State.TargetPosition = null;
            anim.BlurStartTime = null;
            anim.HasRandomJumped = false;
            _logger.LogInformation("Forced to Idle state for countdown in room {RoomId}", roomId);
        }
        
        // Initialize countdown state
        anim.State.Countdown = new CountdownState
        {
            Phase = CountdownPhase.TransitionIn,
            RouletteOpacity = 1.0, // Will animate to 0.3
            PhaseStartedAt = DateTime.UtcNow,
            Flags = new CountdownFlags()
        };
        anim.CountdownSecondsRemaining = null;
        anim.OnCountdownCompleteCallback = onComplete;
        
        _logger.LogInformation("Started countdown for room {RoomId}", roomId);
    }
    
    public void CancelCountdown(Guid roomId)
    {
        if (!_animations.TryGetValue(roomId, out var anim) || anim.State.Countdown == null)
            return;
        
        // Allow cancel during ANY phase except Conclusion/TransitionOut (already done)
        if (anim.State.Countdown.Phase != CountdownPhase.Conclusion &&
            anim.State.Countdown.Phase != CountdownPhase.TransitionOut &&
            anim.State.Countdown.Phase != CountdownPhase.Idle)
        {
            anim.State.Countdown.Flags.IsCanceled = true;
            TransitionToConclusion(anim.State.Countdown, DateTime.UtcNow, "COUNTDOWN CANCELED", "warning");
            _logger.LogInformation("Countdown canceled during {Phase} for room {RoomId}", anim.State.Countdown.Phase, roomId);
        }
    }
    
    public void VetoCountdown(Guid roomId, string vetoerName)
    {
        if (!_animations.TryGetValue(roomId, out var anim) || anim.State.Countdown == null)
            return;
        
        // Allow veto during ANY phase except Conclusion/TransitionOut (already done)
        if (anim.State.Countdown.Phase != CountdownPhase.Conclusion &&
            anim.State.Countdown.Phase != CountdownPhase.TransitionOut &&
            anim.State.Countdown.Phase != CountdownPhase.Idle)
        {
            anim.State.Countdown.Flags.IsVetoed = true;
            anim.State.Countdown.Flags.VetoerName = vetoerName;
            TransitionToConclusion(anim.State.Countdown, DateTime.UtcNow, $"{vetoerName} VETOED!", "error");
            _logger.LogInformation("Countdown vetoed by {Name} during {Phase} for room {RoomId}", vetoerName, anim.State.Countdown.Phase, roomId);
        }
    }
    
    /// <summary>
    /// Update countdown state machine based on elapsed time in current phase.
    /// </summary>
    private void UpdateCountdownState(RoomAnimation anim, DateTime now, double dt)
    {
        var countdown = anim.State.Countdown!;
        var elapsed = (now - countdown.PhaseStartedAt).TotalSeconds;
        
        switch (countdown.Phase)
        {
            case CountdownPhase.TransitionIn:
                // Animate opacity 1.0 → 0.3 over 0.75 seconds
                var progress = Math.Min(elapsed / 0.75, 1.0);
                countdown.RouletteOpacity = 1.0 - (progress * 0.7); // 1.0 → 0.3
                
                if (elapsed >= 0.75)
                {
                    countdown.Phase = CountdownPhase.InitialAnnouncement;
                    countdown.Message = "TIME TO VOTE!";
                    countdown.MessageType = "info";
                    countdown.RouletteOpacity = 0.3; // Ensure final value
                    countdown.PhaseStartedAt = now;
                }
                break;
                
            case CountdownPhase.InitialAnnouncement:
                if (elapsed >= 3.0)
                {
                    countdown.Phase = CountdownPhase.Running;
                    countdown.SecondsRemaining = 5;
                    countdown.Message = null;
                    countdown.PhaseStartedAt = now;
                    anim.CountdownSecondsRemaining = 5;
                }
                break;
                
            case CountdownPhase.Running:
                // Update countdown every 1 second
                var currentSecond = 5 - (int)elapsed;
                if (currentSecond < 0) currentSecond = 0;
                
                if (currentSecond != anim.CountdownSecondsRemaining)
                {
                    anim.CountdownSecondsRemaining = currentSecond;
                    countdown.SecondsRemaining = currentSecond;
                }
                
                if (elapsed >= 5.0)
                {
                    // Countdown complete - determine conclusion message
                    string message;
                    string messageType;
                    bool shouldAutoSelect = false;
                    
                    if (countdown.Flags.IsVetoed)
                    {
                        message = $"{countdown.Flags.VetoerName} VETOED!";
                        messageType = "error";
                    }
                    else if (countdown.Flags.IsCanceled)
                    {
                        message = "COUNTDOWN CANCELED";
                        messageType = "warning";
                    }
                    else
                    {
                        message = "VOTE CONCLUDED!";
                        messageType = "success";
                        shouldAutoSelect = true;
                    }
                    
                    TransitionToConclusion(countdown, now, message, messageType);
                    
                    // Fire winner callback immediately when entering conclusion
                    if (shouldAutoSelect && anim.OnCountdownCompleteCallback != null)
                    {
                        var callback = anim.OnCountdownCompleteCallback;
                        anim.OnCountdownCompleteCallback = null; // Clear to prevent double-firing
                        
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                await callback();
                                _logger.LogInformation("Countdown completed - winner marked");
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Error in countdown complete callback");
                            }
                        });
                    }
                }
                break;
                
            case CountdownPhase.Conclusion:
                if (elapsed >= 3.0)
                {
                    countdown.Phase = CountdownPhase.TransitionOut;
                    countdown.Message = null;
                    countdown.PhaseStartedAt = now;
                }
                break;
                
            case CountdownPhase.TransitionOut:
                // Animate opacity 0.3 → 1.0 over 0.75 seconds
                var progress2 = Math.Min(elapsed / 0.75, 1.0);
                countdown.RouletteOpacity = 0.3 + (progress2 * 0.7); // 0.3 → 1.0
                
                if (elapsed >= 0.75)
                {
                    // Clear countdown state
                    countdown.RouletteOpacity = 1.0; // Ensure final value
                    anim.State.Countdown = null;
                }
                break;
        }
    }
    
    /// <summary>
    /// Transition countdown to conclusion phase with specified message.
    /// </summary>
    private void TransitionToConclusion(CountdownState countdown, DateTime now, string message, string messageType)
    {
        countdown.Phase = CountdownPhase.Conclusion;
        countdown.Message = message;
        countdown.MessageType = messageType;
        countdown.SecondsRemaining = null;
        countdown.PhaseStartedAt = now;
    }
    
    public void Dispose()
    {
        foreach (var kvp in _animations)
        {
            kvp.Value.Timer?.Dispose();
        }
        _animations.Clear();
        
        _logger.LogInformation("RouletteAnimationService disposed");
    }
}
