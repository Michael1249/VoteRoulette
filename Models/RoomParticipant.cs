using System.ComponentModel.DataAnnotations;

namespace MoviePickerApp.Models;

/// <summary>
/// Participant in a voting room (master or regular)
/// </summary>
public class RoomParticipant
{
    [Key]
    public Guid ParticipantId { get; set; } = Guid.NewGuid();

    public Guid RoomId { get; set; }

    /// <summary>
    /// Optional user ID for registered users (null for guests)
    /// </summary>
    [MaxLength(450)]
    public string? UserId { get; set; }

    /// <summary>
    /// Display name in the room
    /// </summary>
    [Required]
    [MaxLength(50)]
    public required string DisplayName { get; set; }

    /// <summary>
    /// Whether this participant is the room master
    /// </summary>
    public bool IsMaster { get; set; } = false;

    /// <summary>
    /// Current veto points available
    /// </summary>
    public int VetoPointsRemaining { get; set; } = 3;

    /// <summary>
    /// When the participant joined
    /// </summary>
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Last activity timestamp
    /// </summary>
    public DateTime LastActivityAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Whether the participant is currently connected
    /// </summary>
    public bool IsConnected { get; set; } = true;

    // Navigation properties
    public virtual VotingRoom Room { get; set; } = null!;
    public virtual ApplicationUser? User { get; set; }
    public virtual ICollection<CastedVeto> CastedVetos { get; set; } = new List<CastedVeto>();
    public virtual ICollection<RoomAction> InitiatedActions { get; set; } = new List<RoomAction>();
}
