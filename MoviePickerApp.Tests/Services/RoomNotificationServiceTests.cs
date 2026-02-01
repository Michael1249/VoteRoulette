using MoviePickerApp.Services;
using Xunit;

namespace MoviePickerApp.Tests.Services;

public class RoomNotificationServiceTests
{
    [Fact]
    public async Task Subscribe_NotifiesCallbackWhenRoomStateChanges()
    {
        // Arrange
        var service = new RoomNotificationService();
        var roomId = Guid.NewGuid();
        RoomState? receivedState = null;
        
        var callback = new Func<RoomState, Task>(state =>
        {
            receivedState = state;
            return Task.CompletedTask;
        });
        
        service.Subscribe(roomId, callback);
        
        var newState = new RoomState
        {
            RoomId = roomId,
            ListName = "Test Room",
            Participants = new List<RoomParticipantDto>
            {
                new RoomParticipantDto
                {
                    ParticipantId = Guid.NewGuid(),
                    DisplayName = "Alice",
                    IsMaster = true,
                    VetoPointsRemaining = 3
                }
            },
            CurrentCandidate = null,
            IsWinner = false,
            IsCountdownActive = false,
            CountdownEndsAt = null,
            DefaultVetoPoints = 3,
            RecentActions = new List<RoomActionDto>()
        };
        
        // Act
        await service.NotifyRoomStateChangedAsync(roomId, newState);
        
        // Assert
        Assert.NotNull(receivedState);
        Assert.Equal(roomId, receivedState.RoomId);
        Assert.Equal("Test Room", receivedState.ListName);
        Assert.Single(receivedState.Participants);
        Assert.Equal("Alice", receivedState.Participants.First().DisplayName);
    }
    
    [Fact]
    public async Task Subscribe_MultipleSubscribers_AllReceiveNotification()
    {
        // Arrange
        var service = new RoomNotificationService();
        var roomId = Guid.NewGuid();
        
        RoomState? state1 = null;
        RoomState? state2 = null;
        RoomState? state3 = null;
        
        service.Subscribe(roomId, state => { state1 = state; return Task.CompletedTask; });
        service.Subscribe(roomId, state => { state2 = state; return Task.CompletedTask; });
        service.Subscribe(roomId, state => { state3 = state; return Task.CompletedTask; });
        
        var newState = new RoomState
        {
            RoomId = roomId,
            ListName = "Multi-User Room",
            Participants = new List<RoomParticipantDto>(),
            CurrentCandidate = null,
            IsWinner = false,
            IsCountdownActive = false,
            CountdownEndsAt = null,
            DefaultVetoPoints = 3,
            RecentActions = new List<RoomActionDto>()
        };
        
        // Act
        await service.NotifyRoomStateChangedAsync(roomId, newState);
        
        // Assert - all three subscribers received the update
        Assert.NotNull(state1);
        Assert.NotNull(state2);
        Assert.NotNull(state3);
        Assert.Equal("Multi-User Room", state1.ListName);
        Assert.Equal("Multi-User Room", state2.ListName);
        Assert.Equal("Multi-User Room", state3.ListName);
    }
    
    [Fact]
    public async Task Unsubscribe_StopsReceivingNotifications()
    {
        // Arrange
        var service = new RoomNotificationService();
        var roomId = Guid.NewGuid();
        
        RoomState? receivedState = null;
        var callback = new Func<RoomState, Task>(state =>
        {
            receivedState = state;
            return Task.CompletedTask;
        });
        
        service.Subscribe(roomId, callback);
        
        // Act - unsubscribe
        service.Unsubscribe(roomId, callback);
        
        var newState = new RoomState
        {
            RoomId = roomId,
            ListName = "Test Room",
            Participants = new List<RoomParticipantDto>(),
            CurrentCandidate = null,
            IsWinner = false,
            IsCountdownActive = false,
            CountdownEndsAt = null,
            DefaultVetoPoints = 3,
            RecentActions = new List<RoomActionDto>()
        };
        
        await service.NotifyRoomStateChangedAsync(roomId, newState);
        
        // Assert - callback was not invoked
        Assert.Null(receivedState);
    }
    
    [Fact]
    public async Task Notify_DifferentRoom_DoesNotNotifyWrongSubscribers()
    {
        // Arrange
        var service = new RoomNotificationService();
        var room1Id = Guid.NewGuid();
        var room2Id = Guid.NewGuid();
        
        RoomState? room1State = null;
        RoomState? room2State = null;
        
        service.Subscribe(room1Id, state => { room1State = state; return Task.CompletedTask; });
        service.Subscribe(room2Id, state => { room2State = state; return Task.CompletedTask; });
        
        var newState = new RoomState
        {
            RoomId = room1Id,
            ListName = "Room 1",
            Participants = new List<RoomParticipantDto>(),
            CurrentCandidate = null,
            IsWinner = false,
            IsCountdownActive = false,
            CountdownEndsAt = null,
            DefaultVetoPoints = 3,
            RecentActions = new List<RoomActionDto>()
        };
        
        // Act - notify only room1
        await service.NotifyRoomStateChangedAsync(room1Id, newState);
        
        // Assert
        Assert.NotNull(room1State);
        Assert.Equal("Room 1", room1State.ListName);
        Assert.Null(room2State); // Room 2 subscriber should NOT be notified
    }
    
    [Fact]
    public async Task Notify_SubscriberThrowsException_OtherSubscribersStillNotified()
    {
        // Arrange
        var service = new RoomNotificationService();
        var roomId = Guid.NewGuid();
        
        RoomState? goodState1 = null;
        RoomState? goodState2 = null;
        
        // Subscriber that throws exception
        service.Subscribe(roomId, state => throw new Exception("Test exception"));
        
        // Good subscribers
        service.Subscribe(roomId, state => { goodState1 = state; return Task.CompletedTask; });
        service.Subscribe(roomId, state => { goodState2 = state; return Task.CompletedTask; });
        
        var newState = new RoomState
        {
            RoomId = roomId,
            ListName = "Resilient Room",
            Participants = new List<RoomParticipantDto>(),
            CurrentCandidate = null,
            IsWinner = false,
            IsCountdownActive = false,
            CountdownEndsAt = null,
            DefaultVetoPoints = 3,
            RecentActions = new List<RoomActionDto>()
        };
        
        // Act - should not throw, even though one subscriber throws
        await service.NotifyRoomStateChangedAsync(roomId, newState);
        
        // Assert - good subscribers still received notification
        Assert.NotNull(goodState1);
        Assert.NotNull(goodState2);
        Assert.Equal("Resilient Room", goodState1.ListName);
        Assert.Equal("Resilient Room", goodState2.ListName);
    }
}
