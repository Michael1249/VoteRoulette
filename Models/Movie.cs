using System.ComponentModel.DataAnnotations;

namespace MoviePickerApp.Models;

/// <summary>
/// Individual movie entry within a list
/// </summary>
public class Movie
{
    [Key]
    public Guid MovieId { get; set; } = Guid.NewGuid();

    [Required]
    [MaxLength(255)]
    public required string Title { get; set; }

    [MaxLength(2000)]
    public string? Description { get; set; }

    [MaxLength(500)]
    public string? PreviewImageUrl { get; set; }

    /// <summary>
    /// Release year of the movie
    /// </summary>
    public int? ReleaseYear { get; set; }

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
    public virtual ApplicationUser? AddedBy { get; set; }
    public virtual ICollection<MovieListItem> MovieListItems { get; set; } = new List<MovieListItem>();
    public virtual ICollection<VetoHistory> VetoHistory { get; set; } = new List<VetoHistory>();
}
