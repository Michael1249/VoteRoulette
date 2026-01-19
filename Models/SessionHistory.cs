using System.ComponentModel.DataAnnotations;

namespace MoviePickerApp.Models;

/// <summary>
/// Track completed voting sessions
/// </summary>
public class SessionHistory
{
    [Key]
    public Guid HistoryId { get; set; } = Guid.NewGuid();

    public Guid RoomId { get; set; }
    public Guid WinnerMovieId { get; set; }

    public DateTime ConcludedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Number of participants when session concluded
    /// </summary>
    public int ParticipantCount { get; set; }

    /// <summary>
    /// Total vetoes cast during this session
    /// </summary>
    public int VetosUsed { get; set; }

    /// <summary>
    /// How many times wheel was spun
    /// </summary>
    public int SpinCount { get; set; }

    // Navigation properties
    public virtual VotingRoom Room { get; set; } = null!;
    public virtual Movie WinnerMovie { get; set; } = null!;
}
