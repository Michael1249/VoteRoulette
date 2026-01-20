using MoviePickerApp.Services;
using Xunit;

namespace MoviePickerApp.Tests.Services;

public class MockTmdbMovieServiceTests
{
    [Fact]
    public async Task SearchAsync_ReturnsResults_WhenQueryProvided()
    {
        // Arrange
        var service = new MockTmdbMovieService();

        // Act
        var result = await service.SearchAsync("Godfather");

        // Assert
        Assert.NotEmpty(result);
        Assert.Contains(result, m => m.Title.Contains("Godfather"));
    }

    [Fact]
    public async Task SearchAsync_ReturnsEmpty_WhenQueryIsEmpty()
    {
        // Arrange
        var service = new MockTmdbMovieService();

        // Act
        var result = await service.SearchAsync("");

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task SearchAsync_ReturnsDefaultMovies_WhenNoMatch()
    {
        // Arrange
        var service = new MockTmdbMovieService();

        // Act
        var result = await service.SearchAsync("NonExistentMovie12345");

        // Assert
        Assert.NotEmpty(result);
        Assert.True(result.Count <= 3); // Should return top 3 default movies
    }

    [Fact]
    public async Task SearchAsync_MovieDtoHasCorrectStructure()
    {
        // Arrange
        var service = new MockTmdbMovieService();

        // Act
        var result = await service.SearchAsync("Shawshank");

        // Assert
        Assert.NotEmpty(result);
        var movie = result.First();
        Assert.NotNull(movie.ExternalId);
        Assert.NotNull(movie.Title);
        Assert.NotNull(movie.Description);
        Assert.NotNull(movie.PosterUrl);
        Assert.NotNull(movie.ReleaseYear);
    }
}
