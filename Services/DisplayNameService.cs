using Microsoft.EntityFrameworkCore;
using MoviePickerApp.Data;
using MoviePickerApp.Models;
using System.Text.RegularExpressions;

namespace MoviePickerApp.Services;

/// <summary>
/// Service for managing globally unique display names for users and guests.
/// Ensures no name collisions across registered users and active guest sessions.
/// </summary>
public class DisplayNameService : IDisplayNameService
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<DisplayNameService> _logger;
    
    // Validation constants
    private const int MinLength = 3;
    private const int MaxLength = 50;
    private static readonly string[] ReservedPrefixes = { "guest", "admin", "system", "moderator", "bot" };
    private static readonly Regex ValidCharactersRegex = new(@"^[a-zA-Z0-9_\s]+$", RegexOptions.Compiled);

    public DisplayNameService(ApplicationDbContext context, ILogger<DisplayNameService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<string> GenerateUniqueGuestNameAsync()
    {
        // Try generating random names (up to 10 attempts)
        for (int attempt = 0; attempt < 10; attempt++)
        {
            var randomPart = GenerateRandomString(6);
            var name = $"Guest_{randomPart}";
            
            if (await IsNameAvailableAsync(name))
            {
                _logger.LogDebug("Generated unique guest name: {Name} (attempt {Attempt})", name, attempt + 1);
                return name;
            }
        }
        
        // Fallback: Use GUID (guaranteed unique)
        var fallbackName = $"Guest_{Guid.NewGuid().ToString()[..8]}";
        _logger.LogWarning("Failed to generate random guest name after 10 attempts, using GUID fallback: {Name}", fallbackName);
        return fallbackName;
    }

    public async Task<bool> IsNameAvailableAsync(string displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
            return false;

        // Normalize for case-insensitive comparison
        var normalizedName = displayName.Trim().ToLowerInvariant();

        // Check registered users
        var existsInUsers = await _context.Users
            .AnyAsync(u => u.DisplayName.ToLower() == normalizedName);

        if (existsInUsers)
        {
            _logger.LogDebug("Display name '{Name}' unavailable: registered user exists", displayName);
            return false;
        }

        // Check active guest sessions (not expired)
        var existsInGuests = await _context.GuestSessions
            .AnyAsync(g => g.DisplayName.ToLower() == normalizedName && g.ExpiresAt > DateTime.UtcNow);

        if (existsInGuests)
        {
            _logger.LogDebug("Display name '{Name}' unavailable: active guest session exists", displayName);
            return false;
        }

        return true;
    }

    public async Task<(bool IsValid, string? Error)> ValidateDisplayNameAsync(string displayName)
    {
        // Null/empty check
        if (string.IsNullOrWhiteSpace(displayName))
            return (false, "Display name cannot be empty");

        var trimmed = displayName.Trim();

        // Length check
        if (trimmed.Length < MinLength)
            return (false, $"Display name must be at least {MinLength} characters");

        if (trimmed.Length > MaxLength)
            return (false, $"Display name cannot exceed {MaxLength} characters");

        // Character validation (letters, numbers, underscores, spaces only)
        if (!ValidCharactersRegex.IsMatch(trimmed))
            return (false, "Display name can only contain letters, numbers, underscores, and spaces");

        // Reserved prefix check (case-insensitive)
        var lowerName = trimmed.ToLowerInvariant();
        foreach (var prefix in ReservedPrefixes)
        {
            if (lowerName.StartsWith(prefix))
                return (false, $"Display name cannot start with '{prefix}'");
        }

        // Availability check
        if (!await IsNameAvailableAsync(trimmed))
            return (false, "This display name is already taken");

        return (true, null);
    }

    public async Task<string> AssignNameToUserAsync(string userId, string displayName)
    {
        var validation = await ValidateDisplayNameAsync(displayName);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException($"Invalid display name: {validation.Error}");
        }

        var user = await _context.Users.FindAsync(userId);
        if (user == null)
        {
            throw new InvalidOperationException("User not found");
        }

        var trimmed = displayName.Trim();
        user.DisplayName = trimmed;
        await _context.SaveChangesAsync();

        _logger.LogInformation("Assigned display name '{Name}' to user {UserId}", trimmed, userId);
        return trimmed;
    }

    public async Task<string> AssignNameToGuestAsync(Guid sessionId, string displayName)
    {
        var validation = await ValidateDisplayNameAsync(displayName);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException($"Invalid display name: {validation.Error}");
        }

        var trimmed = displayName.Trim();
        
        // Check if session already exists
        var existingSession = await _context.GuestSessions.FindAsync(sessionId);
        if (existingSession != null)
        {
            existingSession.DisplayName = trimmed;
            existingSession.LastActivityAt = DateTime.UtcNow;
        }
        else
        {
            // Create new guest session (expires in 24 hours)
            var guestSession = new GuestSession
            {
                SessionId = sessionId,
                DisplayName = trimmed,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddHours(24),
                LastActivityAt = DateTime.UtcNow
            };
            _context.GuestSessions.Add(guestSession);
        }

        await _context.SaveChangesAsync();
        _logger.LogInformation("Assigned display name '{Name}' to guest session {SessionId}", trimmed, sessionId);
        return trimmed;
    }

    public async Task<string?> GetUserDisplayNameAsync(string userId)
    {
        var user = await _context.Users.FindAsync(userId);
        return user?.DisplayName;
    }

    public async Task<string?> GetGuestDisplayNameAsync(Guid sessionId)
    {
        var session = await _context.GuestSessions
            .Where(g => g.SessionId == sessionId && g.ExpiresAt > DateTime.UtcNow)
            .FirstOrDefaultAsync();
        
        return session?.DisplayName;
    }

    public async Task<string> ChangeUserDisplayNameAsync(string userId, string newName)
    {
        // Same as AssignNameToUserAsync (validates and updates)
        return await AssignNameToUserAsync(userId, newName);
    }

    public async Task CleanupExpiredGuestNamesAsync()
    {
        var cutoffTime = DateTime.UtcNow;
        var expiredSessions = await _context.GuestSessions
            .Where(g => g.ExpiresAt <= cutoffTime)
            .ToListAsync();

        if (expiredSessions.Any())
        {
            _context.GuestSessions.RemoveRange(expiredSessions);
            await _context.SaveChangesAsync();
            _logger.LogInformation("Cleaned up {Count} expired guest sessions", expiredSessions.Count);
        }
    }

    // Helper method for random string generation
    private static string GenerateRandomString(int length)
    {
        const string chars = "abcdefghijklmnopqrstuvwxyz0123456789";
        var random = new Random();
        return new string(Enumerable.Range(0, length)
            .Select(_ => chars[random.Next(chars.Length)])
            .ToArray());
    }
}
