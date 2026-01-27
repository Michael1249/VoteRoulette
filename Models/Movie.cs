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

    /// <summary>
    /// Movie tagline
    /// </summary>
    [MaxLength(500)]
    public string? Tagline { get; set; }

    /// <summary>
    /// Runtime in minutes
    /// </summary>
    public int? Runtime { get; set; }

    /// <summary>
    /// TMDB vote average (rating)
    /// </summary>
    public double? VoteAverage { get; set; }

    /// <summary>
    /// Comma-separated list of genres
    /// </summary>
    [MaxLength(500)]
    public string? Genres { get; set; }

    /// <summary>
    /// IMDB ID
    /// </summary>
    [MaxLength(50)]
    public string? ImdbId { get; set; }

    public DateTime AddedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// User who added this movie (nullable)
    /// </summary>
    [MaxLength(450)]
    public string? AddedByUserId { get; set; }

    // Navigation properties
    public virtual ApplicationUser? AddedBy { get; set; }
    public virtual ICollection<MovieListItem> MovieListItems { get; set; } = new List<MovieListItem>();
    public virtual ICollection<CastedVeto> CastedVetos { get; set; } = new List<CastedVeto>();
    public virtual ICollection<RoomAction> RoomActions { get; set; } = new List<RoomAction>();
}
