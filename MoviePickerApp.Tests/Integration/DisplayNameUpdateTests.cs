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

namespace MoviePickerApp.Tests.Integration;

/// <summary>
/// Tests for display name updates in voting rooms
/// </summary>
public class DisplayNameUpdateTests
{
    private (ApplicationDbContext, RoomService, RoomNotificationService) CreateService()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        var context = new ApplicationDbContext(options);
        var logger = new LoggerFactory().CreateLogger<RoomService>();
        var connectionService = new RoomConnectionService();
        var notificationService = new RoomNotificationService();
        var mockServiceProvider = new Mock<IServiceProvider>();
        var service = new RoomService(context, logger, mockServiceProvider.Object, connectionService, notificationService);

        return (context, service, notificationService);
    }

    [Fact]
    public async Task UpdateDisplayName_GuestChangesName_UpdatesInDatabase()
    {
        // Arrange
        var (context, roomService, notificationService) = CreateService();

        var listId = Guid.NewGuid();
        context.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = "Test List",
            OwnerId = "test-owner",
            IsPublic = false
        });
        await context.SaveChangesAsync();

        var guestId = $"guest_{Guid.NewGuid()}";
        var originalName = "Guest_abc123";
        
        // Guest joins room
        var state1 = await roomService.JoinRoomAsync(listId, originalName, guestId, "conn1");
        var participantId = state1.Participants.First().ParticipantId;
        
        Assert.Equal(originalName, state1.Participants.First().DisplayName);

        // Act: Guest changes name
        var newName = "CoolGuestName";
        var state2 = await roomService.UpdateDisplayNameAsync(listId, participantId, newName);

        // Assert: Name updated in returned state
        Assert.Single(state2.Participants);
        Assert.Equal(newName, state2.Participants.First().DisplayName);
        
        // Assert: Name updated in database
        var participantInDb = await context.RoomParticipants.FindAsync(participantId);
        Assert.NotNull(participantInDb);
        Assert.Equal(newName, participantInDb.DisplayName);
    }

    [Fact]
    public async Task UpdateDisplayName_NonexistentParticipant_ThrowsException()
    {
        // Arrange
        var (context, roomService, notificationService) = CreateService();

        var listId = Guid.NewGuid();
        context.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = "Test List",
            OwnerId = "test-owner",
            IsPublic = false
        });
        await context.SaveChangesAsync();

        var fakeParticipantId = Guid.NewGuid();

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await roomService.UpdateDisplayNameAsync(listId, fakeParticipantId, "NewName");
        });
    }

    [Fact]
    public async Task UpdateDisplayName_EmptyName_ThrowsException()
    {
        // Arrange
        var (context, roomService, notificationService) = CreateService();

        var listId = Guid.NewGuid();
        context.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = "Test List",
            OwnerId = "test-owner",
            IsPublic = false
        });
        await context.SaveChangesAsync();

        var guestId = $"guest_{Guid.NewGuid()}";
        var state = await roomService.JoinRoomAsync(listId, "Guest", guestId, "conn1");
        var participantId = state.Participants.First().ParticipantId;

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(async () =>
        {
            await roomService.UpdateDisplayNameAsync(listId, participantId, "");
        });

        await Assert.ThrowsAsync<ArgumentException>(async () =>
        {
            await roomService.UpdateDisplayNameAsync(listId, participantId, "   ");
        });
    }

    [Fact]
    public async Task UpdateDisplayName_NotifiesOtherParticipants()
    {
        // Arrange
        var (context, roomService, notificationService) = CreateService();

        var listId = Guid.NewGuid();
        context.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = "Test List",
            OwnerId = "test-owner",
            IsPublic = false
        });
        await context.SaveChangesAsync();

        // Two guests join
        var guest1Id = $"guest_{Guid.NewGuid()}";
        var guest2Id = $"guest_{Guid.NewGuid()}";
        
        var state1 = await roomService.JoinRoomAsync(listId, "Guest1", guest1Id, "conn1");
        var participant1Id = state1.Participants.First().ParticipantId;
        
        await roomService.JoinRoomAsync(listId, "Guest2", guest2Id, "conn2");

        // Guest2 subscribes to notifications
        RoomState? receivedState = null;
        notificationService.Subscribe(listId, state =>
        {
            receivedState = state;
            return Task.CompletedTask;
        });

        // Act: Guest1 changes name
        await roomService.UpdateDisplayNameAsync(listId, participant1Id, "NewGuest1");

        // Assert: Guest2 received notification with updated name
        Assert.NotNull(receivedState);
        Assert.Equal(2, receivedState.Participants.Count);
        var updatedParticipant = receivedState.Participants.First(p => p.ParticipantId == participant1Id);
        Assert.Equal("NewGuest1", updatedParticipant.DisplayName);
    }

    [Fact]
    public async Task UpdateDisplayName_MultipleUpdates_AllSucceed()
    {
        // Arrange
        var (context, roomService, notificationService) = CreateService();

        var listId = Guid.NewGuid();
        context.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = "Test List",
            OwnerId = "test-owner",
            IsPublic = false
        });
        await context.SaveChangesAsync();

        var guestId = $"guest_{Guid.NewGuid()}";
        var state = await roomService.JoinRoomAsync(listId, "Guest", guestId, "conn1");
        var participantId = state.Participants.First().ParticipantId;

        // Act: Change name multiple times
        await roomService.UpdateDisplayNameAsync(listId, participantId, "Name1");
        await roomService.UpdateDisplayNameAsync(listId, participantId, "Name2");
        var finalState = await roomService.UpdateDisplayNameAsync(listId, participantId, "FinalName");

        // Assert: Final name is correct
        Assert.Equal("FinalName", finalState.Participants.First().DisplayName);
        
        var participantInDb = await context.RoomParticipants.FindAsync(participantId);
        Assert.Equal("FinalName", participantInDb!.DisplayName);
    }

    [Fact]
    public async Task UpdateDisplayName_TrimsWhitespace()
    {
        // Arrange
        var (context, roomService, notificationService) = CreateService();

        var listId = Guid.NewGuid();
        context.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = "Test List",
            OwnerId = "test-owner",
            IsPublic = false
        });
        await context.SaveChangesAsync();

        var guestId = $"guest_{Guid.NewGuid()}";
        var state = await roomService.JoinRoomAsync(listId, "Guest", guestId, "conn1");
        var participantId = state.Participants.First().ParticipantId;

        // Act: Update with name that has whitespace
        var newState = await roomService.UpdateDisplayNameAsync(listId, participantId, "  SpacedName  ");

        // Assert: Whitespace is trimmed
        Assert.Equal("SpacedName", newState.Participants.First().DisplayName);
    }

    [Fact]
    public async Task UpdateDisplayName_PreservesOtherParticipantProperties()
    {
        // Arrange
        var (context, roomService, notificationService) = CreateService();

        var listId = Guid.NewGuid();
        context.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = "Test List",
            OwnerId = "test-owner",
            IsPublic = false
        });
        await context.SaveChangesAsync();

        var guestId = $"guest_{Guid.NewGuid()}";
        var state1 = await roomService.JoinRoomAsync(listId, "Guest", guestId, "conn1");
        var participantId = state1.Participants.First().ParticipantId;
        
        var originalVetoPoints = state1.Participants.First().VetoPointsRemaining;
        var originalIsMaster = state1.Participants.First().IsMaster;
        var originalJoinedAt = state1.Participants.First().JoinedAt;

        // Act: Update display name
        var state2 = await roomService.UpdateDisplayNameAsync(listId, participantId, "NewName");

        // Assert: Other properties unchanged
        var participant = state2.Participants.First();
        Assert.Equal(originalVetoPoints, participant.VetoPointsRemaining);
        Assert.Equal(originalIsMaster, participant.IsMaster);
        Assert.Equal(originalJoinedAt, participant.JoinedAt);
    }
}

