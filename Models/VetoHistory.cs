using System.ComponentModel.DataAnnotations;

namespace MoviePickerApp.Models;

/// <summary>
/// Track veto usage during countdown phase
/// </summary>
public class VetoHistory
{
    [Key]
    public Guid VetoId { get; set; } = Guid.NewGuid();

    public Guid RoomId { get; set; }
    public Guid ParticipantId { get; set; }
    public Guid MovieId { get; set; }

    public DateTime VetoedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// State when veto was cast (should be "countdown")
    /// </summary>
    [Required]
    [MaxLength(50)]
    public required string RoomStateAtVeto { get; set; }

    // Navigation properties
    public virtual VotingRoom Room { get; set; } = null!;
    public virtual RoomParticipant Participant { get; set; } = null!;
    public virtual Movie Movie { get; set; } = null!;
}
