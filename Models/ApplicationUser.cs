using Microsoft.AspNetCore.Identity;

namespace MoviePickerApp.Models;

/// <summary>
/// Extended IdentityUser for application-specific user data
/// </summary>
public class ApplicationUser : IdentityUser
{
    /// <summary>
    /// User's display name shown in UI and rooms
    /// </summary>
    public required string DisplayName { get; set; }

    /// <summary>
    /// When the user account was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public virtual ICollection<MovieList> OwnedLists { get; set; } = new List<MovieList>();
    public virtual ICollection<ListAdmin> AdminPermissions { get; set; } = new List<ListAdmin>();
    public virtual ICollection<Movie> AddedMovies { get; set; } = new List<Movie>();
}
