namespace MoviePickerApp.Services;

/// <summary>
/// Bridge service to communicate room context across render mode boundaries.
/// Allows UserMenu (InteractiveServer) to update display names in VotingRoom (InteractiveServer).
/// </summary>
public interface IRoomContextBridge
{
    /// <summary>
    /// Registers the current room context. Called by VotingRoom when joining.
    /// </summary>
    void SetRoomContext(Guid roomId, Guid participantId);

    /// <summary>
    /// Clears the room context. Called by VotingRoom when leaving.
    /// </summary>
    void ClearRoomContext();

    /// <summary>
    /// Gets the current room context if available.
    /// </summary>
    (Guid roomId, Guid participantId)? GetRoomContext();

    /// <summary>
    /// Updates display name for the current participant if in a room.
    /// Returns true if update was attempted, false if no room context.
    /// </summary>
    Task<bool> UpdateDisplayNameAsync(string newDisplayName);
}
