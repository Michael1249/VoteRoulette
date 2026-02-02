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
    
    // Animation constants
    private const double IdleSpeed = 0.15; // cards per second (~40sec for 6 movies, 2x slower)
    private const int UpdateIntervalMs = 33; // ~30 FPS
    
    /// <summary>
    /// Internal state for a room's animation.
    /// </summary>
    private class RoomAnimation
    {
        public AnimationState State { get; set; } = new();
        public System.Threading.Timer? Timer { get; set; }
        public DateTime LastUpdate { get; set; } = DateTime.UtcNow;
        public AnimationType PreviousType { get; set; } = AnimationType.Idle; // For resume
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
        
        if (anim.Timer != null)
        {
            _logger.LogDebug("Animation already running for room {RoomId}", roomId);
            return;
        }
        
        anim.State = new AnimationState
        {
            Type = AnimationType.Idle,
            Speed = IdleSpeed,
            Position = initialPosition,
            UpdatedAt = DateTime.UtcNow
        };
        anim.LastUpdate = DateTime.UtcNow;
        anim.PreviousType = AnimationType.Idle;
        
        // Create timer that updates position and broadcasts
        anim.Timer = new System.Threading.Timer(
            callback: _ => UpdateAndBroadcast(roomId),
            state: null,
            dueTime: 0,
            period: UpdateIntervalMs
        );
        
        _logger.LogInformation("Started idle animation for room {RoomId} at position {Position}", 
            roomId, initialPosition);
    }
    
    public void StopAnimation(Guid roomId)
    {
        if (_animations.TryRemove(roomId, out var anim))
        {
            anim.Timer?.Dispose();
            _logger.LogInformation("Stopped animation for room {RoomId}", roomId);
        }
    }
    
    public void StartSpinAnimation(Guid roomId, double targetPosition, int durationMs)
    {
        if (!_animations.TryGetValue(roomId, out var anim))
        {
            _logger.LogWarning("Cannot start spin animation - no animation exists for room {RoomId}", roomId);
            return;
        }
        
        // Calculate speed needed to reach target in specified duration
        var distance = targetPosition - anim.State.Position;
        var durationSeconds = durationMs / 1000.0;
        var averageSpeed = Math.Abs(distance) / durationSeconds;
        
        anim.State.Type = AnimationType.Spinning;
        anim.State.Speed = averageSpeed * 2; // Start with higher speed, will decelerate
        anim.State.TargetPosition = targetPosition;
        anim.PreviousType = AnimationType.Spinning;
        
        _logger.LogInformation(
            "Started spin animation for room {RoomId}: {CurrentPos} → {TargetPos} in {Duration}ms",
            roomId, anim.State.Position, targetPosition, durationMs);
    }
    
    public void PauseAnimation(Guid roomId)
    {
        if (_animations.TryGetValue(roomId, out var anim))
        {
            anim.PreviousType = anim.State.Type;
            anim.State.Type = AnimationType.Paused;
            _logger.LogDebug("Paused animation for room {RoomId}", roomId);
        }
    }
    
    public void ResumeAnimation(Guid roomId)
    {
        if (_animations.TryGetValue(roomId, out var anim) && anim.State.Type == AnimationType.Paused)
        {
            anim.State.Type = anim.PreviousType;
            anim.LastUpdate = DateTime.UtcNow; // Reset delta time
            _logger.LogDebug("Resumed animation for room {RoomId}", roomId);
        }
    }
    
    /// <summary>
    /// Update animation position based on type and broadcast to all clients.
    /// Called by timer at ~30 FPS.
    /// </summary>
    private void UpdateAndBroadcast(Guid roomId)
    {
        if (!_animations.TryGetValue(roomId, out var anim)) return;
        
        var now = DateTime.UtcNow;
        var deltaSeconds = (now - anim.LastUpdate).TotalSeconds;
        anim.LastUpdate = now;
        
        // Cap delta to prevent huge jumps if timer is delayed
        deltaSeconds = Math.Min(deltaSeconds, 0.1); // Max 100ms
        
        switch (anim.State.Type)
        {
            case AnimationType.Idle:
                // Simple linear increment
                anim.State.Position += anim.State.Speed * deltaSeconds;
                break;
                
            case AnimationType.Spinning:
                if (anim.State.TargetPosition.HasValue)
                {
                    var remaining = anim.State.TargetPosition.Value - anim.State.Position;
                    var distance = Math.Abs(remaining);
                    
                    if (distance < 0.01)
                    {
                        // Reached target - snap to exact position and return to idle
                        anim.State.Position = anim.State.TargetPosition.Value;
                        anim.State.Type = AnimationType.Idle;
                        anim.State.Speed = IdleSpeed;
                        anim.State.TargetPosition = null;
                        
                        _logger.LogInformation("Spin animation completed for room {RoomId} at position {Position}",
                            roomId, anim.State.Position);
                    }
                    else
                    {
                        // Deceleration curve - slow down as we approach target
                        // Using exponential ease-out: speed proportional to remaining distance
                        var decelerationFactor = Math.Min(distance / 2.0, 1.0);
                        var currentSpeed = anim.State.Speed * decelerationFactor;
                        
                        // Ensure minimum speed so we don't stall
                        currentSpeed = Math.Max(currentSpeed, 0.5);
                        
                        var movement = Math.Min(currentSpeed * deltaSeconds, distance);
                        anim.State.Position += Math.Sign(remaining) * movement;
                    }
                }
                break;
                
            case AnimationType.Paused:
                // No movement
                break;
        }
        
        anim.State.UpdatedAt = now;
        
        // Broadcast to all clients
        try
        {
            _notificationService.NotifyAnimationStateChangedAsync(roomId, anim.State).Wait();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error broadcasting animation state for room {RoomId}", roomId);
        }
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
