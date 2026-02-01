using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using MoviePickerApp.Data;
using MoviePickerApp.Models;
using MoviePickerApp.Services;

namespace MoviePickerApp.Tests.Services;

public class DisplayNameServiceTests : IDisposable
{
    private readonly ApplicationDbContext _context;
    private readonly DisplayNameService _service;
    private readonly Mock<ILogger<DisplayNameService>> _loggerMock;

    public DisplayNameServiceTests()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: $"DisplayNameTestDb_{Guid.NewGuid()}")
            .Options;

        _context = new ApplicationDbContext(options);
        _loggerMock = new Mock<ILogger<DisplayNameService>>();
        _service = new DisplayNameService(_context, _loggerMock.Object);
    }

    public void Dispose()
    {
        _context.Database.EnsureDeleted();
        _context.Dispose();
    }

    [Fact]
    public async Task GenerateUniqueGuestNameAsync_ReturnsUniqueName()
    {
        // Act
        var name = await _service.GenerateUniqueGuestNameAsync();

        // Assert
        Assert.NotNull(name);
        Assert.StartsWith("Guest_", name);
    }

    [Fact]
    public async Task GenerateUniqueGuestNameAsync_GeneratesDifferentNames()
    {
        // Act
        var name1 = await _service.GenerateUniqueGuestNameAsync();
        var name2 = await _service.GenerateUniqueGuestNameAsync();

        // Assert - names should be different (with high probability)
        // Note: There's a tiny chance they could be the same, but very unlikely
        Assert.NotEqual(name1, name2);
    }

    [Fact]
    public async Task IsNameAvailableAsync_EmptyDatabase_ReturnsTrue()
    {
        // Act
        var result = await _service.IsNameAvailableAsync("TestName");

        // Assert
        Assert.True(result);
    }

    [Fact]
    public async Task IsNameAvailableAsync_NameExistsInUsers_ReturnsFalse()
    {
        // Arrange
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            DisplayName = "TakenName",
            UserName = "test@example.com",
            Email = "test@example.com"
        };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        // Act
        var result = await _service.IsNameAvailableAsync("TakenName");

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task IsNameAvailableAsync_CaseInsensitive()
    {
        // Arrange
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            DisplayName = "TestName",
            UserName = "test@example.com",
            Email = "test@example.com"
        };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        // Act - check lowercase version
        var result = await _service.IsNameAvailableAsync("testname");

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task IsNameAvailableAsync_NameExistsInActiveGuests_ReturnsFalse()
    {
        // Arrange
        var session = new GuestSession
        {
            SessionId = Guid.NewGuid(),
            DisplayName = "ActiveVisitor",
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(24),
            LastActivityAt = DateTime.UtcNow
        };
        _context.GuestSessions.Add(session);
        await _context.SaveChangesAsync();

        // Act
        var result = await _service.IsNameAvailableAsync("ActiveVisitor");

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task IsNameAvailableAsync_NameExistsInExpiredGuests_ReturnsTrue()
    {
        // Arrange - expired session
        var session = new GuestSession
        {
            SessionId = Guid.NewGuid(),
            DisplayName = "ExpiredName",
            CreatedAt = DateTime.UtcNow.AddHours(-25),
            ExpiresAt = DateTime.UtcNow.AddHours(-1), // Expired 1 hour ago
            LastActivityAt = DateTime.UtcNow.AddHours(-2)
        };
        _context.GuestSessions.Add(session);
        await _context.SaveChangesAsync();

        // Act
        var result = await _service.IsNameAvailableAsync("ExpiredName");

        // Assert
        Assert.True(result);
    }

    [Fact]
    public async Task ValidateDisplayNameAsync_EmptyName_ReturnsFalse()
    {
        // Act
        var (isValid, error) = await _service.ValidateDisplayNameAsync("");

        // Assert
        Assert.False(isValid);
        Assert.Equal("Display name cannot be empty", error);
    }

    [Fact]
    public async Task ValidateDisplayNameAsync_TooShort_ReturnsFalse()
    {
        // Act
        var (isValid, error) = await _service.ValidateDisplayNameAsync("ab");

        // Assert
        Assert.False(isValid);
        Assert.Contains("at least 3", error);
    }

    [Fact]
    public async Task ValidateDisplayNameAsync_TooLong_ReturnsFalse()
    {
        // Arrange
        var longName = new string('a', 51); // 51 characters

        // Act
        var (isValid, error) = await _service.ValidateDisplayNameAsync(longName);

        // Assert
        Assert.False(isValid);
        Assert.Contains("cannot exceed 50", error);
    }

    [Fact]
    public async Task ValidateDisplayNameAsync_InvalidCharacters_ReturnsFalse()
    {
        // Act
        var (isValid, error) = await _service.ValidateDisplayNameAsync("Invalid@Name");

        // Assert
        Assert.False(isValid);
        Assert.Contains("letters, numbers, underscores, and spaces", error);
    }

    [Fact]
    public async Task ValidateDisplayNameAsync_ReservedPrefix_ReturnsFalse()
    {
        // Act
        var (isValid, error) = await _service.ValidateDisplayNameAsync("admin_user");

        // Assert
        Assert.False(isValid);
        Assert.Contains("cannot start with 'admin'", error);
    }

    [Fact]
    public async Task ValidateDisplayNameAsync_NameTaken_ReturnsFalse()
    {
        // Arrange
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            DisplayName = "TakenName",
            UserName = "test@example.com",
            Email = "test@example.com"
        };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        // Act
        var (isValid, error) = await _service.ValidateDisplayNameAsync("TakenName");

        // Assert
        Assert.False(isValid);
        Assert.Contains("already taken", error);
    }

    [Fact]
    public async Task ValidateDisplayNameAsync_ValidName_ReturnsTrue()
    {
        // Act
        var (isValid, error) = await _service.ValidateDisplayNameAsync("ValidName123");

        // Assert
        Assert.True(isValid);
        Assert.Null(error);
    }

    [Fact]
    public async Task AssignNameToUserAsync_ValidName_AssignsSuccessfully()
    {
        // Arrange
        var userId = Guid.NewGuid().ToString();
        var user = new ApplicationUser
        {
            Id = userId,
            DisplayName = "OldName",
            UserName = "test@example.com",
            Email = "test@example.com"
        };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        // Act
        var result = await _service.AssignNameToUserAsync(userId, "NewName");

        // Assert
        Assert.Equal("NewName", result);
        var updatedUser = await _context.Users.FindAsync(userId);
        Assert.Equal("NewName", updatedUser!.DisplayName);
    }

    [Fact]
    public async Task AssignNameToUserAsync_InvalidName_ThrowsException()
    {
        // Arrange
        var userId = Guid.NewGuid().ToString();
        var user = new ApplicationUser
        {
            Id = userId,
            DisplayName = "OldName",
            UserName = "test@example.com",
            Email = "test@example.com"
        };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.AssignNameToUserAsync(userId, "admin_invalid"));
    }

    [Fact]
    public async Task AssignNameToGuestAsync_CreatesNewSession()
    {
        // Arrange
        var sessionId = Guid.NewGuid();

        // Act
        var result = await _service.AssignNameToGuestAsync(sessionId, "Visitor123");

        // Assert
        Assert.Equal("Visitor123", result);
        var session = await _context.GuestSessions.FindAsync(sessionId);
        Assert.NotNull(session);
        Assert.Equal("Visitor123", session.DisplayName);
        Assert.True(session.ExpiresAt > DateTime.UtcNow.AddHours(23)); // 24 hour expiry
    }

    [Fact]
    public async Task AssignNameToGuestAsync_UpdatesExistingSession()
    {
        // Arrange
        var sessionId = Guid.NewGuid();
        var session = new GuestSession
        {
            SessionId = sessionId,
            DisplayName = "OldVisitor",
            CreatedAt = DateTime.UtcNow.AddHours(-1),
            ExpiresAt = DateTime.UtcNow.AddHours(23),
            LastActivityAt = DateTime.UtcNow.AddHours(-1)
        };
        _context.GuestSessions.Add(session);
        await _context.SaveChangesAsync();

        var oldActivityTime = session.LastActivityAt;
        await Task.Delay(10); // Ensure time difference

        // Act
        var result = await _service.AssignNameToGuestAsync(sessionId, "NewVisitor");

        // Assert
        Assert.Equal("NewVisitor", result);
        var updatedSession = await _context.GuestSessions.FindAsync(sessionId);
        Assert.NotNull(updatedSession);
        Assert.Equal("NewVisitor", updatedSession.DisplayName);
        Assert.True(updatedSession.LastActivityAt > oldActivityTime);
    }

    [Fact]
    public async Task GetUserDisplayNameAsync_UserExists_ReturnsName()
    {
        // Arrange
        var userId = Guid.NewGuid().ToString();
        var user = new ApplicationUser
        {
            Id = userId,
            DisplayName = "TestName",
            UserName = "test@example.com",
            Email = "test@example.com"
        };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        // Act
        var result = await _service.GetUserDisplayNameAsync(userId);

        // Assert
        Assert.Equal("TestName", result);
    }

    [Fact]
    public async Task GetUserDisplayNameAsync_UserNotFound_ReturnsNull()
    {
        // Act
        var result = await _service.GetUserDisplayNameAsync(Guid.NewGuid().ToString());

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task GetGuestDisplayNameAsync_ActiveSession_ReturnsName()
    {
        // Arrange
        var sessionId = Guid.NewGuid();
        var session = new GuestSession
        {
            SessionId = sessionId,
            DisplayName = "ActiveVisitor",
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(24),
            LastActivityAt = DateTime.UtcNow
        };
        _context.GuestSessions.Add(session);
        await _context.SaveChangesAsync();

        // Act
        var result = await _service.GetGuestDisplayNameAsync(sessionId);

        // Assert
        Assert.Equal("ActiveVisitor", result);
    }

    [Fact]
    public async Task GetGuestDisplayNameAsync_ExpiredSession_ReturnsNull()
    {
        // Arrange
        var sessionId = Guid.NewGuid();
        var session = new GuestSession
        {
            SessionId = sessionId,
            DisplayName = "ExpiredName",
            CreatedAt = DateTime.UtcNow.AddHours(-25),
            ExpiresAt = DateTime.UtcNow.AddHours(-1), // Expired
            LastActivityAt = DateTime.UtcNow.AddHours(-2)
        };
        _context.GuestSessions.Add(session);
        await _context.SaveChangesAsync();

        // Act
        var result = await _service.GetGuestDisplayNameAsync(sessionId);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task CleanupExpiredGuestNamesAsync_RemovesExpiredSessions()
    {
        // Arrange
        var activeSession = new GuestSession
        {
            SessionId = Guid.NewGuid(),
            DisplayName = "ActiveVisitor",
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(24),
            LastActivityAt = DateTime.UtcNow
        };
        
        var expiredSession1 = new GuestSession
        {
            SessionId = Guid.NewGuid(),
            DisplayName = "ExpiredVisitor1",
            CreatedAt = DateTime.UtcNow.AddHours(-25),
            ExpiresAt = DateTime.UtcNow.AddHours(-1),
            LastActivityAt = DateTime.UtcNow.AddHours(-2)
        };
        
        var expiredSession2 = new GuestSession
        {
            SessionId = Guid.NewGuid(),
            DisplayName = "ExpiredVisitor2",
            CreatedAt = DateTime.UtcNow.AddDays(-2),
            ExpiresAt = DateTime.UtcNow.AddDays(-1),
            LastActivityAt = DateTime.UtcNow.AddDays(-1)
        };

        _context.GuestSessions.AddRange(activeSession, expiredSession1, expiredSession2);
        await _context.SaveChangesAsync();

        // Act
        await _service.CleanupExpiredGuestNamesAsync();

        // Assert
        var remainingSessions = await _context.GuestSessions.ToListAsync();
        Assert.Single(remainingSessions);
        Assert.Equal("ActiveVisitor", remainingSessions[0].DisplayName);
    }

    [Fact]
    public async Task CleanupExpiredGuestNamesAsync_NoExpiredSessions_NoError()
    {
        // Arrange
        var activeSession = new GuestSession
        {
            SessionId = Guid.NewGuid(),
            DisplayName = "ActiveVisitor",
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(24),
            LastActivityAt = DateTime.UtcNow
        };
        _context.GuestSessions.Add(activeSession);
        await _context.SaveChangesAsync();

        // Act
        await _service.CleanupExpiredGuestNamesAsync();

        // Assert
        var sessions = await _context.GuestSessions.ToListAsync();
        Assert.Single(sessions);
    }

    [Fact]
    public async Task ChangeUserDisplayNameAsync_CallsAssignNameToUserAsync()
    {
        // Arrange
        var userId = Guid.NewGuid().ToString();
        var user = new ApplicationUser
        {
            Id = userId,
            DisplayName = "OldName",
            UserName = "test@example.com",
            Email = "test@example.com"
        };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        // Act
        var result = await _service.ChangeUserDisplayNameAsync(userId, "NewName");

        // Assert
        Assert.Equal("NewName", result);
        var updatedUser = await _context.Users.FindAsync(userId);
        Assert.Equal("NewName", updatedUser!.DisplayName);
    }

    [Fact]
    public async Task ValidateDisplayNameAsync_AllReservedPrefixes_Blocked()
    {
        // Arrange
        var reservedPrefixes = new[] { "guest", "admin", "system", "moderator", "bot" };

        foreach (var prefix in reservedPrefixes)
        {
            // Act - test lowercase
            var (isValid1, error1) = await _service.ValidateDisplayNameAsync($"{prefix}_user");
            
            // Act - test uppercase (should also be blocked due to case-insensitive check)
            var (isValid2, error2) = await _service.ValidateDisplayNameAsync($"{prefix.ToUpper()}_user");

            // Assert
            Assert.False(isValid1, $"Prefix '{prefix}' should be blocked");
            Assert.Contains($"cannot start with '{prefix}'", error1);
            
            Assert.False(isValid2, $"Prefix '{prefix.ToUpper()}' should be blocked");
            Assert.Contains($"cannot start with '{prefix}'", error2);
        }
    }

    [Fact]
    public async Task ValidateDisplayNameAsync_ValidCharacters_Allowed()
    {
        // Arrange - test various valid combinations
        var validNames = new[]
        {
            "JohnDoe",
            "John_Doe",
            "John123",
            "John Doe",
            "JohnDoe123",
            "John_Doe_123"
        };

        foreach (var name in validNames)
        {
            // Act
            var (isValid, error) = await _service.ValidateDisplayNameAsync(name);

            // Assert
            Assert.True(isValid, $"Name '{name}' should be valid");
            Assert.Null(error);
        }
    }

    [Fact]
    public async Task AssignNameToUserAsync_TrimsWhitespace()
    {
        // Arrange
        var userId = Guid.NewGuid().ToString();
        var user = new ApplicationUser
        {
            Id = userId,
            DisplayName = "OldName",
            UserName = "test@example.com",
            Email = "test@example.com"
        };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        // Act
        var result = await _service.AssignNameToUserAsync(userId, "  NewName  ");

        // Assert
        Assert.Equal("NewName", result);
        var updatedUser = await _context.Users.FindAsync(userId);
        Assert.Equal("NewName", updatedUser!.DisplayName);
    }
}
