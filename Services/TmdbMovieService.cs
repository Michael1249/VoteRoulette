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

    public async Task<MovieDetailsDto?> GetMovieDetailsAsync(string externalId)
    {
        if (string.IsNullOrWhiteSpace(externalId))
        {
            return null;
        }

        try
        {
            var url = $"{BaseUrl}/movie/{externalId}?api_key={_apiKey}";
            var response = await _httpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            var movie = JsonSerializer.Deserialize<TmdbMovieDetails>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (movie == null)
            {
                return null;
            }

            return new MovieDetailsDto(
                movie.Id.ToString(),
                movie.Title,
                movie.Overview,
                movie.PosterPath != null ? $"https://image.tmdb.org/t/p/w500{movie.PosterPath}" : null,
                ParseYear(movie.ReleaseDate),
                movie.Tagline,
                movie.Runtime,
                movie.VoteAverage,
                movie.Genres?.Select(g => g.Name).ToList(),
                movie.ImdbId
            );
        }
        catch
        {
            // Log error in production
            return null;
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

    private class TmdbMovieDetails
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public string? Overview { get; set; }
        public string? Tagline { get; set; }
        public int? Runtime { get; set; }
        
        [JsonPropertyName("poster_path")]
        public string? PosterPath { get; set; }
        
        [JsonPropertyName("release_date")]
        public string? ReleaseDate { get; set; }
        
        [JsonPropertyName("vote_average")]
        public double? VoteAverage { get; set; }
        
        [JsonPropertyName("imdb_id")]
        public string? ImdbId { get; set; }
        
        public List<TmdbGenre>? Genres { get; set; }
    }

    private class TmdbGenre
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }
}
