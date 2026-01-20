namespace MoviePickerApp.Models;

/// <summary>
/// DTO for movie data from TMDB API or other sources
/// </summary>
public record MovieDto(
    string ExternalId,
    string Title,
    string? Description,
    string? PosterUrl,
    int? ReleaseYear
);
