using System.Collections.Concurrent;

namespace MoviePickerApp.Services;

/// <summary>
/// In-memory service for tracking active SignalR connections to voting rooms.
/// Thread-safe for concurrent hub operations.
/// </summary>
public class RoomConnectionService : IRoomConnectionService
{
    // ConnectionId -> (RoomId, ParticipantId)
    private readonly ConcurrentDictionary<string, (Guid RoomId, Guid ParticipantId)> _connections = new();
    
    // ParticipantId -> Set of ConnectionIds
    private readonly ConcurrentDictionary<Guid, HashSet<string>> _participantConnections = new();
    
    // Lock for updating participant connections set
    private readonly object _lock = new object();

    public void AddConnection(string connectionId, Guid roomId, Guid participantId)
    {
        // Add to connections map
        _connections[connectionId] = (roomId, participantId);
        
        // Add to participant connections set (thread-safe)
        lock (_lock)
        {
            if (!_participantConnections.ContainsKey(participantId))
            {
                _participantConnections[participantId] = new HashSet<string>();
            }
            _participantConnections[participantId].Add(connectionId);
        }
    }

    public void RemoveConnection(string connectionId)
    {
        // Try to get connection info before removing
        if (_connections.TryRemove(connectionId, out var connectionInfo))
        {
            var (_, participantId) = connectionInfo;
            
            // Remove from participant connections set (thread-safe)
            lock (_lock)
            {
                if (_participantConnections.TryGetValue(participantId, out var connections))
                {
                    connections.Remove(connectionId);
                    
                    // If no more connections for this participant, remove the entry
                    if (connections.Count == 0)
                    {
                        _participantConnections.TryRemove(participantId, out _);
                    }
                }
            }
        }
    }

    public bool IsParticipantConnected(Guid participantId)
    {
        lock (_lock)
        {
            return _participantConnections.TryGetValue(participantId, out var connections) 
                   && connections.Count > 0;
        }
    }

    public int GetConnectionCount(Guid participantId)
    {
        lock (_lock)
        {
            return _participantConnections.TryGetValue(participantId, out var connections) 
                   ? connections.Count 
                   : 0;
        }
    }

    public HashSet<Guid> GetActiveParticipants(Guid roomId)
    {
        var activeParticipants = new HashSet<Guid>();
        
        // Iterate through all connections and find those in this room
        foreach (var kvp in _connections)
        {
            if (kvp.Value.RoomId == roomId)
            {
                activeParticipants.Add(kvp.Value.ParticipantId);
            }
        }
        
        return activeParticipants;
    }

    public Guid? GetOldestActiveParticipant(Guid roomId, IEnumerable<RoomParticipantDto> allParticipants)
    {
        // Get currently active participant IDs in this room
        var activeParticipantIds = GetActiveParticipants(roomId);
        
        if (activeParticipantIds.Count == 0)
        {
            return null;
        }
        
        // Filter to only active participants and find the oldest by join date
        var oldestActive = allParticipants
            .Where(p => activeParticipantIds.Contains(p.ParticipantId))
            .OrderBy(p => p.JoinedAt)
            .FirstOrDefault();
        
        return oldestActive?.ParticipantId;
    }

    public (Guid RoomId, Guid ParticipantId)? GetConnectionInfo(string connectionId)
    {
        return _connections.TryGetValue(connectionId, out var info) 
               ? info 
               : null;
    }
}
