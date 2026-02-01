using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using MoviePickerApp.Services;

namespace MoviePickerApp.Hubs;

/// <summary>
/// SignalR hub for real-time voting room synchronization.
/// Wraps IRoomService and broadcasts state changes to all participants in a room.
/// </summary>
[Authorize]
public class VotingRoomHub : Hub<IVotingRoomHub>
{
    private readonly IRoomService _roomService;
    private readonly IRoomConnectionService _connectionService;
    private readonly ILogger<VotingRoomHub> _logger;

    public VotingRoomHub(
        IRoomService roomService,
        IRoomConnectionService connectionService,
        ILogger<VotingRoomHub> logger)
    {
        _roomService = roomService;
        _connectionService = connectionService;
        _logger = logger;
    }

    #region Connection Management

    /// <summary>
    /// Join a voting room and receive current state.
    /// First participant becomes master automatically.
    /// </summary>
    public async Task<RoomState> JoinRoom(Guid roomId, string displayName)
    {
        try
        {
            var userId = Context.UserIdentifier; // From [Authorize] (null if not authenticated)
            var state = await _roomService.JoinRoomAsync(roomId, displayName, userId, Context.ConnectionId);

            // Find participant - prefer by userId if authenticated, otherwise by displayName
            var participant = userId != null
                ? state.Participants.FirstOrDefault(p => p.UserId == userId)
                : state.Participants.FirstOrDefault(p => p.DisplayName == displayName);

            if (participant == null)
            {
                throw new InvalidOperationException("Could not find participant after joining room");
            }

            // Track connection in-memory
            _connectionService.AddConnection(Context.ConnectionId, roomId, participant.ParticipantId);

            // Add to SignalR group for room broadcasts
            await Groups.AddToGroupAsync(Context.ConnectionId, roomId.ToString());

            // Notify others in room ONLY if this is the first connection (not a second tab)
            var connectionCount = _connectionService.GetConnectionCount(participant.ParticipantId);
            if (connectionCount == 1)
            {
                await Clients.OthersInGroup(roomId.ToString())
                    .ParticipantJoined(displayName, participant.ParticipantId);
            }

            // Send current state to joining client
            await Clients.Caller.ReceiveRoomState(state);

            _logger.LogInformation(
                "Participant {DisplayName} ({ParticipantId}) joined room {RoomId} - Connection {ConnectionId} (total connections: {ConnectionCount})",
                displayName, participant.ParticipantId, roomId, Context.ConnectionId, connectionCount);

            return state;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error joining room {RoomId}", roomId);
            await Clients.Caller.ReceiveError(ex.Message, "JoinRoom");
            throw;
        }
    }

    /// <summary>
    /// Leave the voting room explicitly.
    /// Called when user navigates away or closes browser.
    /// roomId parameter is ignored - we use ConnectionService to track which room the connection is in.
    /// </summary>
    public async Task LeaveRoom(string? roomId = null)
    {
        // Note: roomId parameter is for client compatibility but not used
        // We rely on ConnectionService which tracks roomId per connectionId
        await HandleDisconnect();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await HandleDisconnect();
        await base.OnDisconnectedAsync(exception);
    }

    private async Task HandleDisconnect()
    {
        var connectionInfo = _connectionService.GetConnectionInfo(Context.ConnectionId);
        if (connectionInfo == null)
            return;

        try
        {
            var (roomId, participantId) = connectionInfo.Value;

            // Remove this specific connection
            _connectionService.RemoveConnection(Context.ConnectionId);
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, roomId.ToString());

            // Check if participant is still connected (other tabs open)
            var stillConnected = _connectionService.IsParticipantConnected(participantId);
            var remainingConnections = _connectionService.GetConnectionCount(participantId);

            _logger.LogInformation(
                "Connection {ConnectionId} disconnected from room {RoomId}. Participant {ParticipantId} has {RemainingConnections} remaining connections.",
                Context.ConnectionId, roomId, participantId, remainingConnections);

            // Only call LeaveRoom if participant is FULLY disconnected (all tabs closed)
            if (!stillConnected)
            {
                try
                {
                    var state = await _roomService.LeaveRoomAsync(roomId, participantId, Context.ConnectionId);

                    // Get participant name from recent action
                    var leaveAction = state.RecentActions.FirstOrDefault(a => a.ActionType == "PARTICIPANT_LEFT");
                    var displayName = leaveAction?.InitiatorDisplayName ?? "Unknown";

                    // Notify others that participant has fully left
                    await Clients.OthersInGroup(roomId.ToString())
                        .ParticipantLeft(displayName, participantId);

                    // Broadcast updated state (may have new master)
                    await Clients.Group(roomId.ToString()).ReceiveRoomState(state);

                    _logger.LogInformation(
                        "Participant {DisplayName} ({ParticipantId}) fully disconnected and left room {RoomId}",
                        displayName, participantId, roomId);
                }
                catch (Exception ex)
                {
                    // Log but don't throw - disconnect cleanup should not fail
                    // This handles edge cases like room already deleted, participant already removed, etc.
                    _logger.LogWarning(ex, 
                        "Error during disconnect cleanup for participant {ParticipantId} in room {RoomId}. This is OK - may be duplicate disconnect or room already cleaned up.",
                        participantId, roomId);
                }
            }
            else
            {
                _logger.LogInformation(
                    "Participant {ParticipantId} still has {RemainingConnections} active connection(s), not leaving room yet.",
                    participantId, remainingConnections);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling disconnect for connection {ConnectionId}", Context.ConnectionId);
        }
    }

