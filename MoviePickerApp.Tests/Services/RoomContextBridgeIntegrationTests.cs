using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MoviePickerApp.Data;
using MoviePickerApp.Models;
using MoviePickerApp.Services;
using Xunit;

namespace MoviePickerApp.Tests.Services;

/// <summary>
/// Integration tests for RoomContextBridge with scoped service approach.
/// Tests that the context persists across component boundaries (UserMenu → VotingRoom)
/// while maintaining per-circuit isolation.
/// </summary>
public class RoomContextBridgeIntegrationTests : IDisposable
{
    private readonly ServiceProvider _serviceProvider;
    private readonly string _dbName;

    public RoomContextBridgeIntegrationTests()
    {
        _dbName = $"TestDb_{Guid.NewGuid()}";
        var services = new ServiceCollection();

        // Add in-memory database with shared name across all scopes
        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseInMemoryDatabase(_dbName));

        // Add Identity
        services.AddIdentity<ApplicationUser, IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        // Add logging
        services.AddLogging(builder => builder.AddConsole());

        // Add services (scoped, like in the real app)
        services.AddScoped<IRoomService, RoomService>();
        services.AddScoped<IRoomContextBridge, RoomContextBridge>();
        services.AddSingleton<IRoomNotificationService, RoomNotificationService>();
        services.AddSingleton<IRoomConnectionService, RoomConnectionService>();

        _serviceProvider = services.BuildServiceProvider();
    }

    [Fact]
    public async Task ScopedService_ContextPersistsAcrossComponentBoundaries()
    {
        // This test simulates the real bug scenario:
        // VotingRoom sets context → UserMenu needs to access it
        // With scoped service, they share the same instance per circuit
        
        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var roomService = scope.ServiceProvider.GetRequiredService<IRoomService>();
        var bridge = scope.ServiceProvider.GetRequiredService<IRoomContextBridge>();
        
        context.Database.EnsureCreated();

        // Create user and list
        var listId = Guid.NewGuid();
        context.MovieLists.Add(new MovieList
        {
            ListId = listId,
            Title = "Test List",
            OwnerId = "test-user",
            IsPublic = false
        });
        await context.SaveChangesAsync();

        // Simulate VotingRoom: Join room and set context
        var userId = "test-user-id";
        var roomState = await roomService.JoinRoomAsync(listId, "TestUser", userId, "conn1");
        var participantId = roomState.Participants[0].ParticipantId;
        
        bridge.SetRoomContext(listId, participantId);

        // Simulate UserMenu: Access context from different component
        var retrievedContext = bridge.GetRoomContext();
        Assert.NotNull(retrievedContext);
        Assert.Equal(listId, retrievedContext.Value.roomId);
        Assert.Equal(participantId, retrievedContext.Value.participantId);

        // Simulate UserMenu: Update display name
        var success = await bridge.UpdateDisplayNameAsync("UpdatedName");
        Assert.True(success);

        // Verify the name was actually updated - need to query fresh from database
        // because the roomService instance has cached data
        using var verifyScope = _serviceProvider.CreateScope();
        var verifyContext = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var updatedParticipant = await verifyContext.RoomParticipants
            .FirstAsync(p => p.ParticipantId == participantId);
        Assert.Equal("UpdatedName", updatedParticipant.DisplayName);
    }

    [Fact]
    public async Task DifferentScopes_MaintainSeparateContexts()
    {
        // This test verifies that different circuits (users) don't interfere
        // Each scope simulates a different circuit/user connection
        
        var listId = Guid.NewGuid();
        
        // Setup: Create list in main context
        using (var setupScope = _serviceProvider.CreateScope())
        {
            var context = setupScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            context.Database.EnsureCreated();
            context.MovieLists.Add(new MovieList
            {
                ListId = listId,
                Title = "Test List",
                OwnerId = "test-owner",
                IsPublic = false
            });
            await context.SaveChangesAsync();
        }

        Guid participant1Id = Guid.Empty;
        Guid participant2Id = Guid.Empty;

        // Circuit 1: User 1
        using (var scope1 = _serviceProvider.CreateScope())
        {
            var roomService1 = scope1.ServiceProvider.GetRequiredService<IRoomService>();
            var bridge1 = scope1.ServiceProvider.GetRequiredService<IRoomContextBridge>();
            
            var state1 = await roomService1.JoinRoomAsync(listId, "User1", "user1-id", "conn1");
            participant1Id = state1.Participants.First(p => p.DisplayName == "User1").ParticipantId;
            
            bridge1.SetRoomContext(listId, participant1Id);
            var context1 = bridge1.GetRoomContext();
            Assert.NotNull(context1);
            Assert.Equal(participant1Id, context1.Value.participantId);
        }

        // Circuit 2: User 2 (separate scope = separate circuit)
        using (var scope2 = _serviceProvider.CreateScope())
        {
            var roomService2 = scope2.ServiceProvider.GetRequiredService<IRoomService>();
            var bridge2 = scope2.ServiceProvider.GetRequiredService<IRoomContextBridge>();
            
            // User 2 should NOT see User 1's context
            var contextBefore = bridge2.GetRoomContext();
            Assert.Null(contextBefore);
            
            var state2 = await roomService2.JoinRoomAsync(listId, "User2", "user2-id", "conn2");
            participant2Id = state2.Participants.First(p => p.DisplayName == "User2").ParticipantId;
            
            bridge2.SetRoomContext(listId, participant2Id);
            var context2 = bridge2.GetRoomContext();
            Assert.NotNull(context2);
            Assert.Equal(participant2Id, context2.Value.participantId);
            Assert.NotEqual(participant1Id, context2.Value.participantId);
        }
    }

    [Fact]
    public async Task WithoutContext_UpdateFails()
    {
        // Verify that without setting context, updates fail gracefully
        
        using var scope = _serviceProvider.CreateScope();
        var bridge = scope.ServiceProvider.GetRequiredService<IRoomContextBridge>();
        
        // Try to update without setting context
        var success = await bridge.UpdateDisplayNameAsync("ShouldFail");
        Assert.False(success);
    }

    public void Dispose()
    {
        _serviceProvider?.Dispose();
    }
}
