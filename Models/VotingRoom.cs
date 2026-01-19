using System.ComponentModel.DataAnnotations;

namespace MoviePickerApp.Models;

/// <summary>
/// Active voting session with state machine
/// States: lobby → wheel_spinning → assessing → countdown → concluded
/// </summary>
public class VotingRoom
{
    [Key]
    public Guid RoomId { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Short hash-based code for room URL
    /// </summary>
    [Required]
    [MaxLength(20)]
    public required string RoomCode { get; set; }

    public Guid ListId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime LastActivityAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Current state: lobby, wheel_spinning, assessing, countdown, concluded
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string RoomState { get; set; } = "lobby";

    /// <summary>
    /// Currently selected or winning movie
    /// </summary>
    public Guid? SelectedMovieId { get; set; }

    /// <summary>
    /// When countdown phase started
    /// </summary>
    public DateTime? CountdownStartedAt { get; set; }

    /// <summary>
    /// How long countdown lasts (in seconds)
    /// </summary>
    public int CountdownDurationSeconds { get; set; } = 30;

    /// <summary>
    /// Default veto points per user (master can change)
    /// </summary>
    public int VetoPointsPerUser { get; set; } = 3;

    /// <summary>
    /// Room is active (false after 24h inactivity)
    /// </summary>
    public bool IsActive { get; set; } = true;

    // Navigation properties
    public virtual MovieList List { get; set; } = null!;
    public virtual Movie? SelectedMovie { get; set; }
    public virtual ICollection<RoomParticipant> Participants { get; set; } = new List<RoomParticipant>();
    public virtual ICollection<VetoHistory> VetoHistory { get; set; } = new List<VetoHistory>();
    public virtual ICollection<SessionHistory> SessionHistory { get; set; } = new List<SessionHistory>();
}
