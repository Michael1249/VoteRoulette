using System.ComponentModel.DataAnnotations;

namespace MoviePickerApp.Models;

/// <summary>
/// Junction table for many-to-many relationship between MovieLists and Movies
/// Allows a movie to belong to multiple lists
/// </summary>
public class MovieListItem
{
    [Key]
    public Guid MovieListItemId { get; set; } = Guid.NewGuid();

    [Required]
    public Guid MovieListId { get; set; }

    [Required]
    public Guid MovieId { get; set; }

    public DateTime AddedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Optional display order for sorting movies within a list
    /// </summary>
    public int? DisplayOrder { get; set; }

    // Navigation properties
    public virtual MovieList MovieList { get; set; } = null!;
    public virtual Movie Movie { get; set; } = null!;
}
