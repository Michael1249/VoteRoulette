namespace MoviePickerApp.Services;

/// <summary>
/// Complete state of a voting room for frontend synchronization.
/// </summary>
public class RoomState
{
    public Guid RoomId { get; set; }
    public string ListName { get; set; } = string.Empty;
    public List<RoomParticipantDto> Participants { get; set; } = new();
    public RoomMovieDto? CurrentCandidate { get; set; }
    public bool IsWinner { get; set; }
    public bool IsCountdownActive { get; set; }
    public DateTime? CountdownEndsAt { get; set; }
    public int CountdownDurationSeconds { get; set; } = 30;
    public int DefaultVetoPoints { get; set; }
    public List<RoomActionDto> RecentActions { get; set; } = new();
}

/// <summary>
/// Participant information with veto points and master status.
/// </summary>
public class RoomParticipantDto
{
    public Guid ParticipantId { get; set; }
    public string? UserId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public bool IsMaster { get; set; }
    public int VetoPointsRemaining { get; set; }
    public bool IsConnected { get; set; }
    public DateTime JoinedAt { get; set; }
}

/// <summary>
/// Movie details for current candidate.
/// </summary>
public class RoomMovieDto
{
    public Guid MovieId { get; set; }
    public string Title { get; set; } = string.Empty;
    public int ReleaseYear { get; set; }
    public string? PosterPath { get; set; }
    public string? Genres { get; set; }
    public int? Runtime { get; set; }
}

/// <summary>
/// Action history entry for transparency and audit trail.
/// </summary>
public class RoomActionDto
{
    public Guid ActionId { get; set; }
    public string ActionType { get; set; } = string.Empty;
    public DateTime OccurredAt { get; set; }
    public string? InitiatorDisplayName { get; set; }
    public string? Metadata { get; set; }
}
