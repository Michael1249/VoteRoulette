using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MoviePickerApp.Data;
using MoviePickerApp.Models;
using MoviePickerApp.Services;
using MoviePickerApp.Tests.Infrastructure;

namespace MoviePickerApp.Tests.Hubs;

/// <summary>
/// Integration tests for VotingRoomHub with real SignalR connections.
/// Tests multi-tab scenarios, disconnections, and master transfer as close to real-world as possible.
/// </summary>
public class VotingRoomHubIntegrationTests : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
    private static readonly string SharedDbName = "IntegrationTestDb_" + Guid.NewGuid(); // Shared across all tests in class
    private readonly WebApplicationFactory<Program> _factory;
    private ApplicationDbContext _dbContext = null!;
    private IRoomConnectionService _connectionService = null!;
    private Guid _testRoomId;
    private const string TestUserId1 = "test-user-1";
    private const string TestUserId2 = "test-user-2";
    private const string TestUserId3 = "test-user-3";

    public VotingRoomHubIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                // Remove existing DbContext registration
                var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<ApplicationDbContext>));
                if (descriptor != null)
                    services.Remove(descriptor);

                // Add in-memory database for testing
                services.AddDbContext<ApplicationDbContext>(options =>
                {
                    options.UseInMemoryDatabase(SharedDbName); // Use shared database name
                });

                // Add test authentication with default scheme
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestAuthHandler.AuthenticationScheme;
                    options.DefaultChallengeScheme = TestAuthHandler.AuthenticationScheme;
                })
                    .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(
                        TestAuthHandler.AuthenticationScheme, 
                        options => { });
                
                services.AddAuthorization();
            });

            builder.UseEnvironment("Test");
        });
    }

    public async Task InitializeAsync()
    {
        var scope = _factory.Services.CreateScope();
        _dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        _connectionService = scope.ServiceProvider.GetRequiredService<IRoomConnectionService>();

        // Create test room
        _testRoomId = Guid.NewGuid();
        
        // Create movie list first (required by VotingRoom)
        var testList = new MovieList
        {
            ListId = Guid.NewGuid(),
            Title = "Test Movie List",
            OwnerId = TestUserId1,
            CreatedAt = DateTime.UtcNow
        };
        _dbContext.MovieLists.Add(testList);
        
        _dbContext.VotingRooms.Add(new VotingRoom
        {
            RoomId = _testRoomId,
            RoomCode = "TEST01",
            ListId = testList.ListId,
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        });
        await _dbContext.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    #region Helper Methods

    /// <summary>
    /// Create a SignalR connection with authenticated user context
    /// </summary>
    private HubConnection CreateConnection(string userId, string displayName)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl($"http://localhost/votingRoomHub", options =>
            {
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult($"test-token-{userId}")!;
                options.Headers["Authorization"] = $"test-token-{userId}";
            })
            .Build();

        return connection;
    }

    /// <summary>
    /// Create a simple JWT-like token for testing (SignalR will validate)
    /// </summary>
    private string CreateTestToken(string userId, string displayName)
    {
        // In real implementation, this would be a proper JWT
        // For testing, we rely on TestServer's authentication setup
        return $"test-token-{userId}";
    }

    #endregion

    #region Multi-Tab Scenarios

    [Fact]
    public async Task SingleUser_OpensTwoTabs_ShowsAsOneParticipant()
    {
        // ARRANGE: User opens 2 browser tabs (2 SignalR connections)
        var connection1 = CreateConnection(TestUserId1, "Alice");
        var connection2 = CreateConnection(TestUserId1, "Alice");

        await connection1.StartAsync();
        await connection2.StartAsync();

        // ACT: Join room from both tabs
        var state1 = await connection1.InvokeAsync<RoomState>("JoinRoom", _testRoomId, "Alice");
        var state2 = await connection2.InvokeAsync<RoomState>("JoinRoom", _testRoomId, "Alice");

        // ASSERT: Only 1 participant in database, but 2 connections tracked
        state1.Participants.Should().HaveCount(1);
        state2.Participants.Should().HaveCount(1);
        
        var participant = state1.Participants.First();
        _connectionService.GetConnectionCount(participant.ParticipantId).Should().Be(2);
        _connectionService.IsParticipantConnected(participant.ParticipantId).Should().BeTrue();

        // CLEANUP
        await connection1.StopAsync();
        await connection2.StopAsync();
    }

    [Fact]
    public async Task SingleUser_CloseOneTab_StillConnected()
    {
        // ARRANGE: User opens 2 tabs
        var connection1 = CreateConnection(TestUserId1, "Alice");
        var connection2 = CreateConnection(TestUserId1, "Alice");

        await connection1.StartAsync();
        await connection2.StartAsync();

        var state1 = await connection1.InvokeAsync<RoomState>("JoinRoom", _testRoomId, "Alice");
        var state2 = await connection2.InvokeAsync<RoomState>("JoinRoom", _testRoomId, "Alice"); // Second tab also joins
        var participantId = state1.Participants.First().ParticipantId;

        // ACT: Close first tab (disconnect first connection)
        await connection1.StopAsync();
        await Task.Delay(100); // Allow SignalR to process disconnect

        // ASSERT: Participant still connected (second tab still open)
        _connectionService.GetConnectionCount(participantId).Should().Be(1);
        _connectionService.IsParticipantConnected(participantId).Should().BeTrue();

        // CLEANUP
        await connection2.StopAsync();
    }

    [Fact]
    public async Task SingleUser_CloseAllTabs_Disconnected()
    {
        // ARRANGE: User opens 2 tabs
        var connection1 = CreateConnection(TestUserId1, "Alice");
        var connection2 = CreateConnection(TestUserId1, "Alice");

        await connection1.StartAsync();
        await connection2.StartAsync();

        var state1 = await connection1.InvokeAsync<RoomState>("JoinRoom", _testRoomId, "Alice");
        var participantId = state1.Participants.First().ParticipantId;

        // ACT: Close both tabs (disconnect all connections)
        await connection1.StopAsync();
        await connection2.StopAsync();
        await Task.Delay(100); // Allow SignalR to process disconnects

        // ASSERT: Participant fully disconnected
        _connectionService.GetConnectionCount(participantId).Should().Be(0);
        _connectionService.IsParticipantConnected(participantId).Should().BeFalse();
    }

    #endregion

    #region Master Transfer Scenarios

    [Fact]
    public async Task MasterDisconnects_TransfersToOldestParticipant()
    {
        // ARRANGE: 3 users join room (first becomes master)
        var alice = CreateConnection(TestUserId1, "Alice");
        var bob = CreateConnection(TestUserId2, "Bob");
        var charlie = CreateConnection(TestUserId3, "Charlie");

        await alice.StartAsync();
        await bob.StartAsync();
        await charlie.StartAsync();

        var aliceState = await alice.InvokeAsync<RoomState>("JoinRoom", _testRoomId, "Alice");
        var bobState = await bob.InvokeAsync<RoomState>("JoinRoom", _testRoomId, "Bob");
        var charlieState = await charlie.InvokeAsync<RoomState>("JoinRoom", _testRoomId, "Charlie");

        var aliceId = aliceState.Participants.First(p => p.DisplayName == "Alice").ParticipantId;
        var bobId = bobState.Participants.First(p => p.DisplayName == "Bob").ParticipantId;

        // Alice should be master (first to join)
        aliceState.Participants.First(p => p.ParticipantId == aliceId).IsMaster.Should().BeTrue();

        // ACT: Alice disconnects (all tabs closed)
        await alice.StopAsync();
        await Task.Delay(200); // Allow master transfer to process

        // ASSERT: Bob should become new master (oldest remaining participant)
        var updatedState = await bob.InvokeAsync<RoomState>("GetRoomState", _testRoomId);
        updatedState.Participants.First(p => p.ParticipantId == bobId).IsMaster.Should().BeTrue();

        // CLEANUP
        await bob.StopAsync();
        await charlie.StopAsync();
    }

    [Fact]
    public async Task Master_ClosesOneTab_RemainsActive_KeepsMaster()
    {
        // ARRANGE: Master user has 2 tabs open
        var masterTab1 = CreateConnection(TestUserId1, "Alice");
        var masterTab2 = CreateConnection(TestUserId1, "Alice");
        var bob = CreateConnection(TestUserId2, "Bob");

        await masterTab1.StartAsync();
        await masterTab2.StartAsync();
        await bob.StartAsync();

        var aliceState = await masterTab1.InvokeAsync<RoomState>("JoinRoom", _testRoomId, "Alice");
        await masterTab2.InvokeAsync<RoomState>("JoinRoom", _testRoomId, "Alice");
        await bob.InvokeAsync<RoomState>("JoinRoom", _testRoomId, "Bob");

        var aliceId = aliceState.Participants.First(p => p.DisplayName == "Alice").ParticipantId;

        // ACT: Master closes one tab but keeps one open
        await masterTab1.StopAsync();
        await Task.Delay(100);

        // ASSERT: Master still connected (one tab remaining) and keeps master role
        _connectionService.IsParticipantConnected(aliceId).Should().BeTrue();
        var updatedState = await bob.InvokeAsync<RoomState>("GetRoomState", _testRoomId);
        updatedState.Participants.First(p => p.ParticipantId == aliceId).IsMaster.Should().BeTrue();

        // CLEANUP
        await masterTab2.StopAsync();
        await bob.StopAsync();
    }

    #endregion

    #region Connection State Queries

    [Fact]
    public async Task GetActiveParticipants_ReturnsOnlyConnectedUsers()
    {
        // ARRANGE: 2 users join
        var alice = CreateConnection(TestUserId1, "Alice");
        var bob = CreateConnection(TestUserId2, "Bob");

        await alice.StartAsync();
        await bob.StartAsync();

        await alice.InvokeAsync<RoomState>("JoinRoom", _testRoomId, "Alice");
        await bob.InvokeAsync<RoomState>("JoinRoom", _testRoomId, "Bob");

        // ACT: Bob disconnects
        await bob.StopAsync();
        await Task.Delay(100);

        // ASSERT: Only Alice is active
        var activeParticipants = _connectionService.GetActiveParticipants(_testRoomId);
        activeParticipants.Should().HaveCount(1);

        // CLEANUP
        await alice.StopAsync();
    }

    [Fact]
    public async Task ParticipantReconnects_SameParticipantRecord()
    {
        // ARRANGE: Alice joins, then disconnects
        var alice1 = CreateConnection(TestUserId1, "Alice");
        await alice1.StartAsync();
        var state1 = await alice1.InvokeAsync<RoomState>("JoinRoom", _testRoomId, "Alice");
        var originalParticipantId = state1.Participants.First().ParticipantId;
        
        await alice1.StopAsync();
        await Task.Delay(100);

        // ACT: Alice reconnects (new connection, same display name)
        var alice2 = CreateConnection(TestUserId1, "Alice");
        await alice2.StartAsync();
        var state2 = await alice2.InvokeAsync<RoomState>("JoinRoom", _testRoomId, "Alice");
        
        // ASSERT: Same participant record reused (persistence across disconnects)
        // NOTE: Since authentication is not fully working in tests, participants are matched by displayName (guest behavior)
        var reconnectedParticipant = state2.Participants.First(p => p.DisplayName == "Alice");
        reconnectedParticipant.ParticipantId.Should().Be(originalParticipantId, 
            "participant should persist across reconnections");

        // CLEANUP
        await alice2.StopAsync();
    }

    [Fact]
    public async Task JoinRoom_ViaHub_SetsIsConnectedTrue()
    {
        // ARRANGE: Create test list and room
        var roomService = _factory.Services.GetRequiredService<IRoomService>();
        
        // Create list first
        var list = new MovieList
        {
            ListId = _testRoomId,
            OwnerId = TestUserId1,
            Title = "Test List",
            CreatedAt = DateTime.UtcNow
        };
        _dbContext.MovieLists.Add(list);
        await _dbContext.SaveChangesAsync();
        
        // ACT: Connect via SignalR hub (simulates real web UI flow)
        var connection = CreateConnection(TestUserId1, "Alice");
        await connection.StartAsync();
        var joinState = await connection.InvokeAsync<RoomState>("JoinRoom", _testRoomId, "Alice");
        
        // Give connection service time to register
        await Task.Delay(100);
        
        // Get room state via service (simulates GetRoomStateAsync call)
        var roomState = await roomService.GetRoomStateAsync(_testRoomId);
        
        // ASSERT: Participant shows as connected
        roomState.Participants.Should().HaveCount(1, "one participant joined");
        var alice = roomState.Participants.First();
        alice.DisplayName.Should().Be("Alice");
        alice.IsConnected.Should().BeTrue("participant connected via SignalR hub");
        
        // CLEANUP
        await connection.StopAsync();
    }

    #endregion
}
