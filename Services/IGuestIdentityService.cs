namespace MoviePickerApp.Services;

/// <summary>
/// Service for managing guest user identity persistence.
/// Coordinates guestId and displayName across components.
/// </summary>
public interface IGuestIdentityService
{
    /// <summary>
    /// Get or generate the persistent guest ID.
    /// </summary>
    Task<string> GetOrCreateGuestIdAsync();
    
    /// <summary>
    /// Get the guest display name from storage.
    /// </summary>
    Task<string?> GetGuestDisplayNameAsync();
    
    /// <summary>
    /// Update the guest display name.
    /// </summary>
    Task SetGuestDisplayNameAsync(string displayName);
    
    /// <summary>
    /// Get both guestId and displayName in one call.
    /// </summary>
    Task<(string guestId, string displayName)> GetOrCreateGuestIdentityAsync();
}
