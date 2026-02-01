using MoviePickerApp.Services;
using Xunit;

namespace MoviePickerApp.Tests.Services;

/// <summary>
/// Unit tests for RoomConnectionService (in-memory connection tracking).
/// These tests validate connection lifecycle, multi-tab scenarios, and master transfer logic.
/// </summary>
public class RoomConnectionServiceTests
{
    private readonly IRoomConnectionService _connectionService;
    private readonly Guid _roomId1 = Guid.NewGuid();
    private readonly Guid _roomId2 = Guid.NewGuid();
    private readonly Guid _participant1 = Guid.NewGuid();
    private readonly Guid _participant2 = Guid.NewGuid();
    private readonly Guid _participant3 = Guid.NewGuid();

    public RoomConnectionServiceTests()
    {
        _connectionService = new RoomConnectionService();
    }

    #region Basic Connection Management

    [Fact]
    public void AddConnection_SingleConnection_IsTracked()
    {
        // Act
        _connectionService.AddConnection("conn1", _roomId1, _participant1);

        // Assert
        Assert.True(_connectionService.IsParticipantConnected(_participant1));
        Assert.Equal(1, _connectionService.GetConnectionCount(_participant1));
    }

    [Fact]
    public void RemoveConnection_AfterAdd_NoLongerTracked()
    {
        // Arrange
        _connectionService.AddConnection("conn1", _roomId1, _participant1);

        // Act
        _connectionService.RemoveConnection("conn1");

        // Assert
        Assert.False(_connectionService.IsParticipantConnected(_participant1));
        Assert.Equal(0, _connectionService.GetConnectionCount(_participant1));
    }

    [Fact]
    public void RemoveConnection_NonExistent_DoesNotThrow()
    {
        // Act & Assert - should not throw
        _connectionService.RemoveConnection("nonexistent");
    }

    [Fact]
    public void GetConnectionInfo_ValidConnection_ReturnsInfo()
    {
        // Arrange
        _connectionService.AddConnection("conn1", _roomId1, _participant1);

        // Act
        var info = _connectionService.GetConnectionInfo("conn1");

        // Assert
        Assert.NotNull(info);
        Assert.Equal(_roomId1, info.Value.RoomId);
        Assert.Equal(_participant1, info.Value.ParticipantId);
    }

    [Fact]
    public void GetConnectionInfo_InvalidConnection_ReturnsNull()
    {
        // Act
        var info = _connectionService.GetConnectionInfo("nonexistent");

        // Assert
        Assert.Null(info);
    }

    #endregion

    #region Multi-Tab Scenarios

    [Fact]
    public void MultipleConnections_SameParticipant_BothTracked()
    {
        // Arrange & Act - Same participant, two browser tabs
        _connectionService.AddConnection("conn1", _roomId1, _participant1);
        _connectionService.AddConnection("conn2", _roomId1, _participant1);

        // Assert
        Assert.True(_connectionService.IsParticipantConnected(_participant1));
        Assert.Equal(2, _connectionService.GetConnectionCount(_participant1));
    }

    [Fact]
    public void RemoveOneConnection_OtherConnectionStillActive()
    {
        // Arrange - Two tabs open
        _connectionService.AddConnection("conn1", _roomId1, _participant1);
        _connectionService.AddConnection("conn2", _roomId1, _participant1);

        // Act - Close one tab
        _connectionService.RemoveConnection("conn1");

        // Assert - Still connected via other tab
        Assert.True(_connectionService.IsParticipantConnected(_participant1));
        Assert.Equal(1, _connectionService.GetConnectionCount(_participant1));
    }

    [Fact]
    public void RemoveAllConnections_ParticipantDisconnected()
    {
        // Arrange - Two tabs open
        _connectionService.AddConnection("conn1", _roomId1, _participant1);
        _connectionService.AddConnection("conn2", _roomId1, _participant1);

        // Act - Close both tabs
        _connectionService.RemoveConnection("conn1");
        _connectionService.RemoveConnection("conn2");

        // Assert - Fully disconnected
        Assert.False(_connectionService.IsParticipantConnected(_participant1));
        Assert.Equal(0, _connectionService.GetConnectionCount(_participant1));
    }

