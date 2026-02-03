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
    /// Tests for guest nickname changes and edge cases
    /// </summary>
    public class GuestNicknameChangeTests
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
        public async Task JoinRoom_WithNonexistentListId_ShouldThrowInvalidOperationException()
        {
            // Arrange
            var (context, roomService) = CreateService();
            var nonexistentListId = Guid.NewGuid();
            var guestId = $"guest_{Guid.NewGuid()}";
            var displayName = "Guest_abc123";
            var connectionId = "conn1";

            // Act & Assert
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await roomService.JoinRoomAsync(nonexistentListId, displayName, guestId, connectionId);
            });

            Assert.Contains($"List {nonexistentListId} not found", exception.Message);
            
            // Verify no orphaned participants were created
            var orphanedParticipants = await context.RoomParticipants
                .Where(p => p.RoomId == nonexistentListId)
                .CountAsync();
            Assert.Equal(0, orphanedParticipants);
        }

        [Fact]
        public async Task JoinRoom_WithInvalidListId_ShouldNotLeaveOrphanedData()
        {
            // This test verifies that when joining fails, no partial data is left in the database
            // Reproduces the foreign key constraint error scenario
            
            // Arrange
            var (context, roomService) = CreateService();
            var invalidListId = Guid.NewGuid();
            
            // Act & Assert: First attempt should throw
            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await roomService.JoinRoomAsync(invalidListId, "TestUser", "user123", "conn1");
            });

            // Verify no VotingRoom was created
            var room = await context.VotingRooms.FindAsync(invalidListId);
            Assert.Null(room);

            // Verify no RoomParticipants were created
            var participants = await context.RoomParticipants
                .Where(p => p.RoomId == invalidListId)
                .CountAsync();
            Assert.Equal(0, participants);
            
            // Second attempt should also fail cleanly (not cause foreign key error)
            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await roomService.JoinRoomAsync(invalidListId, "TestUser2", "user456", "conn2");
            });
        }

        [Fact]
        public async Task Guest_ChangingNickname_ShouldNotCreateDuplicateParticipant()
        {
            // Arrange
            var (context, roomService) = CreateService();

            // Create a valid MovieList first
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
            var originalName = "Guest_abc123";
            var connectionId1 = "conn1";

            // Act: First join with original name
            var state1 = await roomService.JoinRoomAsync(listId, originalName, guestId, connectionId1);
            var originalParticipantId = state1.Participants[0].ParticipantId;

            // Simulate nickname change in localStorage (UserMenu saves new name)
            var newName = "CoolGuestName";

            // Simulate tab close and reopen with new connection but same guestId
            var connectionId2 = "conn2";

            // Act: Rejoin with new display name but same guestId
            var state2 = await roomService.JoinRoomAsync(listId, newName, guestId, connectionId2);

            // Assert: Should find same participant by guestId, not create new one
            Assert.Single(state2.Participants);
            Assert.Equal(originalParticipantId, state2.Participants[0].ParticipantId);
            Assert.Equal(guestId, state2.Participants[0].UserId);
            
            // Verify in database
            var participantCount = await context.RoomParticipants
                .CountAsync(p => p.RoomId == listId && p.UserId == guestId);
            Assert.Equal(1, participantCount);
        }

        [Fact]
        public async Task Guest_UpdateNickname_ShouldUpdateExistingParticipant()
        {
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
            var originalName = "Guest_abc123";
            var connectionId = "conn1";

            // Act: Join with original name
            var state1 = await roomService.JoinRoomAsync(listId, originalName, guestId, connectionId);
            var participantId = state1.Participants[0].ParticipantId;

            // Manually update nickname in database (simulating UserMenu updating localStorage and participant displayName)
            var participant = await context.RoomParticipants.FindAsync(participantId);
            participant!.DisplayName = "NewNickname";
            await context.SaveChangesAsync();

            // Rejoin with updated name - should find same participant by guestId
            var state2 = await roomService.JoinRoomAsync(listId, "NewNickname", guestId, "conn2");

            // Assert: Same participant, updated name
            Assert.Single(state2.Participants);
            Assert.Equal(participantId, state2.Participants[0].ParticipantId);
            Assert.Equal("NewNickname", state2.Participants[0].DisplayName);
        }

        [Fact]
        public async Task Guest_CustomNickname_ShouldPersistAcrossRejoins()
        {
            // This test verifies that custom nicknames (not starting with "Guest_") are preserved
            // Reproduces the issue where "super guest" was being replaced with "Guest_abc123"
            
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
            var originalName = "Guest_abc123";
            var customName = "super guest"; // Custom name that doesn't start with "Guest_"

            // Act: First join with original name
            var state1 = await roomService.JoinRoomAsync(listId, originalName, guestId, "conn1");
            var participantId = state1.Participants[0].ParticipantId;

            // User changes nickname to custom name
            var participant = await context.RoomParticipants.FindAsync(participantId);
            participant!.DisplayName = customName;
            await context.SaveChangesAsync();

            // Simulate tab close/reopen: rejoin with custom name from localStorage
            var state2 = await roomService.JoinRoomAsync(listId, customName, guestId, "conn2");

            // Assert: Same participant with custom name preserved
            Assert.Single(state2.Participants);
            Assert.Equal(participantId, state2.Participants[0].ParticipantId);
            Assert.Equal(customName, state2.Participants[0].DisplayName);
            Assert.Equal(guestId, state2.Participants[0].UserId);
        }
    }
}

