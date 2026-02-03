using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;
using MoviePickerApp.Data;
using MoviePickerApp.Models;
using MoviePickerApp.Services;

namespace MoviePickerApp.Tests.Services;

/// <summary>
/// Tests for roulette functionality in RoomService.
/// Focus: Ensure movies are loaded, ordered deterministically, and handle edge cases.
/// </summary>
public class RoomServiceRouletteTests
{
    private readonly ApplicationDbContext _context;
    private readonly RoomService _roomService;
    private readonly RoomConnectionService _connectionService;
    private readonly RoomNotificationService _notificationService;

    public RoomServiceRouletteTests()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new ApplicationDbContext(options);
        var logger = new LoggerFactory().CreateLogger<RoomService>();
        _connectionService = new RoomConnectionService();
        _notificationService = new RoomNotificationService();
        var mockServiceProvider = new Mock<IServiceProvider>();
        _roomService = new RoomService(_context, logger, mockServiceProvider.Object, _connectionService, _notificationService);
    }

    private async Task<Guid> CreateListWithMoviesAsync(int movieCount = 5)
    {
        var listId = Guid.NewGuid();
        var list = new MovieList
        {
            ListId = listId,
            Title = "Test Roulette List",
            OwnerId = "test-owner",
            IsPublic = true
        };
        _context.MovieLists.Add(list);

        // Add movies with deterministic timestamps
        for (int i = 0; i < movieCount; i++)
        {
            var movie = new Movie
            {
                MovieId = Guid.NewGuid(),
                Title = $"Movie {i + 1}",
                ReleaseYear = 2000 + i,
                PreviewImageUrl = $"/posters/movie{i + 1}.jpg",
                Genres = "Action"
            };
            _context.Movies.Add(movie);
            
            // AddedAt increases by 1 hour for each movie (deterministic ordering)
            _context.MovieListItems.Add(new MovieListItem
            {
                MovieListId = listId,
                MovieId = movie.MovieId,
                AddedAt = DateTime.UtcNow.AddHours(i)
            });
        }

        await _context.SaveChangesAsync();
        return listId;
    }

    [Fact]
    public async Task GetRoomState_IncludesAvailableMovies()
    {
        // Arrange
        var listId = await CreateListWithMoviesAsync(5);
        
        // Join room to create voting room
        await _roomService.JoinRoomAsync(listId, "Alice", "user-alice", "conn1");

        // Act
        var roomState = await _roomService.GetRoomStateAsync(listId);

        // Assert
        Assert.NotNull(roomState.AvailableMovies);
        Assert.Equal(5, roomState.AvailableMovies.Count);
        
        // Verify movie data is complete
        foreach (var movie in roomState.AvailableMovies)
        {
            Assert.NotEqual(Guid.Empty, movie.MovieId);
            Assert.NotEmpty(movie.Title);
            Assert.NotNull(movie.PosterPath);
        }
    }

    [Fact]
    public async Task GetRoomState_MoviesOrderedByAddedAt_Deterministic()
    {
        // This is CRITICAL for animation sync - all clients must see same order
        
        // Arrange
        var listId = await CreateListWithMoviesAsync(5);
        await _roomService.JoinRoomAsync(listId, "Alice", "user-alice", "conn1");

        // Act - Get state multiple times
        var state1 = await _roomService.GetRoomStateAsync(listId);
        var state2 = await _roomService.GetRoomStateAsync(listId);

        // Assert - Order must be identical across calls
        Assert.Equal(5, state1.AvailableMovies.Count);
        Assert.Equal(5, state2.AvailableMovies.Count);

        for (int i = 0; i < 5; i++)
        {
            Assert.Equal(state1.AvailableMovies[i].MovieId, state2.AvailableMovies[i].MovieId);
            Assert.Equal($"Movie {i + 1}", state1.AvailableMovies[i].Title);
        }
    }

    [Fact]
    public async Task GetRoomState_EmptyList_ReturnsEmptyMovies()
    {
        // Arrange - List with no movies
        var listId = Guid.NewGuid();
        var list = new MovieList
        {
            ListId = listId,
            Title = "Empty List",
            OwnerId = "test-owner"
        };
        _context.MovieLists.Add(list);
        await _context.SaveChangesAsync();
        
        await _roomService.JoinRoomAsync(listId, "Alice", "user-alice", "conn1");

        // Act
        var roomState = await _roomService.GetRoomStateAsync(listId);

        // Assert
        Assert.NotNull(roomState.AvailableMovies);
        Assert.Empty(roomState.AvailableMovies);
    }

    [Fact]
    public async Task GetRoomState_SmallList_ReturnsAllMovies()
    {
        // Arrange - Only 2 movies (less than 7 visible cards)
        var listId = await CreateListWithMoviesAsync(2);
        await _roomService.JoinRoomAsync(listId, "Alice", "user-alice", "conn1");

        // Act
        var roomState = await _roomService.GetRoomStateAsync(listId);

        // Assert
        Assert.Equal(2, roomState.AvailableMovies.Count);
        
        // UI should repeat these 2 movies to fill 7+ visible slots
        // But that's UI concern, not service concern
    }

    [Fact]
    public async Task GetRoomState_MoviesIncludePosterUrls()
    {
        // Arrange
        var listId = await CreateListWithMoviesAsync(3);
        await _roomService.JoinRoomAsync(listId, "Alice", "user-alice", "conn1");

        // Act
        var roomState = await _roomService.GetRoomStateAsync(listId);

        // Assert - All movies have poster paths
        Assert.All(roomState.AvailableMovies, movie =>
        {
            Assert.NotNull(movie.PosterPath);
            Assert.StartsWith("/posters/", movie.PosterPath);
        });
    }

    [Fact]
    public async Task GetRoomState_MoviesIncludeMetadata()
    {
        // Arrange
        var listId = await CreateListWithMoviesAsync(3);
        await _roomService.JoinRoomAsync(listId, "Alice", "user-alice", "conn1");

        // Act
        var roomState = await _roomService.GetRoomStateAsync(listId);

        // Assert - Movies have complete metadata for UI display
        var firstMovie = roomState.AvailableMovies[0];
        Assert.Equal("Movie 1", firstMovie.Title);
        Assert.Equal(2000, firstMovie.ReleaseYear);
        Assert.Equal("Action", firstMovie.Genres);
        Assert.NotNull(firstMovie.PosterPath);
    }

    [Fact]
    public async Task JoinRoom_AlsoLoadsAvailableMovies()
    {
        // Arrange
        var listId = await CreateListWithMoviesAsync(4);

        // Act - JoinRoom should return full state including movies
        var roomState = await _roomService.JoinRoomAsync(listId, "Alice", "user-alice", "conn1");

        // Assert
        Assert.NotNull(roomState.AvailableMovies);
        Assert.Equal(4, roomState.AvailableMovies.Count);
        Assert.Equal("Movie 1", roomState.AvailableMovies[0].Title);
    }

    [Fact]
    public async Task GetRoomState_IncludesAllMovies_EvenIfCandidateSelected()
    {
        // This test documents behavior: all movies should be in AvailableMovies
        // regardless of which one is current candidate
        // (Roulette shows all, highlights current)
        
        // Arrange
        var listId = await CreateListWithMoviesAsync(5);
        await _roomService.JoinRoomAsync(listId, "Alice", "user-alice", "conn1");

        // Act
        var roomState = await _roomService.GetRoomStateAsync(listId);

        // Assert - Should have all 5 movies
        Assert.Equal(5, roomState.AvailableMovies.Count);
    }

    [Fact]
    public async Task GetRoomState_MultipleClients_SeeSameMovieOrder()
    {
        // Simulates multiple clients requesting state
        // Critical: They MUST see identical movie order for animation sync
        
        // Arrange
        var listId = await CreateListWithMoviesAsync(7);
        await _roomService.JoinRoomAsync(listId, "Alice", "user-alice", "conn1");
        await _roomService.JoinRoomAsync(listId, "Bob", "user-bob", "conn2");
        await _roomService.JoinRoomAsync(listId, "Carol", "user-carol", "conn3");

        // Act - Multiple clients get state
        var aliceState = await _roomService.GetRoomStateAsync(listId);
        var bobState = await _roomService.GetRoomStateAsync(listId);
        var carolState = await _roomService.GetRoomStateAsync(listId);

        // Assert - All see identical movie order
        Assert.Equal(7, aliceState.AvailableMovies.Count);
        Assert.Equal(7, bobState.AvailableMovies.Count);
        Assert.Equal(7, carolState.AvailableMovies.Count);

        for (int i = 0; i < 7; i++)
        {
            var aliceMovieId = aliceState.AvailableMovies[i].MovieId;
            var bobMovieId = bobState.AvailableMovies[i].MovieId;
            var carolMovieId = carolState.AvailableMovies[i].MovieId;
            
            Assert.Equal(aliceMovieId, bobMovieId);
            Assert.Equal(bobMovieId, carolMovieId);
        }
    }

    [Fact]
    public async Task GetRoomState_LargeList_LoadsAllMovies()
    {
        // Arrange - 20 movies (more than visible in roulette)
        var listId = await CreateListWithMoviesAsync(20);
        await _roomService.JoinRoomAsync(listId, "Alice", "user-alice", "conn1");

        // Act
        var roomState = await _roomService.GetRoomStateAsync(listId);

        // Assert - Should load all 20 (UI will handle scrolling)
        Assert.Equal(20, roomState.AvailableMovies.Count);
        
        // Verify deterministic order
        for (int i = 0; i < 20; i++)
        {
            Assert.Equal($"Movie {i + 1}", roomState.AvailableMovies[i].Title);
        }
    }
}
