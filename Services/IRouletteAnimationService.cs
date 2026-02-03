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
    /// Enters smooth state machine: Accelerate → Blur → Decelerate → Center → Pause → Idle.
    /// </summary>
    /// <param name="roomId">Room to animate</param>
    /// <param name="targetPosition">Target position (used for final centering)</param>
    /// <param name="durationMs">Not used - animation timing controlled by state machine</param>
    /// <param name="selectedMovieId">Movie that was selected (revealed when animation completes)</param>
    /// <param name="onComplete">Callback triggered when animation reaches SpinPaused (movie revealed)</param>
    void StartSpinAnimation(Guid roomId, double targetPosition, int durationMs, Guid? selectedMovieId = null, Func<int, Task>? onComplete = null);
    
    /// <summary>
    /// Start countdown sequence for a room (called by master when starting countdown).
    /// Countdown cannot be stopped mid-flight, only flagged for different conclusion.
    /// </summary>
    void StartCountdown(Guid roomId, Func<Task>? onComplete = null);
    
    /// <summary>
    /// Flag countdown as canceled (doesn't stop countdown, only changes conclusion message).
    /// Has no effect if countdown is in Conclusion or TransitionOut phases.
    /// </summary>
    void CancelCountdown(Guid roomId);
    
    /// <summary>
    /// Flag countdown as vetoed (doesn't stop countdown, only changes conclusion message).
    /// Has no effect if countdown is in Conclusion or TransitionOut phases.
    /// </summary>
    /// <param name="roomId">Room ID</param>
    /// <param name="vetoerName">Display name of user who vetoed</param>
    void VetoCountdown(Guid roomId, string vetoerName);
}
