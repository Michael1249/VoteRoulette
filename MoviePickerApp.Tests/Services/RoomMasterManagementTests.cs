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

namespace MoviePickerApp.Tests.Services;

/// <summary>
/// Comprehensive tests for room master role management.
/// 
/// Requirements:
/// 1. At all times, there should be exactly one master among ONLINE participants
/// 2. If master leaves, status transfers to another ONLINE user automatically
/// 3. If no users online - no master
/// 4. When first user joins, they become master automatically
/// </summary>
public class RoomMasterManagementTests
{
    private readonly ApplicationDbContext _context;
    private readonly RoomService _roomService;
    private readonly RoomConnectionService _connectionService;
    private readonly RoomNotificationService _notificationService;

    public RoomMasterManagementTests()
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
    public async Task FirstJoin_BecomesMaster()
    {
        // Arrange
        var roomId = await CreateListAsync();

        // Act
        var state = await _roomService.JoinRoomAsync(roomId, "User1", "user1", "conn1");

        // Assert
        Assert.Single(state.Participants);
        var participant = state.Participants[0];
        Assert.True(participant.IsMaster, "First participant should be master");
        Assert.True(participant.IsConnected, "First participant should be connected");
    }

    [Fact]
    public async Task SecondJoin_DoesNotBecomeMaster()
    {
        // Arrange
        var roomId = await CreateListAsync();
        await _roomService.JoinRoomAsync(roomId, "User1", "user1", "conn1");

        // Act
        var state = await _roomService.JoinRoomAsync(roomId, "User2", "user2", "conn2");

        // Assert
        Assert.Equal(2, state.Participants.Count);
        var master = state.Participants.Single(p => p.IsMaster);
        Assert.Equal("User1", master.DisplayName);
    }

    [Fact]
    public async Task ExactlyOneMaster_AtAllTimes()
    {
        // Arrange
        var roomId = await CreateListAsync();

        // Act & Assert - Add 5 users
        for (int i = 1; i <= 5; i++)
        {
            var state = await _roomService.JoinRoomAsync(roomId, $"User{i}", $"user{i}", $"conn{i}");
            
            var masters = state.Participants.Where(p => p.IsMaster).ToList();
            Assert.Single(masters);
            Assert.Equal("User1", masters[0].DisplayName);
        }
    }

    [Fact]
    public async Task MasterLeaves_NextOldestBecomesMaster()
    {
        // Arrange
        var roomId = await CreateListAsync();
        var state1 = await _roomService.JoinRoomAsync(roomId, "User1", "user1", "conn1");
        var user1Id = state1.Participants[0].ParticipantId;
        
        var state2 = await _roomService.JoinRoomAsync(roomId, "User2", "user2", "conn2");
        var user2Id = state2.Participants.First(p => p.DisplayName == "User2").ParticipantId;
        
        await _roomService.JoinRoomAsync(roomId, "User3", "user3", "conn3");

        // Act - Master leaves
        var stateAfterLeave = await _roomService.LeaveRoomAsync(roomId, user1Id, "conn1");

        // Assert - only CONNECTED participants should be considered
        var connectedParticipants = stateAfterLeave.Participants.Where(p => p.IsConnected).ToList();
        Assert.Equal(2, connectedParticipants.Count);
        var newMaster = connectedParticipants.Single(p => p.IsMaster);
        Assert.Equal("User2", newMaster.DisplayName);
        Assert.Equal(user2Id, newMaster.ParticipantId);
    }

    [Fact]
    public async Task AllUsersLeave_NoMaster()
    {
        // Arrange
        var roomId = await CreateListAsync();
        var state1 = await _roomService.JoinRoomAsync(roomId, "User1", "user1", "conn1");
        var user1Id = state1.Participants[0].ParticipantId;
        
        var state2 = await _roomService.JoinRoomAsync(roomId, "User2", "user2", "conn2");
        var user2Id = state2.Participants.First(p => p.DisplayName == "User2").ParticipantId;

        // Act - All users leave
        await _roomService.LeaveRoomAsync(roomId, user1Id, "conn1");
        var finalState = await _roomService.LeaveRoomAsync(roomId, user2Id, "conn2");

        // Assert
        Assert.DoesNotContain(finalState.Participants, p => p.IsConnected);
        Assert.DoesNotContain(finalState.Participants, p => p.IsMaster);
    }

