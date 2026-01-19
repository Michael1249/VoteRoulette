using System.ComponentModel.DataAnnotations;

namespace MoviePickerApp.Models;

/// <summary>
/// Individual movie entry within a list
/// </summary>
public class Movie
{
    [Key]
    public Guid MovieId { get; set; } = Guid.NewGuid();

    public Guid ListId { get; set; }

    [Required]
    [MaxLength(255)]
    public required string Title { get; set; }

    [MaxLength(2000)]
    public string? Description { get; set; }

    [MaxLength(500)]
    public string? PreviewImageUrl { get; set; }

    /// <summary>
    /// External movie ID for future API integration (TMDB/IMDB)
    /// </summary>
    [MaxLength(100)]
    public string? ExternalMovieId { get; set; }

    public DateTime AddedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// User who added this movie (nullable)
    /// </summary>
    [MaxLength(450)]
    public string? AddedByUserId { get; set; }

    // Navigation properties
    public virtual MovieList List { get; set; } = null!;
    public virtual ApplicationUser? AddedBy { get; set; }
    public virtual ICollection<VetoHistory> VetoHistory { get; set; } = new List<VetoHistory>();
}
