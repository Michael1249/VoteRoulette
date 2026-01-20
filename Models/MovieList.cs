using System.ComponentModel.DataAnnotations;

namespace MoviePickerApp.Models;

/// <summary>
/// Collection of movies for voting sessions
/// </summary>
public class MovieList
{
    [Key]
    public Guid ListId { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Owner user ID (from AspNetUsers)
    /// </summary>
    [Required]
    [MaxLength(450)]
    public required string OwnerId { get; set; }

    [Required]
    [MaxLength(200)]
    public required string Title { get; set; }

    [MaxLength(1000)]
    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// All lists are public by default (v1 scope)
    /// </summary>
    public bool IsPublic { get; set; } = true;

    // Navigation properties
    public virtual ApplicationUser Owner { get; set; } = null!;
    public virtual ICollection<ListAdmin> Admins { get; set; } = new List<ListAdmin>();
    public virtual ICollection<MovieListItem> MovieListItems { get; set; } = new List<MovieListItem>();
    public virtual ICollection<VotingRoom> VotingRooms { get; set; } = new List<VotingRoom>();
}