    #endregion

    #region Room State Queries

    /// <summary>
    /// Get current room state.
    /// Used by clients to refresh state after reconnecting or for polling.
    /// </summary>
    public async Task<RoomState> GetRoomState(Guid roomId)
    {
        try
        {
            return await _roomService.GetRoomStateAsync(roomId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting room state for room {RoomId}", roomId);
            await Clients.Caller.ReceiveError(ex.Message, "GetRoomState");
            throw;
        }
    }

    #endregion

    #region Master Actions

    /// <summary>
    /// Spin the roulette wheel to select a random candidate.
    /// Only master can call this.
    /// </summary>
    public async Task SpinWheel()
    {
        var (roomId, participantId) = GetConnectionInfo();

        try
        {
            var state = await _roomService.SpinWheelAsync(roomId, participantId);

            // Notify all clients to start animation (synchronized)
            var startTime = DateTime.UtcNow;
            await Clients.Group(roomId.ToString())
                .WheelSpinStarted(startTime, 3000); // 3 second animation

            // After animation completes on backend, broadcast candidate
            await Task.Delay(3000);
            
            if (state.CurrentCandidate != null)
            {
                await Clients.Group(roomId.ToString())
                    .CandidateRolled(state.CurrentCandidate);
            }

            // Broadcast final state
            await Clients.Group(roomId.ToString()).ReceiveRoomState(state);

            _logger.LogInformation("Wheel spun in room {RoomId}, candidate: {MovieTitle}", 
                roomId, state.CurrentCandidate?.Title ?? "None");
        }
        catch (UnauthorizedAccessException ex)
        {
            await Clients.Caller.ReceiveError(ex.Message, "SpinWheel");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error spinning wheel in room {RoomId}", roomId);
            await Clients.Caller.ReceiveError("Failed to spin wheel", "SpinWheel");
        }
    }

    /// <summary>
    /// Start countdown timer for voting on current candidate.
    /// Only master can call this. Requires no active vetoes.
    /// </summary>
    public async Task StartCountdown()
    {
        var (roomId, participantId) = GetConnectionInfo();

        try
        {
            // Get current state to use default duration
            var currentState = await _roomService.GetRoomStateAsync(roomId);
            var state = await _roomService.StartCountdownAsync(roomId, participantId, currentState.CountdownDurationSeconds);

            // Notify all clients with synchronized end time
            await Clients.Group(roomId.ToString())
                .CountdownStarted(state.CountdownEndsAt!.Value, state.CountdownDurationSeconds);

            // Broadcast state
            await Clients.Group(roomId.ToString()).ReceiveRoomState(state);

            _logger.LogInformation("Countdown started in room {RoomId}, ends at {EndsAt}", 
                roomId, state.CountdownEndsAt);
        }
        catch (InvalidOperationException ex)
        {
            await Clients.Caller.ReceiveError(ex.Message, "StartCountdown");
        }
        catch (UnauthorizedAccessException ex)
        {
            await Clients.Caller.ReceiveError(ex.Message, "StartCountdown");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error starting countdown in room {RoomId}", roomId);
            await Clients.Caller.ReceiveError("Failed to start countdown", "StartCountdown");
        }
    }

    /// <summary>
    /// Cancel active countdown timer.
    /// Only master can call this.
    /// </summary>
    public async Task CancelCountdown()
    {
        var (roomId, participantId) = GetConnectionInfo();

        try
        {
            var state = await _roomService.CancelCountdownAsync(roomId, participantId);

            // Notify all clients
            await Clients.Group(roomId.ToString()).CountdownCancelled();

            // Broadcast state
            await Clients.Group(roomId.ToString()).ReceiveRoomState(state);

            _logger.LogInformation("Countdown cancelled in room {RoomId}", roomId);
        }
        catch (UnauthorizedAccessException ex)
        {
            await Clients.Caller.ReceiveError(ex.Message, "CancelCountdown");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cancelling countdown in room {RoomId}", roomId);
            await Clients.Caller.ReceiveError("Failed to cancel countdown", "CancelCountdown");
        }
    }

    /// <summary>
    /// Reset vote results (clear winner flag and active vetoes, refund points).
    /// Only master can call this.
    /// </summary>
    public async Task ResetVoteResults()
    {
        var (roomId, participantId) = GetConnectionInfo();

        try
        {
            var state = await _roomService.ResetVoteResultsAsync(roomId, participantId);

            // Notify all clients
            await Clients.Group(roomId.ToString()).VoteResultsReset();

            // Broadcast state
            await Clients.Group(roomId.ToString()).ReceiveRoomState(state);

            _logger.LogInformation("Vote results reset in room {RoomId}", roomId);
        }
        catch (UnauthorizedAccessException ex)
        {
            await Clients.Caller.ReceiveError(ex.Message, "ResetVoteResults");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting vote results in room {RoomId}", roomId);
            await Clients.Caller.ReceiveError("Failed to reset vote results", "ResetVoteResults");
        }
    }

    /// <summary>
    /// Reset entire room to idle state (clear candidate, restore all veto points).
    /// Only master can call this.
    /// </summary>
    public async Task ResetRoom()
    {
        var (roomId, participantId) = GetConnectionInfo();

        try
        {
            var state = await _roomService.ResetRoomAsync(roomId, participantId);

            // Notify all clients
            await Clients.Group(roomId.ToString()).RoomReset();

            // Broadcast state
            await Clients.Group(roomId.ToString()).ReceiveRoomState(state);

            _logger.LogInformation("Room {RoomId} completely reset", roomId);
        }
        catch (UnauthorizedAccessException ex)
        {
            await Clients.Caller.ReceiveError(ex.Message, "ResetRoom");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting room {RoomId}", roomId);
            await Clients.Caller.ReceiveError("Failed to reset room", "ResetRoom");
        }
    }

    /// <summary>
    /// Manually set veto points for a participant.
    /// Only master can call this.
    /// </summary>
    public async Task SetVetoPoints(Guid targetParticipantId, int points)
    {
        var (roomId, participantId) = GetConnectionInfo();

        try
        {
            var state = await _roomService.SetVetoPointsAsync(roomId, participantId, targetParticipantId, points);

            // Notify target participant
            await Clients.Group(roomId.ToString())
                .VetoPointsSet(targetParticipantId, points);

            // Broadcast state
            await Clients.Group(roomId.ToString()).ReceiveRoomState(state);

            _logger.LogInformation("Veto points set to {Points} for participant {TargetId} in room {RoomId}", 
                points, targetParticipantId, roomId);
        }
        catch (UnauthorizedAccessException ex)
        {
            await Clients.Caller.ReceiveError(ex.Message, "SetVetoPoints");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error setting veto points in room {RoomId}", roomId);
            await Clients.Caller.ReceiveError("Failed to set veto points", "SetVetoPoints");
        }
    }

    /// <summary>
    /// Transfer master role to another participant.
    /// Only current master can call this.
    /// </summary>
    public async Task TransferMaster(Guid newMasterId)
    {
        var (roomId, participantId) = GetConnectionInfo();

        try
        {
            var state = await _roomService.TransferMasterAsync(roomId, participantId, newMasterId);

            // Notify all clients
            await Clients.Group(roomId.ToString())
                .MasterTransferred(participantId, newMasterId);

            // Broadcast state
            await Clients.Group(roomId.ToString()).ReceiveRoomState(state);

            _logger.LogInformation("Master transferred from {OldId} to {NewId} in room {RoomId}", 
                participantId, newMasterId, roomId);
        }
        catch (UnauthorizedAccessException ex)
        {
            await Clients.Caller.ReceiveError(ex.Message, "TransferMaster");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error transferring master in room {RoomId}", roomId);
            await Clients.Caller.ReceiveError("Failed to transfer master role", "TransferMaster");
        }
    }

    #endregion

    #region Participant Actions

    /// <summary>
    /// Cast a veto on the current candidate.
    /// Any participant with remaining veto points can call this.
    /// Can be cast anytime a candidate exists (not just during countdown).
    /// </summary>
    public async Task CastVeto()
    {
        var (roomId, participantId) = GetConnectionInfo();

        try
        {
            var state = await _roomService.CastVetoAsync(roomId, participantId);

            // Get participant name for notification
            var participant = state.Participants.First(p => p.ParticipantId == participantId);
            
            // Count total vetoes from recent VETO_CAST actions
            // (In future: can add ActiveVetoCount to RoomState for efficiency)
            var totalVetoes = state.RecentActions.Count(a => a.ActionType == "VetoCast");

            // Notify all clients
            await Clients.Group(roomId.ToString())
                .VetoCast(participant.DisplayName, participantId, totalVetoes);

            // Broadcast state
            await Clients.Group(roomId.ToString()).ReceiveRoomState(state);

            _logger.LogInformation("Veto cast by {ParticipantId} in room {RoomId}, total vetoes: {Count}", 
                participantId, roomId, totalVetoes);
        }
        catch (InvalidOperationException ex)
        {
            await Clients.Caller.ReceiveError(ex.Message, "CastVeto");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error casting veto in room {RoomId}", roomId);
            await Clients.Caller.ReceiveError("Failed to cast veto", "CastVeto");
        }
    }

    #endregion

    #region Helpers

    private (Guid RoomId, Guid ParticipantId) GetConnectionInfo()
    {
        var connectionInfo = _connectionService.GetConnectionInfo(Context.ConnectionId);
        if (connectionInfo == null)
        {
            throw new InvalidOperationException("Not connected to a room. Call JoinRoom first.");
        }
        return connectionInfo.Value;
    }

    #endregion
}
