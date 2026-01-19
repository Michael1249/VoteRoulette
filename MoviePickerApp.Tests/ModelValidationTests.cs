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
    public void VotingRoom_Should_Initialize_With_Correct_Defaults()
    {
        // Arrange & Act
        var room = new VotingRoom
        {
            RoomCode = "TEST123",
            ListId = Guid.NewGuid()
        };

        // Assert
        room.CountdownDurationSeconds.Should().Be(30);
        room.VetoPointsPerUser.Should().Be(3);
        room.IsActive.Should().BeTrue();
        room.RoomState.Should().Be("lobby");
    }

    [Fact]
    public void RoomParticipant_Should_Initialize_With_Correct_Defaults()
    {
        // Arrange & Act
        var participant = new RoomParticipant
        {
            RoomId = Guid.NewGuid(),
            DisplayName = "Guest User"
        };

        // Assert
        participant.VetoPointsRemaining.Should().Be(3);
        participant.IsMaster.Should().BeFalse();
        participant.IsConnected.Should().BeTrue();
    }

    [Fact]
    public void RoomParticipant_Guest_Should_Have_Null_UserId()
    {
        // Arrange & Act
        var guest = new RoomParticipant
        {
            RoomId = Guid.NewGuid(),
            DisplayName = "Guest",
            UserId = null
        };

        // Assert
        guest.UserId.Should().BeNull();
    }

    [Fact]
    public void Movie_Should_Initialize_With_Correct_Timestamp()
    {
        // Arrange & Act
        var movie = new Movie
        {
            ListId = Guid.NewGuid(),
            Title = "Inception"
        };

        // Assert
        movie.AddedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void VetoHistory_Should_Store_Veto_Details()
    {
        // Arrange & Act
        var vetoHistory = new VetoHistory
        {
            RoomId = Guid.NewGuid(),
            ParticipantId = Guid.NewGuid(),
            MovieId = Guid.NewGuid(),
            RoomStateAtVeto = "countdown"
        };

        // Assert
        vetoHistory.VetoedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        vetoHistory.RoomId.Should().NotBeEmpty();
        vetoHistory.ParticipantId.Should().NotBeEmpty();
        vetoHistory.MovieId.Should().NotBeEmpty();
        vetoHistory.RoomStateAtVeto.Should().Be("countdown");
    }

    [Fact]
    public void SessionHistory_Should_Initialize_With_Correct_Defaults()
    {
        // Arrange & Act
        var session = new SessionHistory
        {
            RoomId = Guid.NewGuid(),
            WinnerMovieId = Guid.NewGuid(),
            ParticipantCount = 5,
            VetosUsed = 3,
            SpinCount = 2
        };

        // Assert
        session.ConcludedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        session.RoomId.Should().NotBeEmpty();
        session.WinnerMovieId.Should().NotBeEmpty();
        session.ParticipantCount.Should().Be(5);
        session.VetosUsed.Should().Be(3);
        session.SpinCount.Should().Be(2);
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
