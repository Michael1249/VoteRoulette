namespace MoviePickerApp.Services;

/// <summary>
/// Service for managing voting room operations including participant actions,
/// master controls, and state management for the synchronized voting experience.
/// </summary>
public interface IRoomService
{
    /// <summary>
    /// Gets the complete current state of a voting room including participants,
    /// current candidate, countdown status, and recent action history.
    /// </summary>
    Task<RoomState> GetRoomStateAsync(Guid roomId);
    
    /// <summary>
    /// Loads older action history for pagination. Returns actions that occurred before the specified time.
    /// </summary>
    Task<List<RoomActionDto>> GetOlderActionsAsync(Guid roomId, DateTime beforeTime, int count);

    /// <summary>
    /// Adds a participant to a room. First participant becomes master.
    /// If userId matches existing participant, reactivates them.
    /// </summary>
    Task<RoomState> JoinRoomAsync(Guid roomId, string displayName, string? userId, string connectionId);

    /// <summary>
    /// Marks participant as disconnected. If master leaves, transfers role to
    /// next longest-tenured active participant.
    /// </summary>
    Task<RoomState> LeaveRoomAsync(Guid roomId, Guid participantId, string connectionId);

    /// <summary>
    /// [Master Only] Selects random movie from list as new candidate.
    /// Clears previous candidate's active vetoes (no refund).
    /// </summary>
    Task<RoomState> SpinWheelAsync(Guid roomId, Guid participantId);

    /// <summary>
    /// [Master Only] Cancels spin animation and restores previous candidate state.
    /// </summary>
    Task<RoomState> CancelSpinAsync(Guid roomId, Guid participantId);

    /// <summary>
    /// [Master Only] Starts countdown for current candidate.
    /// Blocked if no candidate, countdown already active, or active vetoes exist.
    /// </summary>
    Task<RoomState> StartCountdownAsync(Guid roomId, Guid participantId, int durationSeconds);

    /// <summary>
    /// [Master Only] Cancels active countdown. Candidate and vetoes preserved.
    /// </summary>
    Task<RoomState> CancelCountdownAsync(Guid roomId, Guid participantId);

    /// <summary>
    /// Casts veto on current candidate. Can be pre-emptive (before countdown)
    /// or during countdown. Decrements participant's veto points.
    /// Pre-emptive vetoes block StartCountdownAsync until reset.
    /// </summary>
    Task<RoomState> CastVetoAsync(Guid roomId, Guid participantId);

    /// <summary>
    /// [Master Only] Clears winner flag and active vetoes, refunds veto points
    /// to participants (up to max). Candidate preserved.
    /// </summary>
    Task<RoomState> ResetVoteResultsAsync(Guid roomId, Guid participantId);

    /// <summary>
    /// [Master Only] Complete room reset: clears candidate, winner, countdown,
    /// active vetoes (no refund), resets all participants to default veto points.
    /// </summary>
    Task<RoomState> ResetRoomAsync(Guid roomId, Guid participantId);

    /// <summary>
    /// [Master Only] Sets exact veto point count for target participant.
    /// </summary>
    Task<RoomState> SetVetoPointsAsync(Guid roomId, Guid participantId, Guid targetParticipantId, int newPoints);

    /// <summary>
    /// [Master Only] Transfers master role to target participant.
    /// Target must be active.
    /// </summary>
    Task<RoomState> TransferMasterAsync(Guid roomId, Guid participantId, Guid targetParticipantId);

    /// <summary>
    /// Updates participant's display name. Used when guests change their nickname.
    /// Notifies all room subscribers of the change.
    /// </summary>
    Task<RoomState> UpdateDisplayNameAsync(Guid roomId, Guid participantId, string newDisplayName);

    /// <summary>
    /// [System] Completes countdown when timer expires.
    /// If ActiveVetoes.Count == 0: sets IsWinner=true.
    /// If ActiveVetoes.Count > 0: sets IsWinner=false, vetoes remain active.
    /// </summary>
    Task<RoomState> CompleteCountdownAsync(Guid roomId);
}
