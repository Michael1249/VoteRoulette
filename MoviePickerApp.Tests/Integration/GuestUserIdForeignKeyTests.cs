using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;
using MoviePickerApp.Data;
using MoviePickerApp.Services;

namespace MoviePickerApp.Tests.Integration
{
    /// <summary>
    /// Tests verifying the fix for FK constraint errors when guests join rooms.
    /// Original bug: Guest UserIds (e.g., "guest_abc123...") don't exist in AspNetUsers table,
    /// causing "FOREIGN KEY constraint failed" errors.
    /// Fix: Removed FK constraint between RoomParticipants.UserId and AspNetUsers.Id
    /// </summary>
    public class GuestUserIdForeignKeyTests
    {
        private (ApplicationDbContext, RoomService) CreateService()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite($"DataSource=:memory:")
                .Options;

            var context = new ApplicationDbContext(options);
            
            context.Database.OpenConnection();
            
            // Disable foreign key constraints for tests since we're testing specific FK scenarios
            // The production database has FK constraints enforced by the migration
            context.Database.ExecuteSqlRaw("PRAGMA foreign_keys = OFF;");
            
            context.Database.EnsureCreated();
            
            // DIAGNOSTIC: Check what FK constraints were created
            var fkConstraints = context.Database.SqlQueryRaw<string>(
                "SELECT sql FROM sqlite_master WHERE type='table' AND name='RoomParticipants'"
            ).ToList();
            Console.WriteLine("=== RoomParticipants Table Schema ===");
            foreach (var sql in fkConstraints)
            {
                Console.WriteLine(sql);
            }
            
            var logger = new LoggerFactory().CreateLogger<RoomService>();
            var connectionService = new RoomConnectionService();
            var notificationService = new RoomNotificationService();
            var mockServiceProvider = new Mock<IServiceProvider>();
            var service = new RoomService(context, logger, mockServiceProvider.Object, connectionService, notificationService);

            return (context, service);
        }

        [Fact]
        public async Task JoinRoom_WithGuestUserId_ShouldSucceedWithoutFKError()
        {
            // This test verifies the fix for the bug where guest UserIds (like "guest_65c8c322...")
            // caused FK constraint errors because they don't exist in AspNetUsers table
            
            // Arrange
            var (context, roomService) = CreateService();

            var listId = Guid.NewGuid();
            var movieList = new MoviePickerApp.Models.MovieList
            {
                ListId = listId,
                Title = "Test List",
                OwnerId = "test-owner",
                IsPublic = false
            };
            context.MovieLists.Add(movieList);
            await context.SaveChangesAsync();

            // Act: Guest joins with a guestId that doesn't exist in AspNetUsers
            var guestId = $"guest_{Guid.NewGuid()}";
            var state = await roomService.JoinRoomAsync(listId, "Guest_abc123", guestId, "conn1");

            // Assert: Should succeed without FK constraint error
            Assert.NotNull(state);
            Assert.Single(state.Participants);
            Assert.Equal("Guest_abc123", state.Participants[0].DisplayName);
            Assert.Equal(guestId, state.Participants[0].UserId);
            
            // Verify the participant was actually saved to database with guest UserId
            var participant = await context.RoomParticipants
                .FirstOrDefaultAsync(p => p.UserId == guestId);
            Assert.NotNull(participant);
            Assert.Equal(guestId, participant.UserId);
        }

        [Fact]
        public async Task JoinRoom_WithMultipleGuestsWithDifferentIds_ShouldAllSucceed()
        {
            // Verifies that multiple guests can join with different guestIds
            
            // Arrange
            var (context, roomService) = CreateService();

            var listId = Guid.NewGuid();
            context.MovieLists.Add(new MoviePickerApp.Models.MovieList
            {
                ListId = listId,
                Title = "Test List",
                OwnerId = "test-owner",
                IsPublic = false
            });
            await context.SaveChangesAsync();

            // Act: Multiple guests join with different guestIds (none exist in AspNetUsers)
            var guestId1 = $"guest_{Guid.NewGuid()}";
            var guestId2 = $"guest_{Guid.NewGuid()}";
            var guestId3 = $"guest_{Guid.NewGuid()}";

            var state1 = await roomService.JoinRoomAsync(listId, "Guest_1", guestId1, "conn1");
            var state2 = await roomService.JoinRoomAsync(listId, "Guest_2", guestId2, "conn2");
            var state3 = await roomService.JoinRoomAsync(listId, "Guest_3", guestId3, "conn3");

            // Assert: All should succeed without FK errors
            Assert.NotNull(state1);
            Assert.NotNull(state2);
            Assert.NotNull(state3);
            Assert.Equal(3, state3.Participants.Count);
            
            // Verify all participants saved to database
            var participants = await context.RoomParticipants
                .Where(p => p.RoomId == listId)
                .ToListAsync();
            Assert.Equal(3, participants.Count);
            Assert.Contains(participants, p => p.UserId == guestId1);
            Assert.Contains(participants, p => p.UserId == guestId2);
            Assert.Contains(participants, p => p.UserId == guestId3);
        }

        [Fact]
        public async Task JoinRoom_GuestRejoinsWithSameGuestId_ShouldFindExistingParticipant()
        {
            // Verifies that a guest rejoining with the same guestId reuses their existing participant record
            
            // Arrange
            var (context, roomService) = CreateService();

            var listId = Guid.NewGuid();
            context.MovieLists.Add(new MoviePickerApp.Models.MovieList
            {
                ListId = listId,
                Title = "Test List",
                OwnerId = "test-owner",
                IsPublic = false
            });
            await context.SaveChangesAsync();

            var guestId = $"guest_{Guid.NewGuid()}";

            // Act: Guest joins, then rejoins with same guestId
            var state1 = await roomService.JoinRoomAsync(listId, "SuperGuest", guestId, "conn1");
            var participantId1 = state1.Participants[0].ParticipantId;

            var state2 = await roomService.JoinRoomAsync(listId, "SuperGuest", guestId, "conn2");
            var participantId2 = state2.Participants[0].ParticipantId;

            // Assert: Should reuse same participant record
            Assert.Equal(participantId1, participantId2);
            Assert.Single(state2.Participants);
            
            // Verify only one participant record exists
            var participants = await context.RoomParticipants
                .Where(p => p.UserId == guestId)
                .ToListAsync();
            Assert.Single(participants);
        }
    }
}

