using System.ComponentModel.DataAnnotations;

namespace MoviePickerApp.Models;

/// <summary>
/// Tracks guest user sessions and their temporary display names.
/// Used to enforce global display name uniqueness for non-registered users.
/// </summary>
public class GuestSession
{
    [Key]
    public Guid SessionId { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Unique display name for this guest (enforced globally with registered users)
    /// </summary>
    [Required]
    [MaxLength(50)]
    public required string DisplayName { get; set; }

    /// <summary>
    /// When this guest session was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this guest session expires (typically 24 hours)
    /// </summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>
    /// Last activity timestamp for extending session
    /// </summary>
    public DateTime LastActivityAt { get; set; } = DateTime.UtcNow;
}