    #endregion

    #region Room-Specific Queries

    [Fact]
    public void GetActiveParticipants_MultipleParticipants_ReturnsAll()
    {
        // Arrange
        _connectionService.AddConnection("conn1", _roomId1, _participant1);
        _connectionService.AddConnection("conn2", _roomId1, _participant2);
        _connectionService.AddConnection("conn3", _roomId1, _participant3);

        // Act
        var activeParticipants = _connectionService.GetActiveParticipants(_roomId1);

        // Assert
        Assert.Equal(3, activeParticipants.Count);
        Assert.Contains(_participant1, activeParticipants);
        Assert.Contains(_participant2, activeParticipants);
        Assert.Contains(_participant3, activeParticipants);
    }

    [Fact]
    public void GetActiveParticipants_EmptyRoom_ReturnsEmpty()
    {
        // Act
        var activeParticipants = _connectionService.GetActiveParticipants(_roomId1);

        // Assert
        Assert.Empty(activeParticipants);
    }

    [Fact]
    public void GetActiveParticipants_DifferentRooms_Isolated()
    {
        // Arrange - Participants in different rooms
        _connectionService.AddConnection("conn1", _roomId1, _participant1);
        _connectionService.AddConnection("conn2", _roomId2, _participant2);

        // Act
        var room1Active = _connectionService.GetActiveParticipants(_roomId1);
        var room2Active = _connectionService.GetActiveParticipants(_roomId2);

        // Assert
        Assert.Single(room1Active);
        Assert.Contains(_participant1, room1Active);
        Assert.DoesNotContain(_participant2, room1Active);

        Assert.Single(room2Active);
        Assert.Contains(_participant2, room2Active);
        Assert.DoesNotContain(_participant1, room2Active);
    }

    [Fact]
    public void GetActiveParticipants_ParticipantWithMultipleTabs_CountedOnce()
    {
        // Arrange - Same participant, 3 tabs
        _connectionService.AddConnection("conn1", _roomId1, _participant1);
        _connectionService.AddConnection("conn2", _roomId1, _participant1);
        _connectionService.AddConnection("conn3", _roomId1, _participant1);

        // Act
        var activeParticipants = _connectionService.GetActiveParticipants(_roomId1);

        // Assert - Should appear only once
        Assert.Single(activeParticipants);
        Assert.Contains(_participant1, activeParticipants);
    }

    #endregion

    #region Master Transfer Logic

    [Fact]
    public void GetOldestActiveParticipant_SingleParticipant_ReturnsThatParticipant()
    {
        // Arrange
        _connectionService.AddConnection("conn1", _roomId1, _participant1);
        
        var participants = new List<RoomParticipantDto>
        {
            new RoomParticipantDto
            {
                ParticipantId = _participant1,
                DisplayName = "User1",
                JoinedAt = DateTime.UtcNow.AddMinutes(-10)
            }
        };

        // Act
        var oldest = _connectionService.GetOldestActiveParticipant(_roomId1, participants);

        // Assert
        Assert.Equal(_participant1, oldest);
    }

