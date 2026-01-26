using Microsoft.EntityFrameworkCore;
using MoviePickerApp.Data;
using MoviePickerApp.Models;
using MoviePickerApp.Services;
using Xunit;

namespace MoviePickerApp.Tests.Services;

public class MovieListServiceTests
{
    private ApplicationDbContext GetInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new ApplicationDbContext(options);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsMovieList_WhenExists()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);
        var user = new ApplicationUser { UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test" };
        var list = new MovieList { OwnerId = user.Id, Title = "Test List" };
        context.Users.Add(user);
        context.MovieLists.Add(list);
        await context.SaveChangesAsync();

        // Act
        var result = await service.GetByIdAsync(list.ListId);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(list.ListId, result.ListId);
        Assert.Equal("Test List", result.Title);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsNull_WhenNotExists()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);

        // Act
        var result = await service.GetByIdAsync(Guid.NewGuid());

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task GetAllForUserAsync_ReturnsEmptyList_WhenNoLists()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);

        // Act
        var result = await service.GetAllForUserAsync("user123");

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task GetAllForUserAsync_ReturnsUserLists_WhenListsExist()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);
        var user = new ApplicationUser { Id = "user123", UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test" };
        var list1 = new MovieList { OwnerId = user.Id, Title = "List 1" };
        var list2 = new MovieList { OwnerId = user.Id, Title = "List 2" };
        var otherUserList = new MovieList { OwnerId = "other", Title = "Other List" };
        
        context.Users.Add(user);
        context.MovieLists.AddRange(list1, list2, otherUserList);
        await context.SaveChangesAsync();

        // Act
        var result = await service.GetAllForUserAsync(user.Id);

        // Assert
        Assert.Equal(2, result.Count);
        Assert.All(result, l => Assert.Equal(user.Id, l.OwnerId));
    }

    [Fact]
    public async Task CreateAsync_CreatesMovieList_WithValidTitle()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);
        var user = new ApplicationUser { Id = "user123", UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test" };
        context.Users.Add(user);
        await context.SaveChangesAsync();

        // Act
        var result = await service.CreateAsync(user.Id, "New List", "Description");

        // Assert
        Assert.NotNull(result);
        Assert.Equal("New List", result.Title);
        Assert.Equal("Description", result.Description);
        Assert.Equal(user.Id, result.OwnerId);
        
        var saved = await context.MovieLists.FindAsync(result.ListId);
        Assert.NotNull(saved);
    }

    [Fact]
    public async Task CreateAsync_ThrowsException_WhenTitleIsEmpty()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => 
            service.CreateAsync("user123", "", null));
    }

    [Fact]
    public async Task AddMovieAsync_AddsMovie_WhenNotInList()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);
        var user = new ApplicationUser { UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test" };
        var list = new MovieList { OwnerId = user.Id, Title = "Test List" };
        var movie = new Movie { Title = "Test Movie" };
        
        context.Users.Add(user);
        context.MovieLists.Add(list);
        context.Movies.Add(movie);
        await context.SaveChangesAsync();

        // Act
        var result = await service.AddMovieAsync(list.ListId, movie.MovieId);

        // Assert
        Assert.True(result);
        var junction = await context.MovieListItems
            .FirstOrDefaultAsync(mli => mli.MovieListId == list.ListId && mli.MovieId == movie.MovieId);
        Assert.NotNull(junction);
    }

    [Fact]
    public async Task AddMovieAsync_ReturnsFalse_WhenMovieAlreadyInList()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);
        var user = new ApplicationUser { UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test" };
        var list = new MovieList { OwnerId = user.Id, Title = "Test List" };
        var movie = new Movie { Title = "Test Movie" };
        var junction = new MovieListItem { MovieListId = list.ListId, MovieId = movie.MovieId };
        
        context.Users.Add(user);
        context.MovieLists.Add(list);
        context.Movies.Add(movie);
        context.MovieListItems.Add(junction);
        await context.SaveChangesAsync();

        // Act
        var result = await service.AddMovieAsync(list.ListId, movie.MovieId);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task RemoveMovieAsync_RemovesMovie_WhenInList()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);
        var user = new ApplicationUser { UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test" };
        var list = new MovieList { OwnerId = user.Id, Title = "Test List" };
        var movie = new Movie { Title = "Test Movie" };
        var junction = new MovieListItem { MovieListId = list.ListId, MovieId = movie.MovieId };
        
        context.Users.Add(user);
        context.MovieLists.Add(list);
        context.Movies.Add(movie);
        context.MovieListItems.Add(junction);
        await context.SaveChangesAsync();

        // Act
        var result = await service.RemoveMovieAsync(list.ListId, movie.MovieId);

        // Assert
        Assert.True(result);
        var removed = await context.MovieListItems
            .FirstOrDefaultAsync(mli => mli.MovieListId == list.ListId && mli.MovieId == movie.MovieId);
        Assert.Null(removed);
    }

    [Fact]
    public async Task RemoveMovieAsync_ReturnsFalse_WhenNotInList()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);

        // Act
        var result = await service.RemoveMovieAsync(Guid.NewGuid(), Guid.NewGuid());

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task GetMoviesInListAsync_ReturnsMovies_InCorrectOrder()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);
        var user = new ApplicationUser { UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test" };
        var list = new MovieList { OwnerId = user.Id, Title = "Test List" };
        var movie1 = new Movie { Title = "Movie 1" };
        var movie2 = new Movie { Title = "Movie 2" };
        var movie3 = new Movie { Title = "Movie 3" };
        
        context.Users.Add(user);
        context.MovieLists.Add(list);
        context.Movies.AddRange(movie1, movie2, movie3);
        await context.SaveChangesAsync();

        // Add in specific order
        await service.AddMovieAsync(list.ListId, movie1.MovieId);
        await Task.Delay(10); // Ensure different timestamps
        await service.AddMovieAsync(list.ListId, movie3.MovieId);
        await Task.Delay(10);
        await service.AddMovieAsync(list.ListId, movie2.MovieId);

        // Act
        var result = await service.GetMoviesInListAsync(list.ListId);

        // Assert
        Assert.Equal(3, result.Count);
        Assert.Equal("Movie 1", result[0].Title);
        Assert.Equal("Movie 3", result[1].Title);
        Assert.Equal("Movie 2", result[2].Title);
    }

    [Fact]
    public async Task GetMoviesInListAsync_ReturnsEmpty_WhenListHasNoMovies()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);
        var user = new ApplicationUser { UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test" };
        var list = new MovieList { OwnerId = user.Id, Title = "Test List" };
        
        context.Users.Add(user);
        context.MovieLists.Add(list);
        await context.SaveChangesAsync();

        // Act
        var result = await service.GetMoviesInListAsync(list.ListId);

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task UpdateAsync_UpdatesList_WhenExists()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);
        var user = new ApplicationUser { UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test" };
        var list = new MovieList { OwnerId = user.Id, Title = "Original Title", Description = "Original Description" };
        
        context.Users.Add(user);
        context.MovieLists.Add(list);
        await context.SaveChangesAsync();

        // Act
        var result = await service.UpdateAsync(list.ListId, "Updated Title", "Updated Description");

        // Assert
        Assert.True(result);
        var updated = await context.MovieLists.FindAsync(list.ListId);
        Assert.NotNull(updated);
        Assert.Equal("Updated Title", updated.Title);
        Assert.Equal("Updated Description", updated.Description);
    }

    [Fact]
    public async Task UpdateAsync_ReturnsFalse_WhenListNotExists()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);

        // Act
        var result = await service.UpdateAsync(Guid.NewGuid(), "New Title", "New Description");

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task UpdateAsync_ThrowsException_WhenTitleIsEmpty()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);
        var user = new ApplicationUser { UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test" };
        var list = new MovieList { OwnerId = user.Id, Title = "Original Title" };
        
        context.Users.Add(user);
        context.MovieLists.Add(list);
        await context.SaveChangesAsync();

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => 
            service.UpdateAsync(list.ListId, "", "Description"));
    }

    [Fact]
    public async Task DeleteAsync_DeletesList_WhenExists()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);
        var user = new ApplicationUser { UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test" };
        var list = new MovieList { OwnerId = user.Id, Title = "Test List" };
        
        context.Users.Add(user);
        context.MovieLists.Add(list);
        await context.SaveChangesAsync();

        // Act
        var result = await service.DeleteAsync(list.ListId);

        // Assert
        Assert.True(result);
        var deleted = await context.MovieLists.FindAsync(list.ListId);
        Assert.Null(deleted);
    }

    [Fact]
    public async Task DeleteAsync_ReturnsFalse_WhenListNotExists()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);

        // Act
        var result = await service.DeleteAsync(Guid.NewGuid());

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task AddMovieAsync_ReturnsFalse_WhenListNotExists()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);
        var movie = new Movie { Title = "Test Movie" };
        
        context.Movies.Add(movie);
        await context.SaveChangesAsync();

        // Act
        var result = await service.AddMovieAsync(Guid.NewGuid(), movie.MovieId);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task AddMovieAsync_ReturnsFalse_WhenMovieNotExists()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);
        var user = new ApplicationUser { UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test" };
        var list = new MovieList { OwnerId = user.Id, Title = "Test List" };
        
        context.Users.Add(user);
        context.MovieLists.Add(list);
        await context.SaveChangesAsync();

        // Act
        var result = await service.AddMovieAsync(list.ListId, Guid.NewGuid());

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task AddMovieFromExternalAsync_CreatesNewMovie_WhenMovieDoesNotExist()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);
        var user = new ApplicationUser { UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test" };
        var list = new MovieList { OwnerId = user.Id, Title = "Test List" };
        
        context.Users.Add(user);
        context.MovieLists.Add(list);
        await context.SaveChangesAsync();

        // Act
        var result = await service.AddMovieFromExternalAsync(
            list.ListId,
            "tmdb_12345",
            "The Matrix",
            "A computer hacker learns the truth",
            "https://image.tmdb.org/poster.jpg",
            1999
        );

        // Assert
        Assert.NotNull(result);
        Assert.Equal("The Matrix", result.Title);
        Assert.Equal("tmdb_12345", result.ExternalMovieId);
        Assert.Equal("A computer hacker learns the truth", result.Description);
        Assert.Equal("https://image.tmdb.org/poster.jpg", result.PreviewImageUrl);

        // Verify movie was created in database
        var movie = await context.Movies.FirstOrDefaultAsync(m => m.ExternalMovieId == "tmdb_12345");
        Assert.NotNull(movie);

        // Verify movie was added to list
        var listItem = await context.MovieListItems
            .FirstOrDefaultAsync(mli => mli.MovieListId == list.ListId && mli.MovieId == result.MovieId);
        Assert.NotNull(listItem);
    }

    [Fact]
    public async Task AddMovieFromExternalAsync_ReusesExistingMovie_WhenMovieExists()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);
        var user = new ApplicationUser { UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test" };
        var list = new MovieList { OwnerId = user.Id, Title = "Test List" };
        var existingMovie = new Movie
        {
            Title = "The Matrix",
            ExternalMovieId = "tmdb_12345",
            Description = "Original description"
        };
        
        context.Users.Add(user);
        context.MovieLists.Add(list);
        context.Movies.Add(existingMovie);
        await context.SaveChangesAsync();

        var originalMovieCount = await context.Movies.CountAsync();

        // Act
        var result = await service.AddMovieFromExternalAsync(
            list.ListId,
            "tmdb_12345",  // Same external ID
            "The Matrix (new title)",  // Different title
            "New description",
            "https://new.url/poster.jpg"
        );

        // Assert
        Assert.NotNull(result);
        Assert.Equal(existingMovie.MovieId, result.MovieId); // Same movie ID
        Assert.Equal("The Matrix", result.Title); // Original title preserved
        
        // Verify no new movie was created
        var newMovieCount = await context.Movies.CountAsync();
        Assert.Equal(originalMovieCount, newMovieCount);

        // Verify movie was added to list
        var listItem = await context.MovieListItems
            .FirstOrDefaultAsync(mli => mli.MovieListId == list.ListId && mli.MovieId == result.MovieId);
        Assert.NotNull(listItem);
    }

    [Fact]
    public async Task AddMovieFromExternalAsync_DoesNotDuplicate_WhenMovieAlreadyInList()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);
        var user = new ApplicationUser { UserName = "test@example.com", Email = "test@example.com", DisplayName = "Test" };
        var list = new MovieList { OwnerId = user.Id, Title = "Test List" };
        var movie = new Movie
        {
            Title = "The Matrix",
            ExternalMovieId = "tmdb_12345"
        };
        var existingListItem = new MovieListItem
        {
            MovieListId = list.ListId,
            MovieId = movie.MovieId
        };
        
        context.Users.Add(user);
        context.MovieLists.Add(list);
        context.Movies.Add(movie);
        context.MovieListItems.Add(existingListItem);
        await context.SaveChangesAsync();

        var originalListItemCount = await context.MovieListItems
            .Where(mli => mli.MovieListId == list.ListId)
            .CountAsync();

        // Act
        var result = await service.AddMovieFromExternalAsync(
            list.ListId,
            "tmdb_12345",
            "The Matrix"
        );

        // Assert
        Assert.NotNull(result);
        
        // Verify no duplicate list item was created
        var newListItemCount = await context.MovieListItems
            .Where(mli => mli.MovieListId == list.ListId)
            .CountAsync();
        Assert.Equal(originalListItemCount, newListItemCount);
    }

    [Fact]
    public async Task AddMovieFromExternalAsync_ThrowsException_WhenListNotExists()
    {
        // Arrange
        using var context = GetInMemoryContext();
        var service = new MovieListService(context);

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.AddMovieFromExternalAsync(
                Guid.NewGuid(),
                "tmdb_12345",
                "The Matrix"
            )
        );
    }
}
