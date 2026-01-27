using System.ComponentModel.DataAnnotations;

namespace MoviePickerApp.Models;

/// <summary>
/// Audit log of all actions that occur in a voting room
/// </summary>
public class RoomAction
{
    [Key]
    public Guid ActionId { get; set; } = Guid.NewGuid();

    public Guid RoomId { get; set; }

    /// <summary>
    /// Who initiated the action (null for system actions)
    /// </summary>
    public Guid? InitiatedBy { get; set; }

    /// <summary>
    /// Action type (Spin, Veto, RemoveVeto, SelectWinner, CloseRoom, etc.)
    /// </summary>
    [Required]
    [MaxLength(50)]
    public required string ActionType { get; set; }

    /// <summary>
    /// When the action occurred
    /// </summary>
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Movie involved in the action (if applicable)
    /// </summary>
    public Guid? TargetMovieId { get; set; }

    /// <summary>
    /// Participant involved in the action (if applicable)
    /// </summary>
    public Guid? TargetParticipantId { get; set; }

    /// <summary>
    /// Additional metadata as JSON string
    /// </summary>
    [MaxLength(2000)]
    public string? Metadata { get; set; }

    // Navigation properties
    public virtual VotingRoom Room { get; set; } = null!;
    public virtual RoomParticipant? Initiator { get; set; }
    public virtual Movie? TargetMovie { get; set; }
    public virtual RoomParticipant? TargetParticipant { get; set; }
}
