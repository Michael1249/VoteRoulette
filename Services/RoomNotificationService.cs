using System.Collections.Concurrent;

namespace MoviePickerApp.Services;

/// <summary>
/// In-memory notification service for real-time room state updates.
/// Singleton service that coordinates updates across all Blazor Server circuits.
/// </summary>
public class RoomNotificationService : IRoomNotificationService
{
    // Room ID → List of subscriber callbacks
    private readonly ConcurrentDictionary<Guid, List<Func<RoomState, Task>>> _subscribers = new();
    private readonly object _lock = new();

    public void Subscribe(Guid roomId, Func<RoomState, Task> callback)
    {
        lock (_lock)
        {
            if (!_subscribers.ContainsKey(roomId))
            {
                _subscribers[roomId] = new List<Func<RoomState, Task>>();
            }
            _subscribers[roomId].Add(callback);
        }
    }

    public void Unsubscribe(Guid roomId, Func<RoomState, Task> callback)
    {
        lock (_lock)
        {
            if (_subscribers.TryGetValue(roomId, out var callbacks))
            {
                callbacks.Remove(callback);
                
                // Clean up empty subscription lists
                if (callbacks.Count == 0)
                {
                    _subscribers.TryRemove(roomId, out _);
                }
            }
        }
    }

    public async Task NotifyRoomStateChangedAsync(Guid roomId, RoomState newState)
    {
        List<Func<RoomState, Task>> callbacks;
        
        lock (_lock)
        {
            if (!_subscribers.TryGetValue(roomId, out var subscriberList) || subscriberList.Count == 0)
            {
                return;
            }
            
            // Create copy to avoid modification during iteration
            callbacks = new List<Func<RoomState, Task>>(subscriberList);
        }

        // Invoke all callbacks in parallel
        var tasks = callbacks.Select(callback => 
        {
            try
            {
                return callback(newState);
            }
            catch (Exception ex)
            {
                // Log error but don't fail entire notification
                Console.WriteLine($"[RoomNotificationService] Error notifying subscriber: {ex.Message}");
                return Task.CompletedTask;
            }
        });

        await Task.WhenAll(tasks);
    }
}
