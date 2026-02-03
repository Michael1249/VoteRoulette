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
/// Tests focused specifically on master status visibility and correctness
/// in the UI/participant list when users and guests join/leave.
/// 
/// These tests validate:
/// 1. Master status indicator shows correctly for authenticated users
/// 2. Master status indicator shows correctly for guest users
/// 3. Master status transfers correctly when master leaves
/// 4. Master status is accurate across join/leave/rejoin scenarios
/// 5. Only ONE participant should have IsMaster = true at any time
/// </summary>
public class MasterStatusIndicatorTests
{
    private readonly ApplicationDbContext _context;
    private readonly RoomService _roomService;
    private readonly RoomConnectionService _connectionService;
    private readonly RoomNotificationService _notificationService;

    public MasterStatusIndicatorTests()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new ApplicationDbContext(options);
        var logger = new LoggerFactory().CreateLogger<RoomService>();
        _connectionService = new RoomConnectionService();
        _notificationService = new RoomNotificationService();
        var mockServiceProvider = new Mock<IServiceProvider>();
        _roomService = new RoomService(_context, logger, mockServiceProvider.Object, _connectionService, _notificationService);
    }

    private async Task<Guid> CreateListAsync(string title = "Test List")
    {
        var listId = Guid.NewGuid();
        _context.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = title,
            OwnerId = "test-owner",
            IsPublic = false
        });
        await _context.SaveChangesAsync();
        return listId;
    }

    [Fact]
    public async Task AuthenticatedUser_JoinsFirst_ShowsMasterStatus()
    {
        // Arrange
        var roomId = await CreateListAsync();

        // Act
        var state = await _roomService.JoinRoomAsync(roomId, "Alice", "user-alice", "conn1");

        // Assert
        Assert.Single(state.Participants);
        var alice = state.Participants[0];
        
        Assert.True(alice.IsMaster, "First authenticated user should be master");
        Assert.Equal("Alice", alice.DisplayName);
        Assert.Equal("user-alice", alice.UserId);
        Assert.True(alice.IsConnected);
    }

    [Fact]
    public async Task GuestUser_JoinsFirst_ShowsMasterStatus()
    {
        // Arrange
        var roomId = await CreateListAsync();

        // Act - Guest user (userId starts with "guest_")
        var state = await _roomService.JoinRoomAsync(
            roomId, 
            "GuestBob", 
            "guest_123456", 
            "conn1");

        // Assert
        Assert.Single(state.Participants);
        var bob = state.Participants[0];
        
        Assert.True(bob.IsMaster, "First guest should be master");
        Assert.Equal("GuestBob", bob.DisplayName);
        Assert.Equal("guest_123456", bob.UserId);
        Assert.True(bob.IsConnected);
    }

    [Fact]
    public async Task MultipleUsers_OnlyOneMasterIndicator()
    {
        // Arrange
        var roomId = await CreateListAsync();

        // Act - Authenticated user joins first
        var state1 = await _roomService.JoinRoomAsync(roomId, "Alice", "user-alice", "conn1");
        
        // Guest joins second
        var state2 = await _roomService.JoinRoomAsync(roomId, "GuestBob", "guest_123", "conn2");
        
        // Another authenticated user joins
        var state3 = await _roomService.JoinRoomAsync(roomId, "Charlie", "user-charlie", "conn3");

        // Assert - Final state should have exactly one master
        Assert.Equal(3, state3.Participants.Count);
        
        var masters = state3.Participants.Where(p => p.IsMaster).ToList();
        Assert.Single(masters);
        Assert.Equal("Alice", masters[0].DisplayName);
        
        // Verify non-masters
        var nonMasters = state3.Participants.Where(p => !p.IsMaster).ToList();
        Assert.Equal(2, nonMasters.Count);
        Assert.Contains(nonMasters, p => p.DisplayName == "GuestBob");
        Assert.Contains(nonMasters, p => p.DisplayName == "Charlie");
    }

    [Fact]
    public async Task MasterLeaves_NextUserShowsMasterIndicator()
    {
        // Arrange
        var roomId = await CreateListAsync();
        
        var state1 = await _roomService.JoinRoomAsync(roomId, "Alice", "user-alice", "conn1");
        var aliceId = state1.Participants[0].ParticipantId;
        Assert.True(state1.Participants[0].IsMaster, "Alice should be master initially");
        
        await Task.Delay(10); // Ensure different join times
        var state2 = await _roomService.JoinRoomAsync(roomId, "Bob", "user-bob", "conn2");
        var bobId = state2.Participants.First(p => p.DisplayName == "Bob").ParticipantId;
        Assert.False(state2.Participants.First(p => p.DisplayName == "Bob").IsMaster, "Bob should NOT be master");

        // Act - Alice (master) leaves
        var state3 = await _roomService.LeaveRoomAsync(roomId, aliceId, "conn1");

        // Assert - Bob should now show master indicator
        var connectedParticipants = state3.Participants.Where(p => p.IsConnected).ToList();
        Assert.Single(connectedParticipants);
        
        var bob = connectedParticipants[0];
        Assert.True(bob.IsMaster, "Bob should be master after Alice leaves");
        Assert.Equal("Bob", bob.DisplayName);
        Assert.Equal(bobId, bob.ParticipantId);
    }

    [Fact]
    public async Task GuestMasterLeaves_AuthUserShowsMasterIndicator()
    {
        // Arrange
        var roomId = await CreateListAsync();
        
        // Guest joins first (becomes master)
        var state1 = await _roomService.JoinRoomAsync(roomId, "GuestAlice", "guest_alice", "conn1");
        var guestId = state1.Participants[0].ParticipantId;
        Assert.True(state1.Participants[0].IsMaster, "Guest should be master initially");
        
        await Task.Delay(10);
        
        // Authenticated user joins second
        var state2 = await _roomService.JoinRoomAsync(roomId, "Bob", "user-bob", "conn2");
        var bobId = state2.Participants.First(p => p.DisplayName == "Bob").ParticipantId;
        Assert.False(state2.Participants.First(p => p.DisplayName == "Bob").IsMaster, "Bob should NOT be master yet");

        // Act - Guest (master) leaves
        var state3 = await _roomService.LeaveRoomAsync(roomId, guestId, "conn1");

        // Assert - Bob should now show master indicator
        var connectedParticipants = state3.Participants.Where(p => p.IsConnected).ToList();
        Assert.Single(connectedParticipants);
        
        var bob = connectedParticipants[0];
        Assert.True(bob.IsMaster, "Bob should be master after guest leaves");
        Assert.Equal("Bob", bob.DisplayName);
        Assert.Equal("user-bob", bob.UserId);
    }

    [Fact]
    public async Task NonMasterLeaves_MasterIndicatorUnchanged()
    {
        // Arrange
        var roomId = await CreateListAsync();
        
        var state1 = await _roomService.JoinRoomAsync(roomId, "Alice", "user-alice", "conn1");
        var aliceId = state1.Participants[0].ParticipantId;
        
        await Task.Delay(10);
        var state2 = await _roomService.JoinRoomAsync(roomId, "Bob", "user-bob", "conn2");
        var bobId = state2.Participants.First(p => p.DisplayName == "Bob").ParticipantId;

        // Act - Bob (non-master) leaves
        var state3 = await _roomService.LeaveRoomAsync(roomId, bobId, "conn2");

        // Assert - Alice should still be master
        var connectedParticipants = state3.Participants.Where(p => p.IsConnected).ToList();
        Assert.Single(connectedParticipants);
        
        var alice = connectedParticipants[0];
        Assert.True(alice.IsMaster, "Alice should still be master");
        Assert.Equal("Alice", alice.DisplayName);
        Assert.Equal(aliceId, alice.ParticipantId);
    }

    [Fact]
    public async Task AllLeave_FirstRejoinShowsMasterIndicator()
    {
        // Arrange
        var roomId = await CreateListAsync();
        
        var state1 = await _roomService.JoinRoomAsync(roomId, "Alice", "user-alice", "conn1");
        var aliceId = state1.Participants[0].ParticipantId;
        
        var state2 = await _roomService.JoinRoomAsync(roomId, "Bob", "user-bob", "conn2");
        var bobId = state2.Participants.First(p => p.DisplayName == "Bob").ParticipantId;

        // All leave
        await _roomService.LeaveRoomAsync(roomId, aliceId, "conn1");
        await _roomService.LeaveRoomAsync(roomId, bobId, "conn2");

        // Act - Bob rejoins first
        var state3 = await _roomService.JoinRoomAsync(roomId, "Bob", "user-bob", "conn3");

        // Assert - Bob should be master now
        var connectedParticipants = state3.Participants.Where(p => p.IsConnected).ToList();
        Assert.Single(connectedParticipants);
        
        var bob = connectedParticipants[0];
        Assert.True(bob.IsMaster, "Bob should be master as first to rejoin");
        Assert.Equal("Bob", bob.DisplayName);
    }

    [Fact]
    public async Task MixedUsersAndGuests_MasterStatusCorrect()
    {
        // Arrange - Complex scenario with multiple users and guests
        var roomId = await CreateListAsync();

        // Act - Build up room with mix of users
        var state1 = await _roomService.JoinRoomAsync(roomId, "Alice", "user-alice", "conn1");
        var aliceId = state1.Participants[0].ParticipantId;
        
        await Task.Delay(10);
        var state2 = await _roomService.JoinRoomAsync(roomId, "GuestBob", "guest_bob123", "conn2");
        var bobId = state2.Participants.First(p => p.DisplayName == "GuestBob").ParticipantId;
        
        await Task.Delay(10);
        var state3 = await _roomService.JoinRoomAsync(roomId, "Charlie", "user-charlie", "conn3");
        var charlieId = state3.Participants.First(p => p.DisplayName == "Charlie").ParticipantId;
        
        await Task.Delay(10);
        var state4 = await _roomService.JoinRoomAsync(roomId, "GuestDave", "guest_dave456", "conn4");

        // Assert initial state
        Assert.Equal(4, state4.Participants.Count);
        var masters = state4.Participants.Where(p => p.IsMaster).ToList();
        Assert.Single(masters);
        Assert.Equal("Alice", masters[0].DisplayName);

        // Act - Alice leaves, master should transfer
        var state5 = await _roomService.LeaveRoomAsync(roomId, aliceId, "conn1");
        
        // Assert - GuestBob should be master (next oldest)
        var connected1 = state5.Participants.Where(p => p.IsConnected).ToList();
        Assert.Equal(3, connected1.Count);
        masters = connected1.Where(p => p.IsMaster).ToList();
        Assert.Single(masters);
        Assert.Equal("GuestBob", masters[0].DisplayName);

        // Act - GuestBob leaves, master should transfer again
        var state6 = await _roomService.LeaveRoomAsync(roomId, bobId, "conn2");
        
        // Assert - Charlie should be master
        var connected2 = state6.Participants.Where(p => p.IsConnected).ToList();
        Assert.Equal(2, connected2.Count);
        masters = connected2.Where(p => p.IsMaster).ToList();
        Assert.Single(masters);
        Assert.Equal("Charlie", masters[0].DisplayName);
    }

    [Fact]
    public async Task RejoinWhileMaster_RetainsMasterStatus()
    {
        // This test verifies that if master leaves and rejoins while they're still master,
        // they don't lose master status
        
        // Arrange
        var roomId = await CreateListAsync();
        
        var state1 = await _roomService.JoinRoomAsync(roomId, "Alice", "user-alice", "conn1");
        var aliceId = state1.Participants[0].ParticipantId;
        Assert.True(state1.Participants[0].IsMaster);

        // Alice opens a second tab (multi-tab scenario)
        var state2 = await _roomService.JoinRoomAsync(roomId, "Alice", "user-alice", "conn2");
        
        // Assert - Still only one master in the list, same Alice participant
        var masters = state2.Participants.Where(p => p.IsMaster).ToList();
        Assert.Single(masters);
        Assert.Equal("Alice", masters[0].DisplayName);
        Assert.Equal(aliceId, masters[0].ParticipantId); // Same participant record
    }

    [Fact]
    public async Task DisconnectedUsers_NotConsideredForMasterStatus()
    {
        // Arrange
        var roomId = await CreateListAsync();
        
        var state1 = await _roomService.JoinRoomAsync(roomId, "Alice", "user-alice", "conn1");
        var aliceId = state1.Participants[0].ParticipantId;
        
        await Task.Delay(10);
        var state2 = await _roomService.JoinRoomAsync(roomId, "Bob", "user-bob", "conn2");
        var bobId = state2.Participants.First(p => p.DisplayName == "Bob").ParticipantId;
        
        await Task.Delay(10);
        var state3 = await _roomService.JoinRoomAsync(roomId, "Charlie", "user-charlie", "conn3");

        // Bob leaves (disconnects)
        await _roomService.LeaveRoomAsync(roomId, bobId, "conn2");

        // Act - Alice (master) leaves
        var state4 = await _roomService.LeaveRoomAsync(roomId, aliceId, "conn1");

        // Assert - Charlie should be master, NOT Bob (who is disconnected)
        var connectedParticipants = state4.Participants.Where(p => p.IsConnected).ToList();
        Assert.Single(connectedParticipants);
        
        var master = connectedParticipants.Single(p => p.IsMaster);
        Assert.Equal("Charlie", master.DisplayName);
        
        // Verify Bob is in participants list but NOT connected and NOT master
        var bob = state4.Participants.First(p => p.DisplayName == "Bob");
        Assert.False(bob.IsConnected);
        Assert.False(bob.IsMaster);
    }

    [Fact]
    public async Task GetRoomState_ShowsCorrectMasterStatus()
    {
        // This test verifies that GetRoomStateAsync returns correct master status
        // (not just the JoinRoom/LeaveRoom responses)
        
        // Arrange
        var roomId = await CreateListAsync();
        
        await _roomService.JoinRoomAsync(roomId, "Alice", "user-alice", "conn1");
        await Task.Delay(10);
        await _roomService.JoinRoomAsync(roomId, "Bob", "user-bob", "conn2");

        // Act - Get fresh room state
        var state = await _roomService.GetRoomStateAsync(roomId);

        // Assert
        Assert.Equal(2, state.Participants.Count);
        
        var masters = state.Participants.Where(p => p.IsMaster).ToList();
        Assert.Single(masters);
        Assert.Equal("Alice", masters[0].DisplayName);
        
        var bob = state.Participants.First(p => p.DisplayName == "Bob");
        Assert.False(bob.IsMaster);
    }
}

