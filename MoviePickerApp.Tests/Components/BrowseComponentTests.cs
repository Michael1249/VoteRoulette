using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MoviePickerApp.Components.Pages.Movies;
using MoviePickerApp.Models;
using MoviePickerApp.Services;
using MoviePickerApp.Data;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;
using Bunit.TestDoubles;

namespace MoviePickerApp.Tests.Components;

public class BrowseComponentTests : TestContext
{
    private readonly Mock<IMovieService> _mockMovieService;
    private readonly Mock<IMovieListService> _mockMovieListService;

    public BrowseComponentTests()
    {
        _mockMovieService = new Mock<IMovieService>();
        _mockMovieListService = new Mock<IMovieListService>();

        // Register mock services
        Services.AddSingleton(_mockMovieService.Object);
        Services.AddSingleton(_mockMovieListService.Object);
        
        // Add in-memory database for tests
        Services.AddDbContext<ApplicationDbContext>(options =>
            options.UseInMemoryDatabase("TestDb_" + Guid.NewGuid().ToString()));
        
        // Add authentication test services
        var authContext = this.AddTestAuthorization();
        authContext.SetAuthorized("test@example.com");
    }

    [Fact]
    public void Browse_RendersSearchInterface()
    {
        // Act
        var cut = RenderComponent<Browse>();

        // Assert
        var heading = cut.Find("h1");
        Assert.Contains("Search Movies", heading.TextContent);
        
        var searchInput = cut.Find("input.search-input");
        Assert.NotNull(searchInput);
        Assert.Equal("text", searchInput.GetAttribute("type"));
    }

    [Fact]
    public void Browse_ShowsSearchPrompt_WhenNoSearchPerformed()
    {
        // Act
        var cut = RenderComponent<Browse>();

        // Assert
        var prompt = cut.Find(".search-prompt");
        Assert.Contains("Start typing to search", prompt.TextContent);
    }

    [Fact]
    public async Task Browse_CallsMovieService_WhenSearchPerformed()
    {
        // Arrange
        var searchResults = new List<MovieDto>
        {
            new MovieDto("tmdb_1", "The Matrix", "A computer hacker learns the truth", "https://image.tmdb.org/poster1.jpg", 1999)
        };
        
        _mockMovieService
            .Setup(s => s.SearchAsync(It.IsAny<string>()))
            .ReturnsAsync(searchResults);

        var cut = RenderComponent<Browse>();
        var input = cut.Find("input.search-input");

        // Act
        await cut.InvokeAsync(() => input.Input("matrix"));
        
        // Wait for debounce
        await Task.Delay(600);

        // Assert
        _mockMovieService.Verify(s => s.SearchAsync("matrix"), Times.Once);
    }

    [Fact]
    public async Task Browse_DisplaysSearchResults_WhenMoviesFound()
    {
        // Arrange
        var searchResults = new List<MovieDto>
        {
            new MovieDto("tmdb_1", "The Matrix", "A computer hacker", "https://image.tmdb.org/poster1.jpg", 1999),
            new MovieDto("tmdb_2", "The Matrix Reloaded", "Neo and Trinity continue", "https://image.tmdb.org/poster2.jpg", 2003)
        };
        
        _mockMovieService
            .Setup(s => s.SearchAsync(It.IsAny<string>()))
            .ReturnsAsync(searchResults);

        var cut = RenderComponent<Browse>();
        var input = cut.Find("input.search-input");

        // Act
        await cut.InvokeAsync(() => input.Input("matrix"));
        await Task.Delay(600);

        // Assert
        var resultsHeader = cut.Find(".results-header");
        Assert.Contains("Found 2 movie(s)", resultsHeader.TextContent);
        
        var movieCards = cut.FindAll(".movie-card");
        Assert.Equal(2, movieCards.Count);
    }

    [Fact(Skip = "Async timing issue with Blazor rendering - covered by integration tests")]
    public async Task Browse_ShowsLoadingIndicator_WhileSearching()
    {
        // Arrange
        var tcs = new TaskCompletionSource<List<MovieDto>>();
        
        _mockMovieService
            .Setup(s => s.SearchAsync(It.IsAny<string>()))
            .Returns(tcs.Task);

        var cut = RenderComponent<Browse>();
        var input = cut.Find("input.search-input");

        // Act
        await cut.InvokeAsync(() => input.Input("matrix"));
        await Task.Delay(600);

        // Assert - should show loading
        var loadingIndicator = cut.Find(".search-loading");
        Assert.Contains("Searching", loadingIndicator.TextContent);

        // Complete the task
        tcs.SetResult(new List<MovieDto>());
    }

    [Fact]
    public async Task Browse_ShowsErrorMessage_WhenSearchFails()
    {
        // Arrange
        _mockMovieService
            .Setup(s => s.SearchAsync(It.IsAny<string>()))
            .ThrowsAsync(new Exception("API Error"));

        var cut = RenderComponent<Browse>();
        var input = cut.Find("input.search-input");

        // Act
        await cut.InvokeAsync(() => input.Input("matrix"));
        await Task.Delay(600);

        // Assert
        var errorDiv = cut.Find(".search-error");
        Assert.NotNull(errorDiv);
    }

    [Fact]
    public void Browse_DoesNotSearchWithEmptyQuery()
    {
        // Arrange
        var cut = RenderComponent<Browse>();
        var input = cut.Find("input.search-input");

        // Act
        input.Input("");

        // Assert
        _mockMovieService.Verify(s => s.SearchAsync(It.IsAny<string>()), Times.Never);
        
        var prompt = cut.Find(".search-prompt");
        Assert.Contains("Start typing to search", prompt.TextContent);
    }
}
