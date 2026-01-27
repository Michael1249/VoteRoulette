using MoviePickerApp.Models;

namespace MoviePickerApp.Services;

/// <summary>
/// Mock implementation of IMovieService for testing (no API key required)
/// </summary>
public class MockTmdbMovieService : IMovieService
{
    public Task<List<MovieDto>> SearchAsync(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Task.FromResult(new List<MovieDto>());
        }

        // Return hardcoded movie results
        var movies = new List<MovieDto>
        {
            new("tt0111161", "The Shawshank Redemption", "Two imprisoned men bond over a number of years.", "https://image.tmdb.org/t/p/w500/placeholder1.jpg", 1994),
            new("tt0068646", "The Godfather", "The aging patriarch of an organized crime dynasty transfers control to his reluctant son.", "https://image.tmdb.org/t/p/w500/placeholder2.jpg", 1972),
            new("tt0468569", "The Dark Knight", "When the menace known as the Joker wreaks havoc on Gotham.", "https://image.tmdb.org/t/p/w500/placeholder3.jpg", 2008),
            new("tt0137523", "Fight Club", "An insomniac office worker forms an underground fight club.", "https://image.tmdb.org/t/p/w500/placeholder4.jpg", 1999),
            new("tt0109830", "Forrest Gump", "The presidencies of Kennedy and Johnson unfold through the perspective of an Alabama man.", "https://image.tmdb.org/t/p/w500/placeholder5.jpg", 1994)
        };

        // Simple filter - return movies that contain the search query
        var filtered = movies
            .Where(m => m.Title.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return Task.FromResult(filtered.Count > 0 ? filtered : movies.Take(3).ToList());
    }

    public Task<MovieDetailsDto?> GetMovieDetailsAsync(string externalId)
    {
        // Return mock detailed movie data
        var details = new MovieDetailsDto(
            externalId,
            "Mock Movie",
            "This is a mock movie description for testing purposes.",
            "https://image.tmdb.org/t/p/w500/placeholder.jpg",
            2024,
            "A thrilling mock adventure",
            120,
            8.5,
            new List<string> { "Action", "Adventure", "Drama" },
            "tt1234567"
        );

        return Task.FromResult<MovieDetailsDto?>(details);
    }
}
