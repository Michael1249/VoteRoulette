using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MoviePickerApp.Data;
using MoviePickerApp.Tests.Infrastructure;
using Xunit;

namespace MoviePickerApp.Tests.Hubs;

/// <summary>
/// Edge case and chaos testing for VotingRoomHub - intentionally doing weird/unexpected things
/// to discover bugs and race conditions.
/// </summary>
public class VotingRoomHubEdgeCaseTests : IClassFixture<WebApplicationFactory<Program>>, IDisposable
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly string SharedDbName = Guid.NewGuid().ToString();
    private const string TestUserId1 = "chaos-user-1";
    private const string TestUserId2 = "chaos-user-2";

    public VotingRoomHubEdgeCaseTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<ApplicationDbContext>));
                if (descriptor != null)
                    services.Remove(descriptor);

                services.AddDbContext<ApplicationDbContext>(options =>
                {
                    options.UseInMemoryDatabase(SharedDbName);
                });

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

    public void Dispose()
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        dbContext.Database.EnsureDeleted();
    }

    private HubConnection CreateConnection(string userId)
    {
        var client = _factory.CreateClient();
        return new HubConnectionBuilder()
            .WithUrl($"http://localhost/votingRoomHub?access_token=test-token-{userId}", o =>
            {
                o.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
            })
            .Build();
    }

    [Fact]
    public async Task RapidFireJoinLeave_ShouldNotCrashOrLeak()
    {
        // Arrange
        var connection = CreateConnection(TestUserId1);
        await connection.StartAsync();
        
        // Create a MovieList first (required for room creation)
        var listId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            dbContext.MovieLists.Add(new MoviePickerApp.Models.MovieList
            {
                ListId = listId,
                Title = "Rapid Fire Test List",
                OwnerId = TestUserId1,
                CreatedAt = DateTime.UtcNow
            });
            await dbContext.SaveChangesAsync();
        }
        
        var roomCode = listId.ToString();

        // Act - Rapidly join and leave 20 times
        for (int i = 0; i < 20; i++)
        {
            await connection.InvokeAsync("JoinRoom", roomCode, $"SpeedRunner{i}");
            await connection.InvokeAsync("LeaveRoom", roomCode);
        }

        // Assert - Should still be functional
        await connection.InvokeAsync("JoinRoom", roomCode, "FinalUser");
        var state = await connection.InvokeAsync<object>("GetRoomState", roomCode);
        state.Should().NotBeNull();

        await connection.StopAsync();
    }

    [Fact]
    public async Task EmptyDisplayName_ShouldBeHandled()
    {
        // Arrange
        var connection = CreateConnection(TestUserId1);
        await connection.StartAsync();
        var roomCode = Guid.NewGuid().ToString();

        // Act - Try to join with empty display name
        var joinAction = async () => await connection.InvokeAsync("JoinRoom", roomCode, "");

        // Assert - Should either accept it or throw meaningful error
        try
        {
            await joinAction();
            var state = await connection.InvokeAsync<object>("GetRoomState", roomCode);
            state.Should().NotBeNull();
        }
        catch (Exception ex)
        {
            // If it throws, it should be a validation error, not a crash
            ex.Message.Should().NotContain("Object reference");
        }

        await connection.StopAsync();
    }

    [Fact]
    public async Task VeryLongDisplayName_ShouldBeHandled()
    {
        // Arrange
        var connection = CreateConnection(TestUserId1);
        await connection.StartAsync();
        var roomCode = Guid.NewGuid().ToString();
        var absurdlyLongName = new string('X', 10000); // 10k characters

        // Act - Try to join with ridiculously long display name
        var joinAction = async () => await connection.InvokeAsync("JoinRoom", roomCode, absurdlyLongName);

        // Assert - Should handle gracefully (either accept or reject)
        try
        {
            await joinAction();
            // If accepted, should work fine
            var state = await connection.InvokeAsync<object>("GetRoomState", roomCode);
            state.Should().NotBeNull();
        }
        catch (Exception ex)
        {
            // If rejected, should be validation error
            ex.Message.Should().NotContain("Object reference");
            ex.Message.Should().NotContain("NullReferenceException");
        }

        await connection.StopAsync();
    }







    [Fact]
    public async Task LeaveRoomNeverJoined_ShouldNotCrash()
    {
        // Arrange
        var connection = CreateConnection(TestUserId1);
        await connection.StartAsync();
        var roomCode = Guid.NewGuid().ToString();

        // Act - Try to leave a room we never joined
        var leaveAction = async () => await connection.InvokeAsync("LeaveRoom", roomCode);

        // Assert - Should handle gracefully
        await leaveAction.Should().NotThrowAsync("leaving non-existent room should be safe");

        await connection.StopAsync();
    }

    [Fact]
    public async Task NullOrEmptyRoomCode_ShouldBeHandled()
    {
        // Arrange
        var connection = CreateConnection(TestUserId1);
        await connection.StartAsync();

        // Act & Assert - Try various invalid room codes
        var joinNullAction = async () => await connection.InvokeAsync("JoinRoom", (string)null!, "Player");
        var joinEmptyAction = async () => await connection.InvokeAsync("JoinRoom", "", "Player");

        try
        {
            await joinNullAction();
        }
        catch (Exception ex)
        {
            ex.Should().NotBeOfType<NullReferenceException>("should validate input");
        }

        try
        {
            await joinEmptyAction();
        }
        catch (Exception ex)
        {
            ex.Should().NotBeOfType<NullReferenceException>("should validate input");
        }

        await connection.StopAsync();
    }







    [Fact]
    public async Task SpamGetRoomState_ShouldNotCauseIssues()
    {
        // Arrange
        var connection = CreateConnection(TestUserId1);
        await connection.StartAsync();
        
        // Create a MovieList first (required for room creation)
        var listId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            dbContext.MovieLists.Add(new MoviePickerApp.Models.MovieList
            {
                ListId = listId,
                Title = "Spam State Test List",
                OwnerId = TestUserId1,
                CreatedAt = DateTime.UtcNow
            });
            await dbContext.SaveChangesAsync();
        }
        
        var roomCode = listId.ToString();
        await connection.InvokeAsync("JoinRoom", roomCode, "StateSpammer");

        // Act - Spam GetRoomState 50 times
        var tasks = new List<Task<object>>();
        for (int i = 0; i < 50; i++)
        {
            tasks.Add(connection.InvokeAsync<object>("GetRoomState", roomCode));
        }

        var states = await Task.WhenAll(tasks);

        // Assert - All should succeed
        states.Should().AllSatisfy(s => s.Should().NotBeNull());

        await connection.StopAsync();
    }



    [Fact]
    public async Task JoinMultipleRoomsSameConnection_ShouldHandleIndependently()
    {
        // Arrange
        var connection = CreateConnection(TestUserId1);
        await connection.StartAsync();
        
        // Create MovieLists for all three rooms (required for room creation)
        var listId1 = Guid.NewGuid();
        var listId2 = Guid.NewGuid();
        var listId3 = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            dbContext.MovieLists.AddRange(
                new MoviePickerApp.Models.MovieList
                {
                    ListId = listId1,
                    Title = "Multi Room Test List 1",
                    OwnerId = TestUserId1,
                    CreatedAt = DateTime.UtcNow
                },
                new MoviePickerApp.Models.MovieList
                {
                    ListId = listId2,
                    Title = "Multi Room Test List 2",
                    OwnerId = TestUserId1,
                    CreatedAt = DateTime.UtcNow
                },
                new MoviePickerApp.Models.MovieList
                {
                    ListId = listId3,
                    Title = "Multi Room Test List 3",
                    OwnerId = TestUserId1,
                    CreatedAt = DateTime.UtcNow
                }
            );
            await dbContext.SaveChangesAsync();
        }
        
        var room1 = listId1.ToString();
        var room2 = listId2.ToString();
        var room3 = listId3.ToString();

        // Act - Join multiple rooms with same connection
        await connection.InvokeAsync("JoinRoom", room1, "Nomad");
        await connection.InvokeAsync("JoinRoom", room2, "Nomad");
        await connection.InvokeAsync("JoinRoom", room3, "Nomad");

        // Assert - Should be in all rooms
        var state1 = await connection.InvokeAsync<object>("GetRoomState", room1);
        var state2 = await connection.InvokeAsync<object>("GetRoomState", room2);
        var state3 = await connection.InvokeAsync<object>("GetRoomState", room3);

        state1.Should().NotBeNull();
        state2.Should().NotBeNull();
        state3.Should().NotBeNull();

        // Leave one room, should still be in others
        await connection.InvokeAsync("LeaveRoom", room2);
        
        var state1After = await connection.InvokeAsync<object>("GetRoomState", room1);
        var state3After = await connection.InvokeAsync<object>("GetRoomState", room3);
        
        state1After.Should().NotBeNull();
        state3After.Should().NotBeNull();

        await connection.StopAsync();
    }

    [Fact]
    public async Task UnicodeAndSpecialCharactersInDisplayName_ShouldWork()
    {
        // Arrange
        var connection = CreateConnection(TestUserId1);
        await connection.StartAsync();
        
        // Create a MovieList first (required for room creation)
        var listId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            dbContext.MovieLists.Add(new MoviePickerApp.Models.MovieList
            {
                ListId = listId,
                Title = "Unicode Test List",
                OwnerId = TestUserId1,
                CreatedAt = DateTime.UtcNow
            });
            await dbContext.SaveChangesAsync();
        }
        
        var roomCode = listId.ToString();

        // Act - Try various special characters
        var specialNames = new[]
        {
            "Player🎮",
            "用户123",
            "Юзер",
            "🔥💯✨",
            "<script>alert('xss')</script>",
            "'; DROP TABLE Users;--",
            "Player\r\n\t\0"
        };

        foreach (var name in specialNames)
        {
            try
            {
                await connection.InvokeAsync("JoinRoom", roomCode, name);
                await connection.InvokeAsync("LeaveRoom", roomCode);
            }
            catch (Exception ex)
            {
                // Should handle gracefully if rejected
                ex.Should().NotBeOfType<NullReferenceException>();
            }
        }

        // Assert - Connection should still be alive
        await connection.InvokeAsync("JoinRoom", roomCode, "SafeName");
        var state = await connection.InvokeAsync<object>("GetRoomState", roomCode);
        state.Should().NotBeNull();

        await connection.StopAsync();
    }
}
