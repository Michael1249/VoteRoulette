namespace MoviePickerApp.Services;

/// <summary>
/// Represents the current state of the roulette animation.
/// Broadcast to all clients for synchronized rendering.
/// </summary>
public class AnimationState
{
    /// <summary>
    /// Current roulette position as floating-point index.
    /// 0.0 = first movie centered, 1.5 = between movies 1 and 2, etc.
    /// Wraps using modulo for infinite scrolling.
    /// </summary>
    public double Position { get; set; } = 0.0;
    
    /// <summary>
    /// Type of animation currently active.
    /// </summary>
    public AnimationType Type { get; set; } = AnimationType.Idle;
    
    /// <summary>
    /// Speed in cards per second.
    /// Idle: ~0.3 cards/sec, Spin: variable based on deceleration curve.
    /// </summary>
    public double Speed { get; set; } = 0.3;
    
    /// <summary>
    /// Target position for spin animation (ignored during idle).
    /// When Type=Spinning, animation decelerates toward this position.
    /// </summary>
    public double? TargetPosition { get; set; }
    
    /// <summary>
    /// UTC timestamp when this state was generated.
    /// Used for client-side interpolation if updates are delayed.
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Type of roulette animation currently active.
/// </summary>
public enum AnimationType
{
    /// <summary>
    /// Slow continuous drift for ambient motion.
    /// </summary>
    Idle,
    
    /// <summary>
    /// Accelerating to blur speed.
    /// </summary>
    SpinAccelerating,
    
    /// <summary>
    /// At maximum blur speed, movement unclear.
    /// </summary>
    SpinBlur,
    
    /// <summary>
    /// Decelerating from blur to stop.
    /// </summary>
    SpinDecelerating,
    
    /// <summary>
    /// Centering position to exact integer (selected movie).
    /// </summary>
    SpinCentering,
    
    /// <summary>
    /// Paused showing selected movie.
    /// </summary>
    SpinPaused,
    
    /// <summary>
    /// No movement (for debugging/testing).
    /// </summary>
    Paused
}
