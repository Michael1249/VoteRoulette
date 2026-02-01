using Bunit;
using Bunit.TestDoubles;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MoviePickerApp.Components.Pages.Room;
using MoviePickerApp.Data;
using MoviePickerApp.Models;
using MoviePickerApp.Services;
using Xunit;

namespace MoviePickerApp.Tests.Components;

public class CreateRoomComponentTests : TestContext
{
    private readonly ApplicationDbContext _dbContext;
    private readonly string _testUserId = "test-user-123";

    public CreateRoomComponentTests()
    {
        // Set up authentication
        var authContext = this.AddTestAuthorization();
        authContext.SetAuthorized(_testUserId);
        authContext.SetClaims(
            new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, _testUserId),
            new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, "Test User"));

        // Set up in-memory database
        var dbOptions = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"TestDb_{Guid.NewGuid()}")
            .Options;

        _dbContext = new ApplicationDbContext(dbOptions);
        Services.AddSingleton(_dbContext);

        // Register services
        Services.AddScoped<IMovieListService, MovieListService>();
        Services.AddScoped<IMovieService, MockTmdbMovieService>();
        Services.AddScoped<IRoomService, RoomService>();
        Services.AddScoped<IRoomConnectionService, RoomConnectionService>();
        Services.AddScoped<IDisplayNameService, DisplayNameService>();
    }

    [Fact]
    public async Task ClickingListTile_ShouldNavigateToRoomSession()
    {
        // ARRANGE: Create a test list
        var testListId = Guid.NewGuid();
        var testList = new MovieList
        {
            ListId = testListId,
            OwnerId = _testUserId,
            Title = "Test Movie List",
            CreatedAt = DateTime.UtcNow,
            IsPublic = false
        };
        _dbContext.MovieLists.Add(testList);
        await _dbContext.SaveChangesAsync();

        // Render the component
        var cut = RenderComponent<Create>();
        
        // Wait for lists to load
        await Task.Delay(500);
        cut.WaitForState(() => cut.FindAll(".movie-card").Count > 0, timeout: TimeSpan.FromSeconds(5));

        // ACT: Find and click the list tile
        var listTile = cut.Find(".movie-card");
        listTile.Click();

        // ASSERT: Should navigate to room session with the list ID
        var navMan = Services.GetRequiredService<Bunit.TestDoubles.FakeNavigationManager>();
        navMan.Uri.Should().EndWith($"/room/session/{testListId}");
    }

    [Fact]
    public async Task CreatePage_ShouldDisplayUserLists()
    {
        // ARRANGE: Create test lists
        var list1 = new MovieList
        {
            ListId = Guid.NewGuid(),
            OwnerId = _testUserId,
            Title = "My Action Movies",
            CreatedAt = DateTime.UtcNow,
            IsPublic = false
        };
        var list2 = new MovieList
        {
            ListId = Guid.NewGuid(),
            OwnerId = _testUserId,
            Title = "My Comedies",
            CreatedAt = DateTime.UtcNow,
            IsPublic = false
        };
        _dbContext.MovieLists.AddRange(list1, list2);
        await _dbContext.SaveChangesAsync();

        // ACT: Render the component
        var cut = RenderComponent<Create>();
        
        // Wait for lists to load
        await Task.Delay(500);
        cut.WaitForState(() => cut.FindAll(".movie-card").Count > 0, timeout: TimeSpan.FromSeconds(5));

        // ASSERT: Both lists should be displayed
        var markup = cut.Markup;
        markup.Should().Contain("My Action Movies");
        markup.Should().Contain("My Comedies");
        
        var listTiles = cut.FindAll(".movie-card");
        listTiles.Count.Should().BeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task CreatePage_ShouldDisplayPublicLists()
    {
        // ARRANGE: Create a public list from another user
        var publicList = new MovieList
        {
            ListId = Guid.NewGuid(),
            OwnerId = "other-user",
            Title = "Popular Action Movies",
            CreatedAt = DateTime.UtcNow,
            IsPublic = true
        };
        _dbContext.MovieLists.Add(publicList);
        await _dbContext.SaveChangesAsync();

        // ACT: Render the component
        var cut = RenderComponent<Create>();
        
        // Wait for lists to load
        await Task.Delay(500);
        cut.WaitForState(() => cut.Markup.Contains("Popular Action Movies"), timeout: TimeSpan.FromSeconds(5));

        // ASSERT: Public list should be displayed
        var markup = cut.Markup;
        markup.Should().Contain("Popular Action Movies");
        markup.Should().Contain("Public Collections");
    }
}
