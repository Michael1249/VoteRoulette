using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Moq;
using Moq.Protected;
using MoviePickerApp.Services;
using Xunit;

namespace MoviePickerApp.Tests.Services;

public class TmdbMovieServiceTests
{
    private Mock<HttpMessageHandler> CreateMockHttpMessageHandler(string jsonResponse, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        var mockHandler = new Mock<HttpMessageHandler>();
        mockHandler
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>()
            )
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = statusCode,
                Content = new StringContent(jsonResponse)
            });
        return mockHandler;
    }

    private IConfiguration CreateMockConfiguration(string apiKey = "test-api-key-123")
    {
        var config = new Dictionary<string, string>
        {
            { "TmdbApiKey", apiKey }
        };
        return new ConfigurationBuilder()
            .AddInMemoryCollection(config!)
            .Build();
    }

    [Fact]
    public async Task SearchAsync_ReturnsMovies_WhenApiReturnsResults()
    {
        // Arrange
        var jsonResponse = @"{
            ""results"": [
                {
                    ""id"": 27205,
                    ""title"": ""Inception"",
                    ""overview"": ""A thief who enters dreams to steal secrets."",
                    ""poster_path"": ""/9gk7adHYeDvHkCSEqAvQNLV5Uge.jpg"",
                    ""release_date"": ""2010-07-16""
                },
                {
                    ""id"": 155,
                    ""title"": ""The Dark Knight"",
                    ""overview"": ""Batman raises the stakes in his war on crime."",
                    ""poster_path"": ""/qJ2tW6WMUDux911r6m7haRef0WH.jpg"",
                    ""release_date"": ""2008-07-18""
                }
            ]
        }";

        var mockHandler = CreateMockHttpMessageHandler(jsonResponse);
        var httpClient = new HttpClient(mockHandler.Object);
        var config = CreateMockConfiguration();
        var service = new TmdbMovieService(httpClient, config);

        // Act
        var result = await service.SearchAsync("inception");

        // Assert
        Assert.NotNull(result);
        Assert.Equal(2, result.Count);
        
        Assert.Equal("27205", result[0].ExternalId);
        Assert.Equal("Inception", result[0].Title);
        Assert.Equal("A thief who enters dreams to steal secrets.", result[0].Description);
        Assert.Equal("https://image.tmdb.org/t/p/w500/9gk7adHYeDvHkCSEqAvQNLV5Uge.jpg", result[0].PosterUrl);
        Assert.Equal(2010, result[0].ReleaseYear);
        
        Assert.Equal("155", result[1].ExternalId);
        Assert.Equal("The Dark Knight", result[1].Title);
    }

    [Fact]
    public async Task SearchAsync_ReturnsEmpty_WhenQueryIsEmpty()
    {
        // Arrange
        var mockHandler = CreateMockHttpMessageHandler("{}");
        var httpClient = new HttpClient(mockHandler.Object);
        var config = CreateMockConfiguration();
        var service = new TmdbMovieService(httpClient, config);

        // Act
        var result = await service.SearchAsync("");

        // Assert
        Assert.Empty(result);
        
        // Verify no HTTP call was made for empty query
        mockHandler.Protected().Verify(
            "SendAsync",
            Times.Never(),
            ItExpr.IsAny<HttpRequestMessage>(),
            ItExpr.IsAny<CancellationToken>()
        );
    }

    [Fact]
    public async Task SearchAsync_ReturnsEmpty_WhenApiReturnsNoResults()
    {
        // Arrange
        var jsonResponse = @"{ ""results"": [] }";
        var mockHandler = CreateMockHttpMessageHandler(jsonResponse);
        var httpClient = new HttpClient(mockHandler.Object);
        var config = CreateMockConfiguration();
        var service = new TmdbMovieService(httpClient, config);

        // Act
        var result = await service.SearchAsync("nonexistentmovie12345");

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task SearchAsync_ReturnsEmpty_WhenApiCallFails()
    {
        // Arrange
        var mockHandler = CreateMockHttpMessageHandler("", HttpStatusCode.InternalServerError);
        var httpClient = new HttpClient(mockHandler.Object);
        var config = CreateMockConfiguration();
        var service = new TmdbMovieService(httpClient, config);

        // Act
        var result = await service.SearchAsync("inception");

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task SearchAsync_HandlesMoviesWithoutPoster()
    {
        // Arrange
        var jsonResponse = @"{
            ""results"": [
                {
                    ""id"": 123,
                    ""title"": ""Movie Without Poster"",
                    ""overview"": ""Test movie"",
                    ""poster_path"": null,
                    ""release_date"": ""2020-01-01""
                }
            ]
        }";

        var mockHandler = CreateMockHttpMessageHandler(jsonResponse);
        var httpClient = new HttpClient(mockHandler.Object);
        var config = CreateMockConfiguration();
        var service = new TmdbMovieService(httpClient, config);

        // Act
        var result = await service.SearchAsync("test");

        // Assert
        Assert.Single(result);
        Assert.Null(result[0].PosterUrl);
    }

    [Fact]
    public async Task SearchAsync_HandlesMoviesWithoutReleaseDate()
    {
        // Arrange
        var jsonResponse = @"{
            ""results"": [
                {
                    ""id"": 456,
                    ""title"": ""Unreleased Movie"",
                    ""overview"": ""Test movie"",
                    ""poster_path"": ""/test.jpg"",
                    ""release_date"": null
                }
            ]
        }";

        var mockHandler = CreateMockHttpMessageHandler(jsonResponse);
        var httpClient = new HttpClient(mockHandler.Object);
        var config = CreateMockConfiguration();
        var service = new TmdbMovieService(httpClient, config);

        // Act
        var result = await service.SearchAsync("test");

        // Assert
        Assert.Single(result);
        Assert.Null(result[0].ReleaseYear);
    }

    [Fact]
    public async Task SearchAsync_HandlesInvalidReleaseDate()
    {
        // Arrange
        var jsonResponse = @"{
            ""results"": [
                {
                    ""id"": 789,
                    ""title"": ""Bad Date Movie"",
                    ""overview"": ""Test movie"",
                    ""poster_path"": ""/test.jpg"",
                    ""release_date"": ""invalid""
                }
            ]
        }";

        var mockHandler = CreateMockHttpMessageHandler(jsonResponse);
        var httpClient = new HttpClient(mockHandler.Object);
        var config = CreateMockConfiguration();
        var service = new TmdbMovieService(httpClient, config);

        // Act
        var result = await service.SearchAsync("test");

        // Assert
        Assert.Single(result);
        Assert.Null(result[0].ReleaseYear);
    }

    [Fact]
    public void Constructor_ThrowsException_WhenApiKeyNotConfigured()
    {
        // Arrange
        var httpClient = new HttpClient();
        var config = new ConfigurationBuilder().Build(); // Empty config

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => 
            new TmdbMovieService(httpClient, config));
    }

    [Fact]
    public async Task SearchAsync_UsesCorrectApiUrl()
    {
        // Arrange
        var jsonResponse = @"{ ""results"": [] }";
        var mockHandler = CreateMockHttpMessageHandler(jsonResponse);
        var httpClient = new HttpClient(mockHandler.Object);
        var config = CreateMockConfiguration("my-api-key");
        var service = new TmdbMovieService(httpClient, config);

        // Act
        await service.SearchAsync("test movie");

        // Assert - Verify the correct URL was called (note: query is NOT URL encoded by HttpClient in this context)
        mockHandler.Protected().Verify(
            "SendAsync",
            Times.Once(),
            ItExpr.Is<HttpRequestMessage>(req =>
                req.Method == HttpMethod.Get &&
                req.RequestUri!.ToString().Contains("api.themoviedb.org/3/search/movie") &&
                req.RequestUri.ToString().Contains("api_key=my-api-key") &&
                req.RequestUri.ToString().Contains("query=test movie")
            ),
            ItExpr.IsAny<CancellationToken>()
        );
    }
}
