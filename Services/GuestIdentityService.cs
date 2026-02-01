using Microsoft.JSInterop;

namespace MoviePickerApp.Services;

/// <summary>
/// Service for managing guest user identity persistence using browser localStorage.
/// Ensures consistent guest identity across VotingRoom and UserMenu components.
/// </summary>
public class GuestIdentityService : IGuestIdentityService
{
    private readonly IJSRuntime _jsRuntime;
    private const string GuestIdKey = "guestId";
    private const string GuestDisplayNameKey = "guestDisplayName";
    
    // Cache to avoid repeated localStorage calls
    private string? _cachedGuestId;
    private string? _cachedDisplayName;
    private bool _initialized;

    public GuestIdentityService(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    public async Task<string> GetOrCreateGuestIdAsync()
    {
        if (_cachedGuestId != null)
        {
            return _cachedGuestId;
        }

        try
        {
            var storedId = await _jsRuntime.InvokeAsync<string>("localStorage.getItem", GuestIdKey);
            
            if (!string.IsNullOrWhiteSpace(storedId))
            {
                _cachedGuestId = storedId;
                Console.WriteLine($"[GuestIdentityService] Loaded existing guestId: {storedId[..20]}...");
                return storedId;
            }

            // Generate new guest ID
            _cachedGuestId = $"guest_{Guid.NewGuid()}";
            await _jsRuntime.InvokeVoidAsync("localStorage.setItem", GuestIdKey, _cachedGuestId);
            Console.WriteLine($"[GuestIdentityService] Generated new guestId: {_cachedGuestId[..20]}...");
            
            return _cachedGuestId;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[GuestIdentityService] Error with localStorage: {ex.Message}");
            // Fallback: generate temporary ID (won't persist)
            _cachedGuestId = $"guest_{Guid.NewGuid()}";
            return _cachedGuestId;
        }
    }

    public async Task<string?> GetGuestDisplayNameAsync()
    {
        if (_initialized && _cachedDisplayName != null)
        {
            return _cachedDisplayName;
        }

        try
        {
            var storedName = await _jsRuntime.InvokeAsync<string>("localStorage.getItem", GuestDisplayNameKey);
            
            if (!string.IsNullOrWhiteSpace(storedName))
            {
                _cachedDisplayName = storedName;
                _initialized = true;
                Console.WriteLine($"[GuestIdentityService] Loaded display name: {storedName}");
                return storedName;
            }

            return null;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[GuestIdentityService] Error loading display name: {ex.Message}");
            return null;
        }
    }

    public async Task SetGuestDisplayNameAsync(string displayName)
    {
        try
        {
            _cachedDisplayName = displayName;
            await _jsRuntime.InvokeVoidAsync("localStorage.setItem", GuestDisplayNameKey, displayName);
            Console.WriteLine($"[GuestIdentityService] Saved display name: {displayName}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[GuestIdentityService] Error saving display name: {ex.Message}");
        }
    }

    public async Task<(string guestId, string displayName)> GetOrCreateGuestIdentityAsync()
    {
        var guestId = await GetOrCreateGuestIdAsync();
        var displayName = await GetGuestDisplayNameAsync();
        
        // If no display name exists, generate one from guestId
        if (string.IsNullOrWhiteSpace(displayName))
        {
            displayName = $"Guest_{guestId[6..12]}";
            await SetGuestDisplayNameAsync(displayName);
        }
        
        return (guestId, displayName);
    }
}