    [Fact]
    public void GetOldestActiveParticipant_MultipleParticipants_ReturnsOldest()
    {
        // Arrange - 3 participants, different join times
        _connectionService.AddConnection("conn1", _roomId1, _participant1);
        _connectionService.AddConnection("conn2", _roomId1, _participant2);
        _connectionService.AddConnection("conn3", _roomId1, _participant3);
        
        var participants = new List<RoomParticipantDto>
        {
            new RoomParticipantDto
            {
                ParticipantId = _participant1,
                DisplayName = "User1",
                JoinedAt = DateTime.UtcNow.AddMinutes(-5) // Newest
            },
            new RoomParticipantDto
            {
                ParticipantId = _participant2,
                DisplayName = "User2",
                JoinedAt = DateTime.UtcNow.AddMinutes(-15) // Oldest
            },
            new RoomParticipantDto
            {
                ParticipantId = _participant3,
                DisplayName = "User3",
                JoinedAt = DateTime.UtcNow.AddMinutes(-10) // Middle
            }
        };

        // Act
        var oldest = _connectionService.GetOldestActiveParticipant(_roomId1, participants);

        // Assert
        Assert.Equal(_participant2, oldest); // User2 joined first
    }

    [Fact]
    public void GetOldestActiveParticipant_OnlyDisconnectedParticipants_ReturnsNull()
    {
        // Arrange - Participants exist in DB but none are connected
        var participants = new List<RoomParticipantDto>
        {
            new RoomParticipantDto
            {
                ParticipantId = _participant1,
                DisplayName = "User1",
                JoinedAt = DateTime.UtcNow.AddMinutes(-10)
            },
            new RoomParticipantDto
            {
                ParticipantId = _participant2,
                DisplayName = "User2",
                JoinedAt = DateTime.UtcNow.AddMinutes(-15)
            }
        };

        // Act
        var oldest = _connectionService.GetOldestActiveParticipant(_roomId1, participants);

        // Assert
        Assert.Null(oldest); // No one is connected
    }

    [Fact]
    public void GetOldestActiveParticipant_SomeDisconnected_ReturnsOldestConnected()
    {
        // Arrange - 3 participants, but only 2 are connected
        _connectionService.AddConnection("conn1", _roomId1, _participant1);
        // _participant2 NOT connected
        _connectionService.AddConnection("conn3", _roomId1, _participant3);
        
        var participants = new List<RoomParticipantDto>
        {
            new RoomParticipantDto
            {
                ParticipantId = _participant1,
                DisplayName = "User1",
                JoinedAt = DateTime.UtcNow.AddMinutes(-10)
            },
            new RoomParticipantDto
            {
                ParticipantId = _participant2,
                DisplayName = "User2",
                JoinedAt = DateTime.UtcNow.AddMinutes(-20) // Oldest overall, but NOT connected
            },
            new RoomParticipantDto
            {
                ParticipantId = _participant3,
                DisplayName = "User3",
                JoinedAt = DateTime.UtcNow.AddMinutes(-15) // Oldest CONNECTED
            }
        };

        // Act
        var oldest = _connectionService.GetOldestActiveParticipant(_roomId1, participants);

        // Assert
        Assert.Equal(_participant3, oldest); // User3 is oldest among connected participants
    }

    #endregion

    #region Edge Cases

    [Fact]
    public void AddConnection_DuplicateConnectionId_Overwrites()
    {
        // Arrange
        _connectionService.AddConnection("conn1", _roomId1, _participant1);

        // Act - Same connection ID, different participant (shouldn't happen in practice)
        _connectionService.AddConnection("conn1", _roomId1, _participant2);

        // Assert - Should be associated with participant2 now
        var info = _connectionService.GetConnectionInfo("conn1");
        Assert.NotNull(info);
        Assert.Equal(_participant2, info.Value.ParticipantId);
    }

    [Fact]
    public void ConcurrentConnections_DifferentRooms_Isolated()
    {
        // Arrange - Same participant in two different rooms (unlikely but possible)
        _connectionService.AddConnection("conn1", _roomId1, _participant1);
        _connectionService.AddConnection("conn2", _roomId2, _participant1);

        // Act
        var room1Active = _connectionService.GetActiveParticipants(_roomId1);
        var room2Active = _connectionService.GetActiveParticipants(_roomId2);

        // Assert
        Assert.Single(room1Active);
        Assert.Contains(_participant1, room1Active);
        Assert.Single(room2Active);
        Assert.Contains(_participant1, room2Active);
    }

    #endregion
}
