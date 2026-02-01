using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Xunit;
using MoviePickerApp.Data;
using MoviePickerApp.Models;

namespace MoviePickerApp.Tests.Integration;

/// <summary>
/// Tests to validate data availability for roulette UI.
/// Before implementing complex UI, verify we have the data we need.
/// </summary>
public class RouletteDataTests
{
    private readonly ApplicationDbContext _context;

    public RouletteDataTests()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new ApplicationDbContext(options);
    }

    [Fact]
    public async Task MovieList_HasMoviesWithPosters()
    {
        // Arrange - Create list with movies
        var listId = Guid.NewGuid();
        var list = new MovieList
        {
            ListId = listId,
            Title = "Test Roulette List",
            OwnerId = "test-owner",
            IsPublic = true
        };
        _context.MovieLists.Add(list);

        // Add some movies with posters
        var movies = new[]
        {
            new Movie
            {
                MovieId = Guid.NewGuid(),
                Title = "The Matrix",
                ReleaseYear = 1999,
                PreviewImageUrl = "/posters/matrix.jpg",
                Genres = "Action, Sci-Fi"
            },
            new Movie
            {
                MovieId = Guid.NewGuid(),
                Title = "Inception",
                ReleaseYear = 2010,
                PreviewImageUrl = "/posters/inception.jpg",
                Genres = "Action, Sci-Fi, Thriller"
            },
            new Movie
            {
                MovieId = Guid.NewGuid(),
                Title = "The Godfather",
                ReleaseYear = 1972,
                PreviewImageUrl = "/posters/godfather.jpg",
                Genres = "Crime, Drama"
            }
        };

        foreach (var movie in movies)
        {
            _context.Movies.Add(movie);
            _context.MovieListItems.Add(new MovieListItem
            {
                MovieListId = listId,
                MovieId = movie.MovieId,
                AddedAt = DateTime.UtcNow
            });
        }

        await _context.SaveChangesAsync();

        // Act - Query as we would for roulette
        var loadedList = await _context.MovieLists
            .Include(l => l.MovieListItems)
                .ThenInclude(item => item.Movie)
            .FirstOrDefaultAsync(l => l.ListId == listId);

        // Assert
        Assert.NotNull(loadedList);
        Assert.Equal(3, loadedList.MovieListItems.Count);
        
        // Verify all movies have posters
        var moviesWithPosters = loadedList.MovieListItems
            .Select(item => item.Movie)
            .Where(m => !string.IsNullOrEmpty(m.PreviewImageUrl))
            .ToList();
        
        Assert.Equal(3, moviesWithPosters.Count);
        Assert.All(moviesWithPosters, m => Assert.NotNull(m.PreviewImageUrl));
    }

    [Fact]
    public async Task RouletteNeedsAtLeast7Items_ForVisualEffect()
    {
        // This test documents the requirement that we need at least 7 cards
        // visible in the roulette for the spinning effect to work well.
        // If list has fewer movies, we'll need to repeat them.

        // Arrange - Small list with only 3 movies
        var listId = Guid.NewGuid();
        var list = new MovieList
        {
            ListId = listId,
            Title = "Small List",
            OwnerId = "test-owner"
        };
        _context.MovieLists.Add(list);

        for (int i = 0; i < 3; i++)
        {
            var movie = new Movie
            {
                MovieId = Guid.NewGuid(),
                Title = $"Movie {i + 1}",
                ReleaseYear = 2000 + i,
                PreviewImageUrl = $"/posters/movie{i + 1}.jpg"
            };
            _context.Movies.Add(movie);
            _context.MovieListItems.Add(new MovieListItem
            {
                MovieListId = listId,
                MovieId = movie.MovieId
            });
        }

        await _context.SaveChangesAsync();

        // Act - Load and prepare for roulette
        var loadedList = await _context.MovieLists
            .Include(l => l.MovieListItems)
                .ThenInclude(item => item.Movie)
            .FirstOrDefaultAsync(l => l.ListId == listId);

        var movies = loadedList!.MovieListItems.Select(item => item.Movie).ToList();

        // Create repeating sequence for roulette (minimum 7 visible)
        var rouletteSequence = Enumerable.Range(0, 10)
            .Select(i => movies[i % movies.Count])
            .ToList();

        // Assert
        Assert.Equal(3, movies.Count); // Original list
        Assert.True(rouletteSequence.Count >= 7); // Roulette has at least 7
        
        // Verify sequence repeats movies
        Assert.Equal(movies[0].Title, rouletteSequence[0].Title);
        Assert.Equal(movies[1].Title, rouletteSequence[1].Title);
        Assert.Equal(movies[2].Title, rouletteSequence[2].Title);
        Assert.Equal(movies[0].Title, rouletteSequence[3].Title); // Wraps around
    }

    [Fact]
    public async Task EmptyList_ShouldBeHandledGracefully()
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

        // Act
        var loadedList = await _context.MovieLists
            .Include(l => l.MovieListItems)
                .ThenInclude(item => item.Movie)
            .FirstOrDefaultAsync(l => l.ListId == listId);

        // Assert
        Assert.NotNull(loadedList);
        Assert.Empty(loadedList.MovieListItems);
        
        // UI should show: "Add movies to this list first!"
        // Spin button should be disabled
    }
}
