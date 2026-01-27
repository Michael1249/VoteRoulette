namespace MoviePickerApp.Models;

/// <summary>
/// Extended DTO for movie details with additional TMDB fields for preview
/// </summary>
public record MovieDetailsDto(
    string ExternalId,
    string Title,
    string? Description,
    string? PosterUrl,
    int? ReleaseYear,
    string? Tagline = null,
    int? Runtime = null,
    double? VoteAverage = null,
    List<string>? Genres = null,
    string? ImdbId = null
)
{
    /// <summary>
    /// Create MovieDetailsDto from basic MovieDto
    /// </summary>
    public static MovieDetailsDto FromMovieDto(MovieDto movie)
    {
        return new MovieDetailsDto(
            movie.ExternalId,
            movie.Title,
            movie.Description,
            movie.PosterUrl,
            movie.ReleaseYear
        );
    }
}
