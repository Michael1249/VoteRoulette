using System.ComponentModel.DataAnnotations;

namespace MoviePickerApp.Models;

/// <summary>
/// Record of a veto cast against a movie
/// </summary>
public class CastedVeto
{
    [Key]
    public Guid VetoId { get; set; } = Guid.NewGuid();

    public Guid RoomId { get; set; }
    public Guid ParticipantId { get; set; }
    public Guid MovieId { get; set; }

    /// <summary>
    /// When the veto was cast
    /// </summary>
    public DateTime VetoedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Whether this was a pre-emptive veto (true) or active veto (false)
    /// </summary>
    public bool IsPreemptive { get; set; }

    /// <summary>
    /// Candidate state when vetoed (Idle, Clean, Rejected, or Winner)
    /// </summary>
    [MaxLength(20)]
    public string CandidateStateAtVeto { get; set; } = "Idle";

    /// <summary>
    /// Whether this veto is currently active on the movie
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// When the veto was refunded (if applicable)
    /// </summary>
    public DateTime? RefundedAt { get; set; }

    // Navigation properties
    public virtual VotingRoom Room { get; set; } = null!;
    public virtual RoomParticipant Participant { get; set; } = null!;
    public virtual Movie Movie { get; set; } = null!;
}
