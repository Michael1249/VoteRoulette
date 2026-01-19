using System.ComponentModel.DataAnnotations;

namespace MoviePickerApp.Models;

/// <summary>
/// Participant in a voting room (registered user or guest)
/// </summary>
public class RoomParticipant
{
    [Key]
    public Guid ParticipantId { get; set; } = Guid.NewGuid();

    public Guid RoomId { get; set; }

    /// <summary>
    /// Registered user ID (null for guests)
    /// </summary>
    [MaxLength(450)]
    public string? UserId { get; set; }

    /// <summary>
    /// Display name shown in room (snapshot at join time)
    /// </summary>
    [Required]
    [MaxLength(100)]
    public required string DisplayName { get; set; }

    /// <summary>
    /// Is this participant the room master?
    /// </summary>
    public bool IsMaster { get; set; } = false;

    /// <summary>
    /// Remaining veto points for this participant
    /// </summary>
    public int VetoPointsRemaining { get; set; } = 3;

    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
    public DateTime LastSeenAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// SignalR connection ID
    /// </summary>
    [MaxLength(100)]
    public string? ConnectionId { get; set; }

    /// <summary>
    /// Is participant currently connected?
    /// </summary>
    public bool IsConnected { get; set; } = true;

    // Navigation properties
    public virtual VotingRoom Room { get; set; } = null!;
    public virtual ApplicationUser? User { get; set; }
    public virtual ICollection<VetoHistory> VetoHistory { get; set; } = new List<VetoHistory>();
}
