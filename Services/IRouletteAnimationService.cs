namespace MoviePickerApp.Services;

/// <summary>
/// Service for managing server-authoritative roulette animation state.
/// Updates position at ~30 FPS and broadcasts to all clients for synchronized rendering.
/// </summary>
public interface IRouletteAnimationService
{
    /// <summary>
    /// Get current animation state for a room.
    /// Returns null if no animation is active for the room.
    /// </summary>
    AnimationState? GetAnimationState(Guid roomId);
    
    /// <summary>
    /// Start idle animation for a room (called when first participant joins).
    /// Idle animation is a slow continuous drift at ~0.3 cards/sec.
    /// </summary>
    void StartIdleAnimation(Guid roomId, double initialPosition = 0.0);
    
    /// <summary>
    /// Stop all animation for a room (called when last participant leaves).
    /// Disposes of timers and cleans up resources.
    /// </summary>
    void StopAnimation(Guid roomId);
    
    /// <summary>
    /// Start spin animation to target position (called by master when spinning wheel).
    /// Animation will accelerate then decelerate to land exactly on target.
    /// </summary>
    /// <param name="roomId">Room to animate</param>
    /// <param name="targetPosition">Position to land on (movie index)</param>
    /// <param name="durationMs">Total duration of spin animation</param>
    void StartSpinAnimation(Guid roomId, double targetPosition, int durationMs);
    
    /// <summary>
    /// Pause animation (for debugging/testing).
    /// Position remains frozen at current value.
    /// </summary>
    void PauseAnimation(Guid roomId);
    
    /// <summary>
    /// Resume paused animation.
    /// Returns to previous animation type (Idle or Spinning).
    /// </summary>
    void ResumeAnimation(Guid roomId);
}
