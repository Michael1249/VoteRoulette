using Microsoft.EntityFrameworkCore;
using MoviePickerApp.Data;
using MoviePickerApp.Models;
using MoviePickerApp.Services;
using Xunit;

namespace MoviePickerApp.Tests.Integration;

public class SaveMovieWithYearIntegrationTest
{
    [Fact]
    public async Task SaveMovie_ShouldStoreReleaseYear()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: "TestDb_" + Guid.NewGuid())
            .Options;

        using var context = new ApplicationDbContext(options);
        var service = new MovieListService(context);

        var userId = Guid.NewGuid().ToString();
        var list = new MovieList
        {
            ListId = Guid.NewGuid(),
            Title = "Test List",
            OwnerId = userId,
            IsPublic = false
        };
        context.MovieLists.Add(list);
        await context.SaveChangesAsync();

        // Act
        await service.AddMovieFromExternalAsync(
            list.ListId,
            "12345",
            "Test Movie",
            "Test Description",
            "https://example.com/poster.jpg",
            2024
        );

        // Assert
        var movie = await context.Movies.FirstOrDefaultAsync(m => m.ExternalMovieId == "12345");
        Assert.NotNull(movie);
        Assert.Equal("Test Movie", movie.Title);
        Assert.Equal(2024, movie.ReleaseYear);
        
        // Verify it's in the list
        var moviesInList = await service.GetMoviesInListAsync(list.ListId);
        Assert.Single(moviesInList);
        Assert.Equal(2024, moviesInList[0].ReleaseYear);
    }

    [Fact]
    public async Task SaveExistingMovie_WithoutYear_ShouldUpdateYear()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: "TestDb_" + Guid.NewGuid())
            .Options;

        using var context = new ApplicationDbContext(options);
        var service = new MovieListService(context);

        var userId = Guid.NewGuid().ToString();
        
        // Create list
        var list = new MovieList
        {
            ListId = Guid.NewGuid(),
            Title = "Test List",
            OwnerId = userId,
            IsPublic = false
        };
        context.MovieLists.Add(list);

        // Create existing movie WITHOUT year (simulating old data)
        var oldMovie = new Movie
        {
            MovieId = Guid.NewGuid(),
            ExternalMovieId = "12345",
            Title = "Old Movie",
            Description = "Old Description",
            PreviewImageUrl = "https://example.com/old.jpg",
            ReleaseYear = null, // No year!
            AddedAt = DateTime.UtcNow
        };
        context.Movies.Add(oldMovie);
        await context.SaveChangesAsync();

        // Act - Add the same movie to a list with year info
        await service.AddMovieFromExternalAsync(
            list.ListId,
            "12345", // Same external ID
            "Old Movie",
            "Old Description",
            "https://example.com/old.jpg",
            1999 // Now we have the year!
        );

        // Assert
        var movie = await context.Movies.FirstOrDefaultAsync(m => m.ExternalMovieId == "12345");
        Assert.NotNull(movie);
        Assert.Equal(1999, movie.ReleaseYear); // Should be updated!
        
        // Verify it shows in list with year
        var moviesInList = await service.GetMoviesInListAsync(list.ListId);
        Assert.Single(moviesInList);
        Assert.Equal(1999, moviesInList[0].ReleaseYear);
    }

    [Fact]
    public async Task GetMoviesInList_ShouldReturnReleaseYear()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: "TestDb_" + Guid.NewGuid())
            .Options;

        using var context = new ApplicationDbContext(options);
        var service = new MovieListService(context);

        var userId = Guid.NewGuid().ToString();
        
        var list = new MovieList
        {
            ListId = Guid.NewGuid(),
            Title = "Test List",
            OwnerId = userId,
            IsPublic = false
        };
        context.MovieLists.Add(list);

        var movie = new Movie
        {
            MovieId = Guid.NewGuid(),
            ExternalMovieId = "99999",
            Title = "Movie With Year",
            Description = "Description",
            PreviewImageUrl = "https://example.com/poster.jpg",
            ReleaseYear = 2020,
            AddedAt = DateTime.UtcNow
        };
        context.Movies.Add(movie);

        var listItem = new MovieListItem
        {
            MovieListItemId = Guid.NewGuid(),
            MovieListId = list.ListId,
            MovieId = movie.MovieId,
            DisplayOrder = 0,
            AddedAt = DateTime.UtcNow
        };
        context.MovieListItems.Add(listItem);
        await context.SaveChangesAsync();

        // Act
        var movies = await service.GetMoviesInListAsync(list.ListId);

        // Assert
        Assert.Single(movies);
        Assert.Equal("Movie With Year", movies[0].Title);
        Assert.Equal(2020, movies[0].ReleaseYear);
    }
}
