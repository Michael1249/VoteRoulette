using System.ComponentModel.DataAnnotations;

namespace MoviePickerApp.Models;

/// <summary>
/// Persistent voting room tied to a movie list (one room per list)
/// </summary>
public class VotingRoom
{
    [Key]
    public Guid RoomId { get; set; } = Guid.NewGuid();

    /// <summary>
    /// The movie list this room is permanently tied to (one-to-one)
    /// </summary>
    public Guid ListId { get; set; }

    /// <summary>
    /// 6-character room code for joining (ABCDEF format)
    /// </summary>
    [Required]
    [MaxLength(6)]
    public required string RoomCode { get; set; }

    /// <summary>
    /// When the room was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Last activity timestamp
    /// </summary>
    public DateTime LastActivityAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Whether the room is currently active (inactive rooms can be reactivated)
    /// </summary>
    public bool IsActive { get; set; } = true;

    // Navigation properties
    public virtual MovieList List { get; set; } = null!;
    public virtual ICollection<RoomParticipant> Participants { get; set; } = new List<RoomParticipant>();
    public virtual ICollection<CastedVeto> CastedVetos { get; set; } = new List<CastedVeto>();
    public virtual ICollection<RoomAction> RoomActions { get; set; } = new List<RoomAction>();
}
