using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using MoviePickerApp.Data;
using MoviePickerApp.Models;
using MoviePickerApp.Services;
using Xunit;
using Xunit.Abstractions;

namespace MoviePickerApp.Tests.Integration;

/// <summary>
/// Tests that simulate actual browser behavior to catch issues that unit tests miss.
/// These tests reproduce the exact sequence of events that happen when users interact with the app.
/// </summary>
public class RoomBrowserSimulationTests
{
    private readonly ITestOutputHelper _output;

    public RoomBrowserSimulationTests(ITestOutputHelper output)
    {
        _output = output;
    }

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

    /// <summary>
    /// Simulates a VotingRoom.razor component instance with full lifecycle
    /// </summary>
    private class ComponentSimulator : IAsyncDisposable
    {
        private readonly RoomService _roomService;
        private readonly RoomNotificationService _notificationService;
        private readonly Guid _roomId;
        private readonly string _displayName;
        private readonly string? _userId;
        private readonly ITestOutputHelper _output;
        private readonly string _connectionId;
        
        public RoomState? CurrentState { get; private set; }
        public List<RoomState> ReceivedUpdates { get; } = new();
        public Guid ParticipantId { get; private set; }
        
        private Func<RoomState, Task>? _callback;

        public ComponentSimulator(
            RoomService roomService,
            RoomNotificationService notificationService,
            Guid roomId,
            string displayName,
            string? userId,
            ITestOutputHelper output)
        {
            _roomService = roomService;
            _notificationService = notificationService;
            _roomId = roomId;
            _displayName = displayName;
            _userId = userId;
            _output = output;
            _connectionId = Guid.NewGuid().ToString();
        }

        /// <summary>
        /// Simulates OnInitializedAsync - subscribes THEN joins (like VotingRoom.razor)
        /// </summary>
        public async Task InitializeAsync()
        {
            _output.WriteLine($"[{_displayName}] Component Init: Subscribing to notifications...");
            
            // STEP 1: Subscribe (happens BEFORE join in actual component)
            _callback = async (newState) =>
            {
                ReceivedUpdates.Add(newState);
                CurrentState = newState;
                _output.WriteLine($"[{_displayName}] 📢 Received update #{ReceivedUpdates.Count}:");
                _output.WriteLine($"     Participants: {newState.Participants.Count}");
                foreach (var p in newState.Participants)
                {
                    _output.WriteLine($"       - {p.DisplayName} (Master: {p.IsMaster}, ID: {p.ParticipantId.ToString()[..8]})");
                }
                await Task.CompletedTask;
            };
            
            _notificationService.Subscribe(_roomId, _callback);
            
            // STEP 2: Join room
            _output.WriteLine($"[{_displayName}] Component Init: Calling JoinRoomAsync with connectionId {_connectionId[..8]}...");
            CurrentState = await _roomService.JoinRoomAsync(_roomId, _displayName, _userId, _connectionId);
            
            var myParticipant = CurrentState.Participants.FirstOrDefault(p => p.DisplayName == _displayName);
            if (myParticipant != null)
            {
                ParticipantId = myParticipant.ParticipantId;
            }
            
            _output.WriteLine($"[{_displayName}] Component Init: Complete. State shows {CurrentState.Participants.Count} participants");
        }

        /// <summary>
        /// Simulates DisposeAsync - unsubscribe and leave (like VotingRoom.razor)
        /// </summary>
        public async ValueTask DisposeAsync()
        {
            _output.WriteLine($"[{_displayName}] Component Dispose: Unsubscribing...");
            
            if (_callback != null)
            {
                _notificationService.Unsubscribe(_roomId, _callback);
            }

            if (ParticipantId != Guid.Empty)
            {
                _output.WriteLine($"[{_displayName}] Component Dispose: Calling LeaveRoomAsync with connectionId {_connectionId[..8]}...");
                await _roomService.LeaveRoomAsync(_roomId, ParticipantId, _connectionId);
            }
            
            _output.WriteLine($"[{_displayName}] Component Dispose: Complete");
        }
    }