    [Fact]
    public async Task AllUsersLeave_FirstToRejoinBecomesMaster()
    {
        // Arrange
        var roomId = await CreateListAsync();
        var state1 = await _roomService.JoinRoomAsync(roomId, "User1", "user1", "conn1");
        var user1Id = state1.Participants[0].ParticipantId;
        
        var state2 = await _roomService.JoinRoomAsync(roomId, "User2", "user2", "conn2");
        var user2Id = state2.Participants.First(p => p.DisplayName == "User2").ParticipantId;

        // All leave
        await _roomService.LeaveRoomAsync(roomId, user1Id, "conn1");
        await _roomService.LeaveRoomAsync(roomId, user2Id, "conn2");

        // Act - User2 rejoins first (should become master)
        var rejoinState = await _roomService.JoinRoomAsync(roomId, "User2", "user2", "conn3");

        // Assert
        var participants = rejoinState.Participants.Where(p => p.IsConnected).ToList();
        Assert.Single(participants);
        Assert.True(participants[0].IsMaster, "First to rejoin should become master");
        Assert.Equal("User2", participants[0].DisplayName);
    }

    [Fact]
    public async Task MasterLeavesWithThreeUsers_CorrectSuccession()
    {
        // Arrange
        var roomId = await CreateListAsync();
        var state1 = await _roomService.JoinRoomAsync(roomId, "User1", "user1", "conn1");
        var user1Id = state1.Participants[0].ParticipantId;
        
        await Task.Delay(10); // Ensure different join times
        var state2 = await _roomService.JoinRoomAsync(roomId, "User2", "user2", "conn2");
        var user2Id = state2.Participants.First(p => p.DisplayName == "User2").ParticipantId;
        
        await Task.Delay(10);
        await _roomService.JoinRoomAsync(roomId, "User3", "user3", "conn3");

        // Act - User1 (master) leaves
        var stateAfter = await _roomService.LeaveRoomAsync(roomId, user1Id, "conn1");

        // Assert - only CONNECTED participants
        var connectedParticipants = stateAfter.Participants.Where(p => p.IsConnected).ToList();
        var masters = connectedParticipants.Where(p => p.IsMaster).ToList();
        Assert.Single(masters);
        Assert.Equal("User2", masters[0].DisplayName);
        Assert.Equal(user2Id, masters[0].ParticipantId);
    }

    [Fact]
    public async Task ComplexScenario_MultipleJoinsAndLeaves()
    {
        // Arrange
        var roomId = await CreateListAsync();

        // User1 joins (becomes master)
        var state1 = await _roomService.JoinRoomAsync(roomId, "User1", "user1", "conn1");
        var user1Id = state1.Participants[0].ParticipantId;
        Assert.True(state1.Participants[0].IsMaster);

        // User2 joins
        await Task.Delay(10);
        var state2 = await _roomService.JoinRoomAsync(roomId, "User2", "user2", "conn2");
        var user2Id = state2.Participants.First(p => p.DisplayName == "User2").ParticipantId;
        Assert.Single(state2.Participants, p => p.IsMaster);

        // User3 joins
        await Task.Delay(10);
        var state3 = await _roomService.JoinRoomAsync(roomId, "User3", "user3", "conn3");
        var user3Id = state3.Participants.First(p => p.DisplayName == "User3").ParticipantId;
        Assert.Single(state3.Participants, p => p.IsMaster);

        // User1 (master) leaves - User2 should become master
        var state4 = await _roomService.LeaveRoomAsync(roomId, user1Id, "conn1");
        var master1 = state4.Participants.Single(p => p.IsMaster);
        Assert.Equal("User2", master1.DisplayName);

        // User4 joins
        await Task.Delay(10);
        var state5 = await _roomService.JoinRoomAsync(roomId, "User4", "user4", "conn4");
        var user4Id = state5.Participants.First(p => p.DisplayName == "User4").ParticipantId;
        Assert.Equal("User2", state5.Participants.Single(p => p.IsMaster).DisplayName);

        // User2 (current master) leaves - User3 should become master
        var state6 = await _roomService.LeaveRoomAsync(roomId, user2Id, "conn2");
        var master2 = state6.Participants.Single(p => p.IsMaster);
        Assert.Equal("User3", master2.DisplayName);

        // User3 leaves - User4 should become master
        var state7 = await _roomService.LeaveRoomAsync(roomId, user3Id, "conn3");
        var master3 = state7.Participants.Single(p => p.IsMaster);
        Assert.Equal("User4", master3.DisplayName);

        // User4 (last one) leaves - no master
        var state8 = await _roomService.LeaveRoomAsync(roomId, user4Id, "conn4");
        Assert.DoesNotContain(state8.Participants, p => p.IsMaster);
    }

