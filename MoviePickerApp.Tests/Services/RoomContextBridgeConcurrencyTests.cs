using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;
using MoviePickerApp.Data;
using MoviePickerApp.Models;
using MoviePickerApp.Services;

namespace MoviePickerApp.Tests.Services;

/// <summary>
/// Tests for RoomContextBridge concurrency and multi-user scenarios.
/// With scoped services, each circuit (user connection) gets its own instance.
/// These tests verify that separate scopes maintain proper isolation.
/// </summary>
public class RoomContextBridgeConcurrencyTests : IDisposable
{
    private readonly ServiceProvider _serviceProvider;
    private readonly string _dbName;

    public RoomContextBridgeConcurrencyTests()
    {
        _dbName = $"TestDb_{Guid.NewGuid()}";
        var services = new ServiceCollection();

        // Add in-memory database with shared name across all scopes
        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseInMemoryDatabase(_dbName));

        // Add services as scoped (like in real app)
        services.AddScoped<IRoomService, RoomService>();
        services.AddScoped<IRoomContextBridge, RoomContextBridge>();
        services.AddSingleton<IRoomNotificationService, RoomNotificationService>();
        services.AddSingleton<IRoomConnectionService, RoomConnectionService>();
        services.AddLogging(builder => builder.AddConsole());

        _serviceProvider = services.BuildServiceProvider();
    }

    [Fact]
    public async Task TwoUsersInSameRoom_SeparateScopes_EachUpdatesOwnName()
    {
        // This test verifies the fix for the original bug:
        // Two users in the same room should maintain separate contexts
        // With scoped services, each user (scope) has their own bridge instance

        var listId = Guid.NewGuid();

        // Setup: Create list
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

        // Simulate two users on different circuits (separate scopes)
        // Use sequential execution to avoid in-memory database duplicate key issues
        using (var scope1 = _serviceProvider.CreateScope())
        {
            var roomService = scope1.ServiceProvider.GetRequiredService<IRoomService>();
            var bridge = scope1.ServiceProvider.GetRequiredService<IRoomContextBridge>();
            
            var state = await roomService.JoinRoomAsync(listId, "User1", "user1-id", "conn1");
            participant1Id = state.Participants.First(p => p.DisplayName == "User1").ParticipantId;
            
            bridge.SetRoomContext(listId, participant1Id);
            await bridge.UpdateDisplayNameAsync("UpdatedUser1");
        }

        using (var scope2 = _serviceProvider.CreateScope())
        {
            var roomService = scope2.ServiceProvider.GetRequiredService<IRoomService>();
            var bridge = scope2.ServiceProvider.GetRequiredService<IRoomContextBridge>();
            
            var state = await roomService.JoinRoomAsync(listId, "User2", "user2-id", "conn2");
            participant2Id = state.Participants.First(p => p.DisplayName == "User2").ParticipantId;
            
            bridge.SetRoomContext(listId, participant2Id);
            await bridge.UpdateDisplayNameAsync("UpdatedUser2");
        }

        // Verify both names were updated correctly
        using (var verifyScope = _serviceProvider.CreateScope())
        {
            var roomService = verifyScope.ServiceProvider.GetRequiredService<IRoomService>();
            var finalState = await roomService.GetRoomStateAsync(listId);
            
            var p1 = finalState.Participants.First(p => p.ParticipantId == participant1Id);
            var p2 = finalState.Participants.First(p => p.ParticipantId == participant2Id);
            
            Assert.Equal("UpdatedUser1", p1.DisplayName);
            Assert.Equal("UpdatedUser2", p2.DisplayName);
        }
    }

    [Fact]
    public async Task SeparateScopes_NoContextLeakage()
    {
        // Verify that User 2 cannot accidentally use User 1's context
        // Each scope gets its own bridge instance

        var listId = Guid.NewGuid();

        // Setup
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

        // User 1: Set context in their scope
        Guid participant1Id;
        using (var scope1 = _serviceProvider.CreateScope())
        {
            var roomService1 = scope1.ServiceProvider.GetRequiredService<IRoomService>();
            var bridge1 = scope1.ServiceProvider.GetRequiredService<IRoomContextBridge>();
            
            var state1 = await roomService1.JoinRoomAsync(listId, "User1", "user1-id", "conn1");
            participant1Id = state1.Participants[0].ParticipantId;
            
            bridge1.SetRoomContext(listId, participant1Id);
            var context1 = bridge1.GetRoomContext();
            Assert.NotNull(context1);
        }

        // User 2: Should NOT see User 1's context
        using (var scope2 = _serviceProvider.CreateScope())
        {
            var roomService2 = scope2.ServiceProvider.GetRequiredService<IRoomService>();
            var bridge2 = scope2.ServiceProvider.GetRequiredService<IRoomContextBridge>();
            
            var state2 = await roomService2.JoinRoomAsync(listId, "User2", "user2-id", "conn2");
            var participant2Id = state2.Participants.First(p => p.UserId == "user2-id").ParticipantId;
            
            // User 2 tries to update WITHOUT setting context
            var success = await bridge2.UpdateDisplayNameAsync("HackedName");
            
            // Should fail because no context is set in THIS scope
            Assert.False(success);
            
            // Verify User 1's name was NOT changed
            var finalState = await roomService2.GetRoomStateAsync(listId);
            var participant1 = finalState.Participants.First(p => p.ParticipantId == participant1Id);
            Assert.Equal("User1", participant1.DisplayName);
        }
    }

    [Fact]
    public async Task ClearContext_OnlyAffectsCurrentScope()
    {
        // Verify that clearing context in one scope doesn't affect other scopes

        var listId = Guid.NewGuid();

        // Setup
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

        // Simulate two users with separate scopes - sequential execution to avoid DB conflicts
        // User 1: Join, set context, then clear
        using (var scope1 = _serviceProvider.CreateScope())
        {
            var roomService = scope1.ServiceProvider.GetRequiredService<IRoomService>();
            var bridge = scope1.ServiceProvider.GetRequiredService<IRoomContextBridge>();
            
            var state = await roomService.JoinRoomAsync(listId, "User1", "user1-id", "conn1");
            var participantId = state.Participants[0].ParticipantId;
            
            bridge.SetRoomContext(listId, participantId);
            bridge.ClearRoomContext();
            
            var context = bridge.GetRoomContext();
            Assert.Null(context);
        }

        // User 2: Join, set context, verify context persists (independent of User 1's clear)
        using (var scope2 = _serviceProvider.CreateScope())
        {
            var roomService = scope2.ServiceProvider.GetRequiredService<IRoomService>();
            var bridge = scope2.ServiceProvider.GetRequiredService<IRoomContextBridge>();
            
            var state = await roomService.JoinRoomAsync(listId, "User2", "user2-id", "conn2");
            var participantId = state.Participants.First(p => p.UserId == "user2-id").ParticipantId;
            
            bridge.SetRoomContext(listId, participantId);
            
            // User 2's context should exist - not affected by User 1 clearing in different scope
            var context = bridge.GetRoomContext();
            Assert.NotNull(context);
            Assert.Equal(participantId, context.Value.participantId);
        }
    }

    public void Dispose()
    {
        _serviceProvider?.Dispose();
    }
}