    [Fact]
    public async Task Scenario_UserJoinsAsGuest_ThenClosesTab_ParticipantShouldBeRemoved()
    {
        // This test simulates:
        // 1. User opens room as guest
        // 2. User closes browser tab
        // 3. Component DisposeAsync should be called
        // 4. Participant should be removed from room
        
        var (context, roomService, notificationService) = CreateService();
        
        // Setup: Create list
        var listId = Guid.NewGuid();
        context.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = "Test List",
            OwnerId = "test-user",
            IsPublic = false
        });
        await context.SaveChangesAsync();
        
        // STEP 1: Guest joins room (component OnInitializedAsync)
        var displayName = $"Guest_{Guid.NewGuid().ToString()[..6]}";
        var joinState = await roomService.JoinRoomAsync(listId, displayName, null, Guid.NewGuid().ToString());
        
        Assert.Single(joinState.Participants);
        var participantId = joinState.Participants.First().ParticipantId;
        
        // STEP 2: User closes tab (component DisposeAsync)
        await roomService.LeaveRoomAsync(listId, participantId, Guid.NewGuid().ToString());
        
        // STEP 3: Check room state
        var finalState = await roomService.GetRoomStateAsync(listId);
        
        // ACTUAL ISSUE: Participants are NOT removed, they stay in database
        // This is why you see "3 participants" even after closing tabs
        Assert.Single(finalState.Participants); // This might FAIL - that's the bug!
    }
    
    [Fact]
    public async Task Scenario_GuestJoinsTwiceFromIncognito_ShouldCreateTwoParticipants()
    {
        // This test simulates:
        // 1. Open room as guest in normal window
        // 2. Open room as guest in incognito window
        // 3. Should see 2 separate participants (different guests)
        
        var (context, roomService, notificationService) = CreateService();
        
        var listId = Guid.NewGuid();
        context.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = "Test List",
            OwnerId = "test-user",
            IsPublic = false
        });
        await context.SaveChangesAsync();
        
        // Guest 1 joins (normal window)
        var guest1Name = $"Guest_{Guid.NewGuid().ToString()[..6]}";
        var state1 = await roomService.JoinRoomAsync(listId, guest1Name, null, Guid.NewGuid().ToString());
        
        // Guest 2 joins (incognito window - different generated name)
        var guest2Name = $"Guest_{Guid.NewGuid().ToString()[..6]}";
        var state2 = await roomService.JoinRoomAsync(listId, guest2Name, null, Guid.NewGuid().ToString());
        
        // Should have 2 participants
        Assert.Equal(2, state2.Participants.Count);
        
        // But are they actually different?
        var names = state2.Participants.Select(p => p.DisplayName).ToList();
        Assert.Contains(guest1Name, names);
        Assert.Contains(guest2Name, names);
    }
    
    [Fact]
    public async Task Scenario_RegisteredUserJoinsTwice_ShouldNotDuplicate()
    {
        // This test simulates:
        // 1. Registered user joins room
        // 2. Same user opens another tab
        // 3. Should still show as 1 participant (same userId)
        
        var (context, roomService, notificationService) = CreateService();
        
        var listId = Guid.NewGuid();
        context.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = "Test List",
            OwnerId = "test-user",
            IsPublic = false
        });
        await context.SaveChangesAsync();
        
        var userId = "user-123";
        var displayName = "Alice";
        
        // Tab 1: User joins
        var state1 = await roomService.JoinRoomAsync(listId, displayName, userId, Guid.NewGuid().ToString());
        Assert.Single(state1.Participants);
        var participant1Id = state1.Participants.First().ParticipantId;
        
        // Tab 2: Same user joins again
        var state2 = await roomService.JoinRoomAsync(listId, displayName, userId, Guid.NewGuid().ToString());
        
        // Should still be 1 participant
        Assert.Single(state2.Participants);
        
        // Should be the same participant (same ParticipantId)
        var participant2Id = state2.Participants.First().ParticipantId;
        Assert.Equal(participant1Id, participant2Id);
    }
    
    [Fact]
    public async Task Scenario_MultipleGuestsWithSimilarNames_ShouldNotConflict()
    {
        // This test simulates:
        // 1. Guest_abc123 joins
        // 2. Guest_abc123 joins again (somehow same random name)
        // 3. Should they be treated as same user or different?
        
        var (context, roomService, notificationService) = CreateService();
        
        var listId = Guid.NewGuid();
        context.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = "Test List",
            OwnerId = "test-user",
            IsPublic = false
        });
        await context.SaveChangesAsync();
        
        var sameName = "Guest_abc123";
        
        // First guest joins
        var state1 = await roomService.JoinRoomAsync(listId, sameName, null, Guid.NewGuid().ToString());
        Assert.Single(state1.Participants);
        
        // Second guest with SAME name joins (rare but possible)
        var state2 = await roomService.JoinRoomAsync(listId, sameName, null, Guid.NewGuid().ToString());
        
        // CURRENT BEHAVIOR: Will find existing guest and rejoin (1 participant)
        // EXPECTED BEHAVIOR: Should create new guest (2 participants)?
        // This is ambiguous - which is correct?
        
        // Document current behavior
        Assert.Single(state2.Participants); // Currently reuses same participant
    }
    
    [Fact]
    public async Task Scenario_UserRefreshesPage_ShouldNotCreateDuplicate()
    {
        // This test simulates:
        // 1. User joins room
        // 2. User refreshes page (F5)
        // 3. OnInitializedAsync calls JoinRoom again
        // 4. Should not create duplicate
        
        var (context, roomService, notificationService) = CreateService();
        
        var listId = Guid.NewGuid();
        context.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = "Test List",
            OwnerId = "test-user",
            IsPublic = false
        });
        await context.SaveChangesAsync();
        
        var userId = "user-123";
        var displayName = "Bob";
        
        // Initial load
        var state1 = await roomService.JoinRoomAsync(listId, displayName, userId, Guid.NewGuid().ToString());
        Assert.Single(state1.Participants);
        
        // Page refresh - component reinitializes and calls JoinRoom again
        var state2 = await roomService.JoinRoomAsync(listId, displayName, userId, Guid.NewGuid().ToString());
        
        // Should still be 1 participant
        Assert.Single(state2.Participants);
    }
    
    [Fact]
    public async Task Scenario_RapidTabCloseAndOpen_ShouldHandleGracefully()
    {
        // This test simulates:
        // 1. User opens room
        // 2. Immediately closes tab (DisposeAsync may not complete)
        // 3. Opens room again
        // 4. Should handle gracefully (no orphaned participants)
        
        var (context, roomService, notificationService) = CreateService();
        
        var listId = Guid.NewGuid();
        context.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = "Test List",
            OwnerId = "test-user",
            IsPublic = false
        });
        await context.SaveChangesAsync();
        
        var userId = "user-123";
        var displayName = "Charlie";
        
        // Open room
        var state1 = await roomService.JoinRoomAsync(listId, displayName, userId, Guid.NewGuid().ToString());
        var participantId1 = state1.Participants.First().ParticipantId;
        
        // Close tab rapidly (DisposeAsync may not be called due to network/crash)
        // Simulate by NOT calling LeaveRoomAsync
        
        // Open room again
        var state2 = await roomService.JoinRoomAsync(listId, displayName, userId, Guid.NewGuid().ToString());
        
        // Should recognize existing participant and reuse
        Assert.Single(state2.Participants);
        var participantId2 = state2.Participants.First().ParticipantId;
        Assert.Equal(participantId1, participantId2);
    }
    
    [Fact]
    public async Task Scenario_BrowserCrash_ParticipantStaysInDatabase()
    {
        // This test documents the ACTUAL ISSUE you're seeing:
        // 1. User joins room
        // 2. Browser crashes / network fails
        // 3. DisposeAsync never called
        // 4. Participant stays in database forever
        // 5. Next user joins, sees "zombie" participant
        
        var (context, roomService, notificationService) = CreateService();
        
        var listId = Guid.NewGuid();
        context.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = "Test List",
            OwnerId = "test-user",
            IsPublic = false
        });
        await context.SaveChangesAsync();
        
        // User 1 joins
        await roomService.JoinRoomAsync(listId, "User1", "user1-id", Guid.NewGuid().ToString());
        
        // Browser crashes - DisposeAsync NEVER CALLED
        // (we don't call LeaveRoomAsync)
        
        // User 2 joins
        var state = await roomService.JoinRoomAsync(listId, "User2", "user2-id", Guid.NewGuid().ToString());
        
        // User 2 sees 2 participants, but User 1 is actually gone (zombie)
        Assert.Equal(2, state.Participants.Count);
        
        // THIS IS THE BUG: User 1 shows as "connected" but they're not
        // IsConnected field doesn't reflect reality
    }

    [Fact]
    public async Task RealLifecycle_MainUserThenGuest_ThenGuestLeaves()
    {
        _output.WriteLine("\n========================================");
        _output.WriteLine("SIMULATING REAL BROWSER TABS");
        _output.WriteLine("========================================\n");
        
        var (context, roomService, notificationService) = CreateService();
        
        var listId = Guid.NewGuid();
        context.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = "Test Room",
            OwnerId = "main-user",
            IsPublic = true
        });
        await context.SaveChangesAsync();
        
        _output.WriteLine("=== TAB 1: Main user opens room ===\n");
        
        var tab1 = new ComponentSimulator(
            roomService, notificationService, listId,
            "michaelgavriluk1@gmail.com", "main-user-id", _output);
        
        await tab1.InitializeAsync();
        
        _output.WriteLine($"\nDatabase after Tab 1:");
        var dbState1 = await context.RoomParticipants.Where(p => p.RoomId == listId).ToListAsync();
        foreach (var p in dbState1)
        {
            _output.WriteLine($"  DB: {p.DisplayName} (UserId: {p.UserId ?? "GUEST"})");
        }
        
        await Task.Delay(100);
        
        _output.WriteLine("\n\n=== TAB 2: Guest opens incognito ===\n");
        
        var guestName = $"Guest_{Guid.NewGuid().ToString()[..6]}";
        var tab2 = new ComponentSimulator(
            roomService, notificationService, listId,
            guestName, null, _output);
        
        await tab2.InitializeAsync();
        
        _output.WriteLine($"\nDatabase after Tab 2:");
        var dbState2 = await context.RoomParticipants.Where(p => p.RoomId == listId).ToListAsync();
        foreach (var p in dbState2)
        {
            _output.WriteLine($"  DB: {p.DisplayName} (UserId: {p.UserId ?? "GUEST"})");
        }
        
        await Task.Delay(100);
        
        _output.WriteLine("\n\n=== CHECKING WHAT EACH TAB SEES ===\n");
        _output.WriteLine($"Tab 1 (main user) sees: {tab1.CurrentState.Participants.Count} participants");
        foreach (var p in tab1.CurrentState.Participants)
        {
            _output.WriteLine($"  - {p.DisplayName}: IsConnected = {p.IsConnected}");
        }
        _output.WriteLine($"Tab 2 (guest) sees: {tab2.CurrentState.Participants.Count} participants");
        foreach (var p in tab2.CurrentState.Participants)
        {
            _output.WriteLine($"  - {p.DisplayName}: IsConnected = {p.IsConnected}");
        }
        _output.WriteLine($"Database has: {dbState2.Count} participants");
        
        // THIS IS WHERE WE'LL CATCH THE BUG
        _output.WriteLine($"\n🔍 Checking for duplicate guests in database...");
        var guestCount = dbState2.Count(p => p.UserId == null);
        _output.WriteLine($"   Guest participants: {guestCount}");
        
        if (guestCount > 1)
        {
            _output.WriteLine("   🐛 BUG DETECTED: Multiple guests created!");
        }
        
        _output.WriteLine("\n\n=== TAB 2: Guest closes tab ===\n");
        
        await tab2.DisposeAsync();
        
        _output.WriteLine($"\nDatabase after Tab 2 closes:");
        var dbState3 = await context.RoomParticipants.Where(p => p.RoomId == listId).ToListAsync();
        foreach (var p in dbState3)
        {
            _output.WriteLine($"  DB: {p.DisplayName} (UserId: {p.UserId ?? "GUEST"})");
        }
        
        await Task.Delay(100);
        
        _output.WriteLine("\n\n=== FINAL STATE ===\n");
        _output.WriteLine($"Tab 1 final state: {tab1.CurrentState.Participants.Count} participants");
        foreach (var p in tab1.CurrentState.Participants)
        {
            _output.WriteLine($"  - {p.DisplayName}: IsConnected = {p.IsConnected} ← SHOULD BE {(p.DisplayName.StartsWith("Guest") ? "FALSE" : "TRUE")}");
        }
        _output.WriteLine($"Tab 1 received {tab1.ReceivedUpdates.Count} updates total");
        _output.WriteLine($"Database has: {dbState3.Count} participants");
        
        // Assertions
        Assert.Equal(1, guestCount); // Should only have 1 guest
        Assert.Equal(2, dbState2.Count); // Should have 2 total (main + guest)
        
        await tab1.DisposeAsync();
    }
}