    [Fact]
    public async Task NonMasterLeaves_MasterUnchanged()
    {
        // Arrange
        var roomId = await CreateListAsync();
        var state1 = await _roomService.JoinRoomAsync(roomId, "User1", "user1", "conn1");
        var user1Id = state1.Participants[0].ParticipantId;
        
        var state2 = await _roomService.JoinRoomAsync(roomId, "User2", "user2", "conn2");
        var user2Id = state2.Participants.First(p => p.DisplayName == "User2").ParticipantId;
        
        await _roomService.JoinRoomAsync(roomId, "User3", "user3", "conn3");

        // Act - Non-master (User2) leaves
        var stateAfter = await _roomService.LeaveRoomAsync(roomId, user2Id, "conn2");

        // Assert
        var master = stateAfter.Participants.Single(p => p.IsMaster);
        Assert.Equal("User1", master.DisplayName);
        Assert.Equal(user1Id, master.ParticipantId);
    }

    [Fact]
    public async Task RejoiningSameUser_PreservesMasterIfTheyWereMaster()
    {
        // Arrange
        var roomId = await CreateListAsync();
        
        // User1 joins and becomes master
        var state1 = await _roomService.JoinRoomAsync(roomId, "User1", "user1", "conn1");
        var user1Id = state1.Participants[0].ParticipantId;
        Assert.True(state1.Participants[0].IsMaster);

        // User2 joins
        await _roomService.JoinRoomAsync(roomId, "User2", "user2", "conn2");

        // User1 leaves
        await _roomService.LeaveRoomAsync(roomId, user1Id, "conn1");

        // User2 should now be master
        var stateBeforeRejoin = await _roomService.GetRoomStateAsync(roomId);
        var user2 = stateBeforeRejoin.Participants.First(p => p.DisplayName == "User2");
        Assert.True(user2.IsMaster);

        // Act - User1 rejoins (but User2 is already master, so User1 should NOT be master)
        var rejoinState = await _roomService.JoinRoomAsync(roomId, "User1", "user1", "conn3");

        // Assert
        var masters = rejoinState.Participants.Where(p => p.IsMaster).ToList();
        Assert.Single(masters);
        Assert.Equal("User2", masters[0].DisplayName);
        
        var rejoinedUser1 = rejoinState.Participants.First(p => p.DisplayName == "User1");
        Assert.False(rejoinedUser1.IsMaster);
    }

