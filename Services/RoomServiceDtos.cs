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
    public bool IsCandidateVetoed { get; set; }
    public string? VetoedByDisplayName { get; set; }
    public Guid? VetoedByParticipantId { get; set; }
    public bool IsWinner { get; set; }
    public bool IsCountdownActive { get; set; }
    public DateTime? CountdownEndsAt { get; set; }
    public int CountdownDurationSeconds { get; set; } = 30;
    public int DefaultVetoPoints { get; set; }
    public List<RoomActionDto> RecentActions { get; set; } = new();
    
    /// <summary>
    /// All movies available in the list for roulette display.
    /// CRITICAL: Ordered deterministically (by AddedAt) for animation sync across clients.
    /// </summary>
    public List<RoomMovieDto> AvailableMovies { get; set; } = new();
    
    /// <summary>
    /// Current roulette position as floating-point index.
    /// 0 = first movie centered, 1 = second movie centered, 1.5 = between movies 1 and 2.
    /// Wraps using modulo for infinite cyclic scrolling.
    /// Updated by server and broadcast to all clients for synchronization.
    /// </summary>
    public double RoulettePosition { get; set; } = 0.0;
    
    /// <summary>
    /// Timestamp when RoulettePosition was last updated (UTC).
    /// Used to calculate animation velocity for smooth interpolation.
    /// </summary>
    public DateTime RoulettePositionUpdatedAt { get; set; } = DateTime.UtcNow;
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
/// Movie details for current candidate and roulette display.
/// </summary>
public class RoomMovieDto
{
    public Guid MovieId { get; set; }
    public string Title { get; set; } = string.Empty;
    public int? ReleaseYear { get; set; }
    public string? PosterPath { get; set; }
    public string? Genres { get; set; }
    public int? Runtime { get; set; }
    public string? Tagline { get; set; }
    public string? Overview { get; set; }
    public decimal? VoteAverage { get; set; }
    public string? ImdbId { get; set; }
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
