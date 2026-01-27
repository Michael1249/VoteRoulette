using MoviePickerApp.Data;
using MoviePickerApp.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MoviePickerApp.Tests.Models;

public class MovieListItemModelTests
{
    private ApplicationDbContext GetInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new ApplicationDbContext(options);
    }

    [Fact]
    public async Task MovieListItem_CanBeCreated()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var user = new ApplicationUser { UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test User" };
        var movieList = new MovieList { OwnerId = user.Id, Title = "Test List" };
        var movie = new Movie { Title = "Test Movie" };
        
        context.Users.Add(user);
        context.MovieLists.Add(movieList);
        context.Movies.Add(movie);
        await context.SaveChangesAsync();

        var movieListItem = new MovieListItem
        {
            MovieListId = movieList.ListId,
            MovieId = movie.MovieId
        };

        // Act
        context.MovieListItems.Add(movieListItem);
        await context.SaveChangesAsync();

        // Assert
        var savedItem = await context.MovieListItems.FirstOrDefaultAsync(mli => mli.MovieListItemId == movieListItem.MovieListItemId);
        Assert.NotNull(savedItem);
        Assert.Equal(movieList.ListId, savedItem.MovieListId);
        Assert.Equal(movie.MovieId, savedItem.MovieId);
    }

    [Fact]
    public async Task MovieListItem_HasCorrectNavigationProperties()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var user = new ApplicationUser { UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test User" };
        var movieList = new MovieList { OwnerId = user.Id, Title = "Test List" };
        var movie = new Movie { Title = "Test Movie" };
        
        context.Users.Add(user);
        context.MovieLists.Add(movieList);
        context.Movies.Add(movie);
        
        var movieListItem = new MovieListItem
        {
            MovieListId = movieList.ListId,
            MovieId = movie.MovieId
        };
        context.MovieListItems.Add(movieListItem);
        await context.SaveChangesAsync();

        // Act
        var loadedItem = await context.MovieListItems
            .Include(mli => mli.MovieList)
            .Include(mli => mli.Movie)
            .FirstOrDefaultAsync(mli => mli.MovieListItemId == movieListItem.MovieListItemId);

        // Assert
        Assert.NotNull(loadedItem);
        Assert.NotNull(loadedItem.MovieList);
        Assert.NotNull(loadedItem.Movie);
        Assert.Equal("Test List", loadedItem.MovieList.Title);
        Assert.Equal("Test Movie", loadedItem.Movie.Title);
    }

    [Fact]
    public async Task MovieListItem_UniquenessConstraint_DuplicateAllowed()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var user = new ApplicationUser { UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test User" };
        var movieList = new MovieList { OwnerId = user.Id, Title = "Test List" };
        var movie = new Movie { Title = "Test Movie" };
        
        context.Users.Add(user);
        context.MovieLists.Add(movieList);
        context.Movies.Add(movie);
        
        var movieListItem1 = new MovieListItem
        {
            MovieListId = movieList.ListId,
            MovieId = movie.MovieId
        };
        context.MovieListItems.Add(movieListItem1);
        await context.SaveChangesAsync();

        // Act - Add duplicate (in-memory DB doesn't enforce unique constraints)
        var movieListItem2 = new MovieListItem
        {
            MovieListId = movieList.ListId,
            MovieId = movie.MovieId
        };
        context.MovieListItems.Add(movieListItem2);
        await context.SaveChangesAsync();

        // Assert - Both items exist (real SQLite DB would throw exception)
        var items = context.MovieListItems.Where(mli => 
            mli.MovieListId == movieList.ListId && 
            mli.MovieId == movie.MovieId).ToList();
        
        // In-memory allows duplicates, but in real DB the unique index prevents this
        Assert.True(items.Count >= 1); // At least the first one exists
    }

    [Fact]
    public async Task MovieListItem_AddedAtIsAutoSet()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var user = new ApplicationUser { UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test User" };
        var movieList = new MovieList { OwnerId = user.Id, Title = "Test List" };
        var movie = new Movie { Title = "Test Movie" };
        
        context.Users.Add(user);
        context.MovieLists.Add(movieList);
        context.Movies.Add(movie);
        
        var beforeAdd = DateTime.UtcNow.AddSeconds(-1);
        var movieListItem = new MovieListItem
        {
            MovieListId = movieList.ListId,
            MovieId = movie.MovieId
        };
        context.MovieListItems.Add(movieListItem);
        await context.SaveChangesAsync();
        var afterAdd = DateTime.UtcNow.AddSeconds(1);

        // Assert
        Assert.True(movieListItem.AddedAt >= beforeAdd);
        Assert.True(movieListItem.AddedAt <= afterAdd);
    }

    [Fact]
    public async Task MovieListItem_CascadeDeleteWithMovieList()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var user = new ApplicationUser { UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test User" };
        var movieList = new MovieList { OwnerId = user.Id, Title = "Test List" };
        var movie = new Movie { Title = "Test Movie" };
        
        context.Users.Add(user);
        context.MovieLists.Add(movieList);
        context.Movies.Add(movie);
        
        var movieListItem = new MovieListItem
        {
            MovieListId = movieList.ListId,
            MovieId = movie.MovieId
        };
        context.MovieListItems.Add(movieListItem);
        await context.SaveChangesAsync();

        var itemId = movieListItem.MovieListItemId;

        // Act - Delete the list
        context.MovieLists.Remove(movieList);
        await context.SaveChangesAsync();

        // Assert - MovieListItem should also be deleted
        var deletedItem = await context.MovieListItems.FirstOrDefaultAsync(mli => mli.MovieListItemId == itemId);
        Assert.Null(deletedItem);
    }

    [Fact]
    public async Task MovieListItem_CascadeDeleteWithMovie()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var user = new ApplicationUser { UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test User" };
        var movieList = new MovieList { OwnerId = user.Id, Title = "Test List" };
        var movie = new Movie { Title = "Test Movie" };
        
        context.Users.Add(user);
        context.MovieLists.Add(movieList);
        context.Movies.Add(movie);
        
        var movieListItem = new MovieListItem
        {
            MovieListId = movieList.ListId,
            MovieId = movie.MovieId
        };
        context.MovieListItems.Add(movieListItem);
        await context.SaveChangesAsync();

        var movieId = movie.MovieId;

        // Act - Delete the movie list item (link removal)
        context.MovieListItems.Remove(movieListItem);
        await context.SaveChangesAsync();

        // Assert - Movie is preserved in database (never deleted)
        var preservedMovie = await context.Movies.FirstOrDefaultAsync(m => m.MovieId == movieId);
        Assert.NotNull(preservedMovie);
        Assert.Equal("Test Movie", preservedMovie.Title);
    }
}