    [Fact]
    public async Task TransferMaster_ExplicitTransfer_Works()
    {
        // Arrange
        var roomId = await CreateListAsync();
        var state1 = await _roomService.JoinRoomAsync(roomId, "User1", "user1", "conn1");
        var user1Id = state1.Participants[0].ParticipantId;
        
        var state2 = await _roomService.JoinRoomAsync(roomId, "User2", "user2", "conn2");
        var user2Id = state2.Participants.First(p => p.DisplayName == "User2").ParticipantId;

        // Act - Explicit transfer from User1 to User2
        var stateAfter = await _roomService.TransferMasterAsync(roomId, user1Id, user2Id);

        // Assert
        var user1After = stateAfter.Participants.First(p => p.ParticipantId == user1Id);
        var user2After = stateAfter.Participants.First(p => p.ParticipantId == user2Id);
        
        Assert.False(user1After.IsMaster);
        Assert.True(user2After.IsMaster);
        Assert.Single(stateAfter.Participants, p => p.IsMaster);
    }

    [Fact]
    public async Task MasterInvariant_NeverViolated()
    {
        // This test simulates random operations and verifies the master invariant is never violated
        var roomId = await CreateListAsync();
        var random = new Random(42); // Seed for reproducibility
        var activeUsers = new System.Collections.Generic.List<(Guid participantId, string userId, string displayName, string connId)>();

        // Perform 50 random operations
        for (int i = 0; i < 50; i++)
        {
            var operation = random.Next(0, 100);

            if (operation < 60 || activeUsers.Count == 0) // 60% chance to join (or forced if empty)
            {
                var userName = $"User{Guid.NewGuid().ToString()[..6]}";
                var userId = $"user{Guid.NewGuid()}";
                var connId = $"conn{Guid.NewGuid()}";
                
                var state = await _roomService.JoinRoomAsync(roomId, userName, userId, connId);
                var participant = state.Participants.First(p => p.DisplayName == userName);
                activeUsers.Add((participant.ParticipantId, userId, userName, connId));
            }
            else // 40% chance to leave
            {
                var userToRemove = activeUsers[random.Next(activeUsers.Count)];
                await _roomService.LeaveRoomAsync(roomId, userToRemove.participantId, userToRemove.connId);
                activeUsers.Remove(userToRemove);
            }

            // Verify invariant: exactly one master if any users connected, zero masters if none connected
            var currentState = await _roomService.GetRoomStateAsync(roomId);
            var connectedParticipants = currentState.Participants.Where(p => p.IsConnected).ToList();
            var masters = connectedParticipants.Where(p => p.IsMaster).ToList();

            if (connectedParticipants.Count > 0)
            {
                Assert.Single(masters);
                Assert.True(masters[0].IsMaster, $"Iteration {i}: Should have exactly one master when {connectedParticipants.Count} users connected");
            }
            else
            {
                Assert.Empty(masters);
            }
        }
    }

    [Fact]
    public async Task MasterLeaves_OnlyConnectedUsersConsideredForSuccession()
    {
        // This test will fail with current implementation if master transfer doesn't check IsConnected
        // We need to verify that when master leaves, only CONNECTED participants are considered

        var roomId = await CreateListAsync();
        
        // User1 joins and becomes master
        var state1 = await _roomService.JoinRoomAsync(roomId, "User1", "user1", "conn1");
        var user1Id = state1.Participants[0].ParticipantId;

        // User2 joins
        await Task.Delay(10);
        var state2 = await _roomService.JoinRoomAsync(roomId, "User2", "user2", "conn2");
        var user2Id = state2.Participants.First(p => p.DisplayName == "User2").ParticipantId;

        // User3 joins
        await Task.Delay(10);
        await _roomService.JoinRoomAsync(roomId, "User3", "user3", "conn3");

        // User2 leaves (becomes disconnected but record remains)
        await _roomService.LeaveRoomAsync(roomId, user2Id, "conn2");

        // Act - User1 (master) leaves - User3 should become master (NOT User2 who is disconnected)
        var stateAfter = await _roomService.LeaveRoomAsync(roomId, user1Id, "conn1");

        // Assert
        var connectedParticipants = stateAfter.Participants.Where(p => p.IsConnected).ToList();
        Assert.Single(connectedParticipants);
        
        var master = stateAfter.Participants.Single(p => p.IsMaster);
        Assert.Equal("User3", master.DisplayName);
        Assert.True(master.IsConnected, "New master must be a connected user");
    }
}
