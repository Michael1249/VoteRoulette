using FluentAssertions;
using MoviePickerApp.Models;
using Xunit;

namespace MoviePickerApp.Tests;

public class ModelValidationTests
{
    [Fact]
    public void ApplicationUser_Should_Set_CreatedAt_To_UtcNow()
    {
        // Arrange & Act
        var user = new ApplicationUser
        {
            DisplayName = "Test User",
            Email = "test@example.com"
        };

        // Assert
        user.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void MovieList_Should_Initialize_With_Correct_Defaults()
    {
        // Arrange & Act
        var list = new MovieList
        {
            OwnerId = "user123",
            Title = "My Movies"
        };

        // Assert
        list.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        list.UpdatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        list.IsPublic.Should().BeTrue();
    }

    [Fact]
    public void Movie_Should_Initialize_With_Correct_Timestamp()
    {
        // Arrange & Act
        var movie = new Movie
        {
            Title = "Inception"
        };

        // Assert
        movie.AddedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void ListAdmin_Should_Link_User_And_List()
    {
        // Arrange & Act
        var admin = new ListAdmin
        {
            UserId = "user123",
            ListId = Guid.NewGuid(),
            GrantedBy = "owner456"
        };

        // Assert
        admin.GrantedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        admin.UserId.Should().Be("user123");
        admin.GrantedBy.Should().Be("owner456");
        admin.ListId.Should().NotBeEmpty();
    }
}
