using System.ComponentModel.DataAnnotations;

namespace MoviePickerApp.Models;

/// <summary>
/// Many-to-many relationship for list edit permissions
/// </summary>
public class ListAdmin
{
    [Key]
    public Guid ListAdminId { get; set; } = Guid.NewGuid();

    public Guid ListId { get; set; }

    [Required]
    [MaxLength(450)]
    public required string UserId { get; set; }

    public DateTime GrantedAt { get; set; } = DateTime.UtcNow;

    [Required]
    [MaxLength(450)]
    public required string GrantedBy { get; set; }

    // Navigation properties
    public virtual MovieList List { get; set; } = null!;
    public virtual ApplicationUser User { get; set; } = null!;
    public virtual ApplicationUser GrantedByUser { get; set; } = null!;
}
