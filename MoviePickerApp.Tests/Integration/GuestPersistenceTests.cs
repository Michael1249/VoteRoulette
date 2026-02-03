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

namespace MoviePickerApp.Tests.Integration
{
    /// <summary>
    /// Integration tests verifying guest identity persistence across sessions.
    /// These tests simulate the browser localStorage behavior by maintaining guestId across "sessions".
    /// </summary>
    public class GuestPersistenceTests
    {
        private (ApplicationDbContext, RoomService) CreateService()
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

            return (context, service);
        }

        [Fact]
        public async Task Guest_WithSameGuestId_RejoinsWithSameParticipantId()
        {
            // Arrange: Create context and services
            var (context, roomService) = CreateService();

            // Create a MovieList (required for room to exist)
            var listId = Guid.NewGuid();
            context.MovieLists.Add(new MovieList
            {
                ListId = listId,
                Title = "Test List",
                OwnerId = "test-owner",
                IsPublic = false
            });
            await context.SaveChangesAsync();

            // Simulate first session: Guest joins with generated guestId
            string guestId = $"guest_{Guid.NewGuid().ToString()[..6]}"; // Persistent guest ID (stored in localStorage)
            string displayName = "Guest_abc123"; // Initial display name
            string connectionId1 = "conn_session1";

            // Act: First join - guest gets a participant record
            var state1 = await roomService.JoinRoomAsync(listId, displayName, guestId, connectionId1);
            var firstParticipantId = state1.Participants.First(p => p.UserId == guestId).ParticipantId;

            // Guest changes their nickname (displayName changes, guestId stays same)
            string newDisplayName = "Bob";
            // Update participant displayName (simulating UpdateNicknameAsync)
            var participant = context.RoomParticipants.First(p => p.ParticipantId == firstParticipantId);
            participant.DisplayName = newDisplayName;
            await context.SaveChangesAsync();

            // Simulate guest closing tab and reopening (new connection, but same guestId from localStorage)
            string connectionId2 = "conn_session2";

            // Act: Second join - should find existing participant by guestId
            var state2 = await roomService.JoinRoomAsync(listId, newDisplayName, guestId, connectionId2);

            // Assert: Same participant ID returned (not a new one)
            var rejoinedParticipant = state2.Participants.First(p => p.UserId == guestId);
            Assert.Equal(firstParticipantId, rejoinedParticipant.ParticipantId);
            Assert.Equal(guestId, rejoinedParticipant.UserId);
            Assert.Equal(newDisplayName, rejoinedParticipant.DisplayName);
        }

        [Fact]
        public async Task Guest_WithChangedNickname_PreservesVoteCount()
        {
            // Arrange
            var (context, roomService) = CreateService();

            var listId = Guid.NewGuid();
            context.MovieLists.Add(new MovieList
            {
                ListId = listId,
                Title = "Test List",
                OwnerId = "test-owner",
                IsPublic = false
            });
            await context.SaveChangesAsync();

            // Simulate guest joining with persistent guestId
            string guestId = $"guest_{Guid.NewGuid().ToString()[..6]}";
            string displayName1 = "Guest_abc123";
            string connectionId = "conn1";

            var state1 = await roomService.JoinRoomAsync(listId, displayName1, guestId, connectionId);
            var participantId = state1.Participants.First(p => p.UserId == guestId).ParticipantId;

            // Guest uses veto points (reduce from default)
            var participant = context.RoomParticipants.First(p => p.ParticipantId == participantId);
            int originalVetoPoints = participant.VetoPointsRemaining;
            participant.VetoPointsRemaining = originalVetoPoints - 3; // Used 3 veto points
            await context.SaveChangesAsync();

            // Guest changes nickname
            participant.DisplayName = "SuperCoolGuest";
            await context.SaveChangesAsync();

            // Simulate tab close and reopen with new connection
            string connectionId2 = "conn2";

            // Act: Rejoin with changed displayName but same guestId
            var state2 = await roomService.JoinRoomAsync(listId, "SuperCoolGuest", guestId, connectionId2);

            // Assert: Vote count preserved
            var rejoinedParticipant = state2.Participants.First(p => p.UserId == guestId);
            Assert.Equal(participantId, rejoinedParticipant.ParticipantId);
            Assert.Equal(originalVetoPoints - 3, rejoinedParticipant.VetoPointsRemaining);
        }

        [Fact]
        public async Task Guest_WithoutGuestId_CreatesNewParticipant()
        {
            // Arrange: Simulates incognito mode or first visit (no localStorage)
            var (context, roomService) = CreateService();

            var listId = Guid.NewGuid();
            context.MovieLists.Add(new MovieList
            {
                ListId = listId,
                Title = "Test List",
                OwnerId = "test-owner",
                IsPublic = false
            });
            await context.SaveChangesAsync();

            // Act: Join without guestId (userId = null)
            string displayName = "Guest_xyz789";
            string connectionId = "conn1";
            var state = await roomService.JoinRoomAsync(listId, displayName, null, connectionId);

            // Assert: New participant created with null UserId
            var participant = state.Participants.First(p => p.DisplayName == displayName);
            Assert.Null(participant.UserId);
            Assert.Equal(displayName, participant.DisplayName);
        }

        [Fact]
        public async Task Guest_DifferentRooms_MaintainsSeparateParticipantRecords()
        {
            // Arrange
            var (context, roomService) = CreateService();

            // Create two MovieLists (rooms)
            var list1 = new MovieList { ListId = Guid.NewGuid(), Title = "List 1", OwnerId = "owner1", IsPublic = false };
            var list2 = new MovieList { ListId = Guid.NewGuid(), Title = "List 2", OwnerId = "owner2", IsPublic = false };
            context.MovieLists.AddRange(list1, list2);
            await context.SaveChangesAsync();

            // Guest has persistent guestId across both rooms
            string guestId = $"guest_{Guid.NewGuid().ToString()[..6]}";
            string displayName = "Guest_abc123";

            // Act: Join both rooms with same guestId
            var state1 = await roomService.JoinRoomAsync(list1.ListId, displayName, guestId, "conn1");
            var state2 = await roomService.JoinRoomAsync(list2.ListId, displayName, guestId, "conn2");

            // Assert: Different participant records in each room
            var participant1 = state1.Participants.First(p => p.UserId == guestId);
            var participant2 = state2.Participants.First(p => p.UserId == guestId);
            Assert.NotEqual(participant1.ParticipantId, participant2.ParticipantId);
            Assert.Equal(guestId, participant1.UserId);
            Assert.Equal(guestId, participant2.UserId);
        }
    }
}

