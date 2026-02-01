namespace MoviePickerApp.Services;

/// <summary>
/// Service for managing globally unique display names for users and guests
/// </summary>
public interface IDisplayNameService
{
    // Generation
    Task<string> GenerateUniqueGuestNameAsync();
    
    // Validation
    Task<bool> IsNameAvailableAsync(string displayName);
    Task<(bool IsValid, string? Error)> ValidateDisplayNameAsync(string displayName);
    
    // Assignment
    Task<string> AssignNameToUserAsync(string userId, string displayName);
    Task<string> AssignNameToGuestAsync(Guid sessionId, string displayName);
    
    // Retrieval
    Task<string?> GetUserDisplayNameAsync(string userId);
    Task<string?> GetGuestDisplayNameAsync(Guid sessionId);
    
    // Changes
    Task<string> ChangeUserDisplayNameAsync(string userId, string newName);
    
    // Cleanup
    Task CleanupExpiredGuestNamesAsync();
}
