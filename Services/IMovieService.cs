using MoviePickerApp.Models;

namespace MoviePickerApp.Services;

/// <summary>
/// Service for searching and retrieving movie data
/// </summary>
public interface IMovieService
{
    /// <summary>
    /// Search for movies by title
    /// </summary>
    Task<List<MovieDto>> SearchAsync(string query);
    
    /// <summary>
    /// Get detailed information about a specific movie
    /// </summary>
    Task<MovieDetailsDto?> GetMovieDetailsAsync(string externalId);
}
