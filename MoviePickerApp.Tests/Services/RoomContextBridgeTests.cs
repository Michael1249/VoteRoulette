using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;
using MoviePickerApp.Data;
using MoviePickerApp.Models;
using MoviePickerApp.Services;

namespace MoviePickerApp.Tests.Services;

/// <summary>
/// Tests for RoomContextBridge service that bridges render mode boundaries
/// </summary>
public class RoomContextBridgeTests
{
    private (ApplicationDbContext, RoomService, RoomContextBridge) CreateServices()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        var context = new ApplicationDbContext(options);
        var logger = new LoggerFactory().CreateLogger<RoomService>();
        var connectionService = new RoomConnectionService();
        var notificationService = new RoomNotificationService();
        var mockServiceProvider = new Mock<IServiceProvider>();
        var roomService = new RoomService(context, logger, mockServiceProvider.Object, connectionService, notificationService);
        
        // Create a service provider that can resolve IRoomService
        var services = new ServiceCollection();
        services.AddScoped<IRoomService>(_ => roomService);
        services.AddScoped(_ => context);
        var serviceProvider = services.BuildServiceProvider();
        
        var bridge = new RoomContextBridge(serviceProvider);

        return (context, roomService, bridge);
    }

    [Fact]
    public void GetRoomContext_NoContext_ReturnsNull()
    {
        // Arrange
        var (context, roomService, bridge) = CreateServices();

        // Act
        var result = bridge.GetRoomContext();

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public void SetRoomContext_StoresContext()
    {
        // Arrange
        var (context, roomService, bridge) = CreateServices();
        var roomId = Guid.NewGuid();
        var participantId = Guid.NewGuid();

        // Act
        bridge.SetRoomContext(roomId, participantId);
        var result = bridge.GetRoomContext();

        // Assert
        Assert.NotNull(result);
        Assert.Equal(roomId, result.Value.roomId);
        Assert.Equal(participantId, result.Value.participantId);
    }

    [Fact]
    public void ClearRoomContext_RemovesContext()
    {
        // Arrange
        var (context, roomService, bridge) = CreateServices();
        var roomId = Guid.NewGuid();
        var participantId = Guid.NewGuid();
        bridge.SetRoomContext(roomId, participantId);

        // Act
        bridge.ClearRoomContext();
        var result = bridge.GetRoomContext();

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task UpdateDisplayNameAsync_NoContext_ReturnsFalse()
    {
        // Arrange
        var (context, roomService, bridge) = CreateServices();

        // Act
        var result = await bridge.UpdateDisplayNameAsync("NewName");

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task UpdateDisplayNameAsync_WithContext_UpdatesAndReturnsTrue()
    {
        // Arrange
        var (dbContext, roomService, bridge) = CreateServices();

        var listId = Guid.NewGuid();
        dbContext.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = "Test List",
            OwnerId = "test-owner",
            IsPublic = false
        });
        await dbContext.SaveChangesAsync();

        var guestId = $"guest_{Guid.NewGuid()}";
        var state = await roomService.JoinRoomAsync(listId, "OriginalName", guestId, "conn1");
        var participantId = state.Participants[0].ParticipantId;

        bridge.SetRoomContext(listId, participantId);

        // Act
        var result = await bridge.UpdateDisplayNameAsync("UpdatedName");

        // Assert
        Assert.True(result);

        // Verify in database
        var updatedState = await roomService.GetRoomStateAsync(listId);
        Assert.Equal("UpdatedName", updatedState.Participants[0].DisplayName);
    }

    [Fact]
    public async Task UpdateDisplayNameAsync_InvalidParticipant_ReturnsFalse()
    {
        // Arrange
        var (dbContext, roomService, bridge) = CreateServices();

        var listId = Guid.NewGuid();
        dbContext.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = "Test List",
            OwnerId = "test-owner",
            IsPublic = false
        });
        await dbContext.SaveChangesAsync();

        // Set context with fake participant ID
        bridge.SetRoomContext(listId, Guid.NewGuid());

        // Act
        var result = await bridge.UpdateDisplayNameAsync("UpdatedName");

        // Assert
        Assert.False(result); // Should fail gracefully
    }

    [Fact]
    public async Task SetRoomContext_MultipleUpdates_WorksCorrectly()
    {
        // Arrange
        var (dbContext, roomService, bridge) = CreateServices();

        var listId = Guid.NewGuid();
        dbContext.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = "Test List",
            OwnerId = "test-owner",
            IsPublic = false
        });
        await dbContext.SaveChangesAsync();

        var guestId = $"guest_{Guid.NewGuid()}";
        var state = await roomService.JoinRoomAsync(listId, "Guest", guestId, "conn1");
        var participantId = state.Participants[0].ParticipantId;

        bridge.SetRoomContext(listId, participantId);

        // Act: Multiple name changes
        await bridge.UpdateDisplayNameAsync("Name1");
        await bridge.UpdateDisplayNameAsync("Name2");
        await bridge.UpdateDisplayNameAsync("FinalName");

        // Assert
        var finalState = await roomService.GetRoomStateAsync(listId);
        Assert.Equal("FinalName", finalState.Participants[0].DisplayName);
    }
}

