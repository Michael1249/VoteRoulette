namespace MoviePickerApp.Services;

/// <summary>
/// Service for tracking active SignalR connections to voting rooms.
/// This is an IN-MEMORY service - connection state is volatile and does not persist.
/// </summary>
public interface IRoomConnectionService
{
    /// <summary>
    /// Register a new connection to a room.
    /// Multiple connections can exist for the same participant (multiple tabs/devices).
    /// </summary>
    void AddConnection(string connectionId, Guid roomId, Guid participantId);

    /// <summary>
    /// Remove a connection when it disconnects.
    /// If this was the last connection for a participant, they are no longer active.
    /// </summary>
    void RemoveConnection(string connectionId);

    /// <summary>
    /// Check if a participant has at least one active connection.
    /// </summary>
    bool IsParticipantConnected(Guid participantId);

    /// <summary>
    /// Get the number of active connections for a participant.
    /// Useful for multi-tab scenarios.
    /// </summary>
    int GetConnectionCount(Guid participantId);

    /// <summary>
    /// Get all participant IDs that have at least one active connection in a room.
    /// </summary>
    HashSet<Guid> GetActiveParticipants(Guid roomId);

    /// <summary>
    /// Get the oldest active participant in a room (by join date).
    /// Used for master role transfer when current master disconnects.
    /// </summary>
    Guid? GetOldestActiveParticipant(Guid roomId, IEnumerable<RoomParticipantDto> allParticipants);

    /// <summary>
    /// Get room ID and participant ID for a given connection.
    /// Returns null if connection not found.
    /// </summary>
    (Guid RoomId, Guid ParticipantId)? GetConnectionInfo(string connectionId);
}
