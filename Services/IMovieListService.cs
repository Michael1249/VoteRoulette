using MoviePickerApp.Models;

namespace MoviePickerApp.Services;

/// <summary>
/// Service for managing movie lists
/// </summary>
public interface IMovieListService
{
    /// <summary>
    /// Get a movie list by ID
    /// </summary>
    Task<MovieList?> GetByIdAsync(Guid listId);

    /// <summary>
    /// Get all lists owned by a specific user
    /// </summary>
    Task<List<MovieList>> GetAllForUserAsync(string userId);

    /// <summary>
    /// Create a new movie list
    /// </summary>
    Task<MovieList> CreateAsync(string userId, string title, string? description = null);

    /// <summary>
    /// Update an existing movie list
    /// </summary>
    Task<bool> UpdateAsync(Guid listId, string title, string? description);

    /// <summary>
    /// Delete a movie list
    /// </summary>
    Task<bool> DeleteAsync(Guid listId);

    /// <summary>
    /// Add a movie to a list
    /// </summary>
    Task<bool> AddMovieAsync(Guid listId, Guid movieId);
    
    /// <summary>
    /// Add a movie from external source (creates movie if it doesn't exist)
    /// </summary>
    Task<Movie> AddMovieFromExternalAsync(Guid listId, string externalId, string title, string? description = null, string? posterUrl = null, int? releaseYear = null, string? tagline = null, int? runtime = null, double? voteAverage = null, string? genres = null, string? imdbId = null);

    /// <summary>
    /// Remove a movie from a list
    /// </summary>
    Task<bool> RemoveMovieAsync(Guid listId, Guid movieId);

    /// <summary>
    /// Get all movies in a specific list
    /// </summary>
    Task<List<Movie>> GetMoviesInListAsync(Guid listId);
}
