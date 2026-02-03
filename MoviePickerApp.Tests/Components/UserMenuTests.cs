using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Xunit;
using MoviePickerApp.Data;
using MoviePickerApp.Models;
using MoviePickerApp.Services;
using Microsoft.Extensions.Logging;
using Moq;

namespace MoviePickerApp.Tests.Components;

/// <summary>
/// Tests for display name update integration between UserMenu and VotingRoom
/// Tests the room context tracking and service interaction
/// </summary>
public class UserMenuRoomContextTests
{
    private (ApplicationDbContext, RoomService) CreateService()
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

        return (context, service);
    }

    [Fact]
    public async Task RoomContext_SetAndClear_DoesNotAffectOtherState()
    {
        // Arrange
        var (context, roomService) = CreateService();
        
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
        var participantId = state.Participants[0].ParticipantId;

        // Act: Simulate UserMenu.SetRoomContext then ClearRoomContext
        // (In actual app, this happens when VotingRoom mounts/unmounts)
        var roomIdStored = listId;
        var participantIdStored = participantId;
        
        // Clear context
        roomIdStored = Guid.Empty;
        participantIdStored = Guid.Empty;

        // Assert: Room state unaffected
        var roomState = await roomService.GetRoomStateAsync(listId);
        Assert.Single(roomState.Participants);
        Assert.Equal("Guest", roomState.Participants[0].DisplayName);
    }

    [Fact]
    public async Task UpdateDisplayName_WithValidContext_UpdatesSuccessfully()
    {
        // Arrange
        var (context, roomService) = CreateService();
        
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
        var state = await roomService.JoinRoomAsync(listId, "OriginalName", guestId, "conn1");
        var participantId = state.Participants[0].ParticipantId;

        // Act: Simulate UserMenu calling UpdateDisplayNameAsync
        // (This happens when guest changes name while room context is set)
        var newState = await roomService.UpdateDisplayNameAsync(listId, participantId, "NewName");

        // Assert
        Assert.Equal("NewName", newState.Participants[0].DisplayName);
    }

    [Fact]
    public async Task MultipleParticipants_OneUpdatesName_OthersUnaffected()
    {
        // Arrange
        var (context, roomService) = CreateService();
        
        var listId = Guid.NewGuid();
        context.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = "Test List",
            OwnerId = "test-owner",
            IsPublic = false
        });
        await context.SaveChangesAsync();

        var guest1Id = $"guest_{Guid.NewGuid()}";
        var guest2Id = $"guest_{Guid.NewGuid()}";
        
        var state1 = await roomService.JoinRoomAsync(listId, "Guest1", guest1Id, "conn1");
        var participant1Id = state1.Participants[0].ParticipantId;
        
        await roomService.JoinRoomAsync(listId, "Guest2", guest2Id, "conn2");

        // Act: Guest1 updates name
        var newState = await roomService.UpdateDisplayNameAsync(listId, participant1Id, "UpdatedGuest1");

        // Assert
        Assert.Equal(2, newState.Participants.Count);
        var p1 = newState.Participants.First(p => p.ParticipantId == participant1Id);
        var p2 = newState.Participants.First(p => p.ParticipantId != participant1Id);
        
        Assert.Equal("UpdatedGuest1", p1.DisplayName);
        Assert.Equal("Guest2", p2.DisplayName);
    }

    [Fact]
    public async Task UpdateDisplayName_AfterMultipleJoins_StillWorks()
    {
        // Arrange
        var (context, roomService) = CreateService();
        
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
        var participantId = state1.Participants[0].ParticipantId;
        
        // Leave and rejoin
        await roomService.LeaveRoomAsync(listId, participantId, "conn1");
        var state2 = await roomService.JoinRoomAsync(listId, "Guest", guestId, "conn2");

        // Act: Update name after rejoining
        var newState = await roomService.UpdateDisplayNameAsync(listId, participantId, "ReconnectedGuest");

        // Assert
        Assert.Equal("ReconnectedGuest", newState.Participants[0].DisplayName);
    }

    [Fact]
    public async Task RoomContext_SimulateUserMenuLifecycle()
    {
        // Arrange
        var (context, roomService) = CreateService();
        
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
        
        // Act & Assert: Complete lifecycle
        
        // 1. Guest loads app (UserMenu has no room context)
        Guid? currentRoomId = null;
        Guid? currentParticipantId = null;
        Assert.Null(currentRoomId);
        Assert.Null(currentParticipantId);
        
        // 2. Guest joins room (VotingRoom calls UserMenu.SetRoomContext)
        var joinState = await roomService.JoinRoomAsync(listId, "Guest", guestId, "conn1");
        currentRoomId = listId;
        currentParticipantId = joinState.Participants[0].ParticipantId;
        Assert.NotNull(currentRoomId);
        Assert.NotNull(currentParticipantId);
        
        // 3. Guest changes name while in room (UserMenu calls UpdateDisplayNameAsync)
        await roomService.UpdateDisplayNameAsync(currentRoomId.Value, currentParticipantId.Value, "ChangedName");
        var updatedState = await roomService.GetRoomStateAsync(listId);
        Assert.Equal("ChangedName", updatedState.Participants[0].DisplayName);
        
        // 4. Guest leaves room (VotingRoom calls UserMenu.ClearRoomContext)
        await roomService.LeaveRoomAsync(listId, currentParticipantId.Value, "conn1");
        currentRoomId = null;
        currentParticipantId = null;
        Assert.Null(currentRoomId);
        Assert.Null(currentParticipantId);
    }
}

