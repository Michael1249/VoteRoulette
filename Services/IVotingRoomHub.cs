namespace MoviePickerApp.Services;

/// <summary>
/// Client-side contract for SignalR hub broadcasts.
/// Defines all events that the server can push to connected clients.
/// </summary>
public interface IVotingRoomHub
{
    /// <summary>
    /// Broadcast complete room state to client(s).
    /// Called after every state-changing action.
    /// </summary>
    Task ReceiveRoomState(RoomState state);

    /// <summary>
    /// Notify all participants that a new user joined the room.
    /// </summary>
    Task ParticipantJoined(string displayName, Guid participantId);

    /// <summary>
    /// Notify all participants that a user left the room.
    /// </summary>
    Task ParticipantLeft(string displayName, Guid participantId);

    /// <summary>
    /// Notify all participants that master role was transferred.
    /// </summary>
    Task MasterTransferred(Guid oldMasterId, Guid newMasterId);

    /// <summary>
    /// Notify all participants that wheel spin started (begin animation).
    /// </summary>
    Task WheelSpinStarted(DateTime startTime, int durationMs);

    /// <summary>
    /// Notify all participants of the selected movie (after animation).
    /// </summary>
    Task CandidateRolled(RoomMovieDto movie);

    /// <summary>
    /// Notify all participants that a veto was cast.
    /// </summary>
    Task VetoCast(string participantName, Guid participantId, int totalActiveVetoes);

    /// <summary>
    /// Notify all participants that countdown started (synchronized timer).
    /// </summary>
    Task CountdownStarted(DateTime endsAt, int durationSeconds);

    /// <summary>
    /// Notify all participants that countdown was cancelled by master.
    /// </summary>
    Task CountdownCancelled();

    /// <summary>
    /// Notify all participants that countdown completed and vote concluded.
    /// </summary>
    Task CountdownCompleted(bool isWinner, int vetoCount);

    /// <summary>
    /// Notify all participants that vote results were reset by master.
    /// </summary>
    Task VoteResultsReset();

    /// <summary>
    /// Notify all participants that entire room was reset by master.
    /// </summary>
    Task RoomReset();

    /// <summary>
    /// Notify specific participant that their veto points were manually set.
    /// </summary>
    Task VetoPointsSet(Guid participantId, int newAmount);

    /// <summary>
    /// Notify client of an error (validation failure, unauthorized action, etc.).
    /// </summary>
    Task ReceiveError(string message, string? actionType = null);
    
    /// <summary>
    /// Broadcast animation state update for synchronized roulette rendering.
    /// Sent ~30 times/sec during active animation.
    /// </summary>
    Task ReceiveAnimationState(AnimationState state);
}
