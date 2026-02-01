namespace MoviePickerApp.Services;

/// <summary>
/// Scoped service that bridges room context across component boundaries.
/// In Blazor Server, scoped services are per-circuit, providing automatic isolation.
/// </summary>
public class RoomContextBridge : IRoomContextBridge
{
    private readonly IServiceProvider _serviceProvider;
    private (Guid roomId, Guid participantId)? _context;

    public RoomContextBridge(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public void SetRoomContext(Guid roomId, Guid participantId)
    {
        _context = (roomId, participantId);
        Console.WriteLine($"[RoomContextBridge] Set context: roomId={roomId:N}, participantId={participantId:N}");
    }

    public void ClearRoomContext()
    {
        _context = null;
        Console.WriteLine($"[RoomContextBridge] Cleared context");
    }

    public (Guid roomId, Guid participantId)? GetRoomContext()
    {
        return _context;
    }

    public async Task<bool> UpdateDisplayNameAsync(string newDisplayName)
    {
        var context = GetRoomContext();
        if (!context.HasValue)
        {
            Console.WriteLine($"[RoomContextBridge] No room context available for display name update");
            return false;
        }

        try
        {
            // Resolve IRoomService from scoped DI container
            using var scope = _serviceProvider.CreateScope();
            var roomService = scope.ServiceProvider.GetRequiredService<IRoomService>();
            
            await roomService.UpdateDisplayNameAsync(context.Value.roomId, context.Value.participantId, newDisplayName);
            Console.WriteLine($"[RoomContextBridge] Updated display name to '{newDisplayName}' for participant {context.Value.participantId:N}");
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[RoomContextBridge] Failed to update display name: {ex.Message}");
            return false;
        }
    }
}
