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
    
    /// <summary>
    /// Countdown state (null when no countdown active).
    /// </summary>
    public CountdownState? Countdown { get; set; }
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

/// <summary>
/// State of countdown feature.
/// </summary>
public class CountdownState
{
    /// <summary>
    /// Current phase of countdown.
    /// </summary>
    public CountdownPhase Phase { get; set; } = CountdownPhase.Idle;
    
    /// <summary>
    /// Remaining seconds for countdown phase (5, 4, 3, 2, 1).
    /// Null when not in Running phase.
    /// </summary>
    public int? SecondsRemaining { get; set; }
    
    /// <summary>
    /// Message to display (announcements, conclusion).
    /// </summary>
    public string? Message { get; set; }
    
    /// <summary>
    /// Message style: "info", "success", "warning", "error".
    /// </summary>
    public string MessageType { get; set; } = "info";
    
    /// <summary>
    /// Roulette opacity (1.0 = normal, 0.3 = dimmed during countdown).
    /// </summary>
    public double RouletteOpacity { get; set; } = 1.0;
    
    /// <summary>
    /// Whether all buttons should be disabled.
    /// True during conclusion and transition out.
    /// </summary>
    public bool ButtonsDisabled { get; set; } = false;
    
    /// <summary>
    /// When current phase started (for timing calculations).
    /// </summary>
    public DateTime PhaseStartedAt { get; set; } = DateTime.UtcNow;
    
    /// <summary>
    /// Flags set during countdown (don't stop countdown, just change conclusion).
    /// </summary>
    public CountdownFlags Flags { get; set; } = new();
}

/// <summary>
/// Phases of countdown sequence.
/// </summary>
public enum CountdownPhase
{
    /// <summary>
    /// No countdown active.
    /// </summary>
    Idle,
    
    /// <summary>
    /// Fading roulette to semi-transparent (0.75 sec).
    /// </summary>
    TransitionIn,
    
    /// <summary>
    /// "TIME TO VOTE!" announcement (3 sec).
    /// </summary>
    InitialAnnouncement,
    
    /// <summary>
    /// Numbers 5,4,3,2,1 displayed (5 sec).
    /// </summary>
    Running,
    
    /// <summary>
    /// Final message: selected/canceled/vetoed (3 sec).
    /// </summary>
    Conclusion,
    
    /// <summary>
    /// Fading roulette back to normal (0.75 sec).
    /// </summary>
    TransitionOut
}

/// <summary>
/// Flags indicating countdown interruptions.
/// </summary>
public class CountdownFlags
{
    /// <summary>
    /// User clicked cancel during countdown.
    /// </summary>
    public bool IsCanceled { get; set; } = false;
    
    /// <summary>
    /// Veto was cast during countdown.
    /// </summary>
    public bool IsVetoed { get; set; } = false;
    
    /// <summary>
    /// Name of user who vetoed (for conclusion message).
    /// </summary>
    public string? VetoerName { get; set; }
}
