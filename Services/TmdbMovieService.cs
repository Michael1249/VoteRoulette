using System.Text.Json;
using System.Text.Json.Serialization;
using MoviePickerApp.Models;

namespace MoviePickerApp.Services;

/// <summary>
/// Real TMDB API service (requires API key)
/// </summary>
public class TmdbMovieService : IMovieService
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private const string BaseUrl = "https://api.themoviedb.org/3";

    public TmdbMovieService(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _apiKey = configuration["TmdbApiKey"] ?? throw new InvalidOperationException("TMDB API key not configured");
    }

    public async Task<List<MovieDto>> SearchAsync(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return new List<MovieDto>();
        }

        try
        {
            var url = $"{BaseUrl}/search/movie?api_key={_apiKey}&query={Uri.EscapeDataString(query)}";
            var response = await _httpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            var result = JsonSerializer.Deserialize<TmdbSearchResult>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (result?.Results == null)
            {
                return new List<MovieDto>();
            }

            return result.Results
                .Select(m => new MovieDto(
                    m.Id.ToString(),
                    m.Title,
                    m.Overview,
                    m.PosterPath != null ? $"https://image.tmdb.org/t/p/w500{m.PosterPath}" : null,
                    ParseYear(m.ReleaseDate)
                ))
                .ToList();
        }
        catch
        {
            // Log error in production
            return new List<MovieDto>();
        }
    }

    private static int? ParseYear(string? releaseDate)
    {
        if (string.IsNullOrWhiteSpace(releaseDate) || releaseDate.Length < 4)
        {
            return null;
        }

        return int.TryParse(releaseDate.Substring(0, 4), out var year) ? year : null;
    }

    // TMDB API response models
    private class TmdbSearchResult
    {
        public List<TmdbMovie>? Results { get; set; }
    }

    private class TmdbMovie
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public string? Overview { get; set; }
        
        [JsonPropertyName("poster_path")]
        public string? PosterPath { get; set; }
        
        [JsonPropertyName("release_date")]
        public string? ReleaseDate { get; set; }
    }
}
