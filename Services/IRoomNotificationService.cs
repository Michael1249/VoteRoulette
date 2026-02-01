namespace MoviePickerApp.Services;

/// <summary>
/// Service for real-time notifications of room state changes across all connected users.
/// Uses event-driven pattern for Blazor Server components.
/// </summary>
public interface IRoomNotificationService
{
    /// <summary>
    /// Subscribe to room state changes. Callback will be invoked when room state updates.
    /// </summary>
    void Subscribe(Guid roomId, Func<RoomState, Task> callback);
    
    /// <summary>
    /// Unsubscribe from room state changes. Should be called when component disposes.
    /// </summary>
    void Unsubscribe(Guid roomId, Func<RoomState, Task> callback);
    
    /// <summary>
    /// Subscribe to animation state changes. Callback will be invoked ~30 times/sec.
    /// </summary>
    void SubscribeToAnimation(Guid roomId, Func<AnimationState, Task> callback);
    
    /// <summary>
    /// Unsubscribe from animation state changes.
    /// </summary>
    void UnsubscribeFromAnimation(Guid roomId, Func<AnimationState, Task> callback);
    
    /// <summary>
    /// Notify all subscribers that room state has changed. Should be called by RoomService
    /// after any state mutation.
    /// </summary>
    Task NotifyRoomStateChangedAsync(Guid roomId, RoomState newState);
    
    /// <summary>
    /// Notify all subscribers of animation state change.
    /// High-frequency updates (~30 FPS) for synchronized roulette rendering.
    /// </summary>
    Task NotifyAnimationStateChangedAsync(Guid roomId, AnimationState animationState);
}
