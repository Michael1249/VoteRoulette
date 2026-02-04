# Class Diagram: Movie Picker Application

```mermaid
classDiagram
    %% Core Identity
    class ApplicationUser {
        +string Id
        +string DisplayName
        +DateTime CreatedAt
        +ICollection~MovieList~ OwnedLists
    }
    
    %% Movie List Domain
    class MovieList {
        +Guid ListId
        +string OwnerId
        +string Title
        +string Description
        +DateTime CreatedAt
        +DateTime UpdatedAt
        +bool IsPublic
        +ApplicationUser Owner
        +ICollection~MovieListItem~ MovieListItems
        +VotingRoom VotingRoom
    }
    
    class Movie {
        +Guid MovieId
        +string Title
        +string Description
        +string PreviewImageUrl
        +int ReleaseYear
        +string ExternalMovieId
        +string Tagline
        +int Runtime
        +double VoteAverage
        +string Genres
        +string ImdbId
        +DateTime AddedAt
        +ICollection~MovieListItem~ MovieListItems
        +ICollection~CastedVeto~ CastedVetos
    }
    
    class MovieListItem {
        +Guid MovieListItemId
        +Guid MovieListId
        +Guid MovieId
        +DateTime AddedAt
        +int DisplayOrder
        +MovieList MovieList
        +Movie Movie
    }
    
    %% Voting Room Domain
    class VotingRoom {
        +Guid RoomId
        +Guid ListId
        +string RoomCode
        +DateTime CreatedAt
        +DateTime LastActivityAt
        +bool IsActive
        +MovieList List
        +ICollection~RoomParticipant~ Participants
        +ICollection~CastedVeto~ CastedVetos
        +ICollection~RoomAction~ RoomActions
    }
    
    class RoomParticipant {
        +Guid ParticipantId
        +Guid RoomId
        +string UserId
        +string DisplayName
        +bool IsMaster
        +int VetoPointsRemaining
        +DateTime JoinedAt
        +VotingRoom Room
        +ApplicationUser User
        +ICollection~CastedVeto~ CastedVetos
        +ICollection~RoomAction~ InitiatedActions
    }
    
    class CastedVeto {
        +Guid VetoId
        +Guid RoomId
        +Guid ParticipantId
        +Guid MovieId
        +DateTime VetoedAt
        +bool IsPreemptive
        +string CandidateStateAtVeto
        +bool IsActive
        +DateTime RefundedAt
        +VotingRoom Room
        +RoomParticipant Participant
        +Movie Movie
    }
    
    class RoomAction {
        +Guid ActionId
        +Guid RoomId
        +string ActionType
        +Guid InitiatedBy
        +Guid TargetParticipantId
        +Guid TargetMovieId
        +DateTime OccurredAt
        +string Metadata
        +VotingRoom Room
        +RoomParticipant Initiator
    }
    
    class GuestSession {
        +Guid SessionId
        +string DisplayName
        +DateTime CreatedAt
        +DateTime ExpiresAt
        +DateTime LastActivityAt
    }
    
    %% Service Layer
    class IRoomService {
        <<interface>>
        +GetRoomStateAsync(roomId) Task~RoomState~
        +JoinRoomAsync(roomId, displayName, userId, connectionId) Task~RoomState~
        +LeaveRoomAsync(roomId, participantId, connectionId) Task~RoomState~
        +SpinWheelAsync(roomId, participantId) Task~RoomState~
        +CastVetoAsync(roomId, participantId, movieId) Task~RoomState~
        +FinalizeWinnerAsync(roomId, participantId) Task~RoomState~
        +TransferMasterAsync(roomId, fromParticipantId, toParticipantId) Task~RoomState~
    }
    
    class RoomService {
        -ApplicationDbContext _context
        -IRoomConnectionService _connectionService
        -IRoomNotificationService _notificationService
        -IRouletteAnimationService _animationService
        +GetRoomStateAsync(roomId) Task~RoomState~
        +JoinRoomAsync(roomId, displayName, userId, connectionId) Task~RoomState~
        +LeaveRoomAsync(roomId, participantId, connectionId) Task~RoomState~
        +SpinWheelAsync(roomId, participantId) Task~RoomState~
        +CastVetoAsync(roomId, participantId, movieId) Task~RoomState~
        +FinalizeWinnerAsync(roomId, participantId) Task~RoomState~
        +TransferMasterAsync(roomId, fromParticipantId, toParticipantId) Task~RoomState~
        -ValidateMasterAsync(roomId, participantId) Task
    }
    
    class IMovieListService {
        <<interface>>
        +GetByIdAsync(listId) Task~MovieList~
        +GetAllForUserAsync(userId) Task~List~MovieList~~
        +CreateAsync(userId, title, description) Task~MovieList~
        +UpdateAsync(listId, title, description) Task~bool~
        +DeleteAsync(listId, userId) Task~bool~
        +AddMovieAsync(listId, movieId, userId) Task~bool~
        +RemoveMovieAsync(listId, movieId, userId) Task~bool~
    }
    
    class MovieListService {
        -ApplicationDbContext _context
        +GetByIdAsync(listId) Task~MovieList~
        +GetAllForUserAsync(userId) Task~List~MovieList~~
        +CreateAsync(userId, title, description) Task~MovieList~
        +UpdateAsync(listId, title, description) Task~bool~
        +DeleteAsync(listId, userId) Task~bool~
        +AddMovieAsync(listId, movieId, userId) Task~bool~
        +RemoveMovieAsync(listId, movieId, userId) Task~bool~
    }
    
    class IMovieService {
        <<interface>>
        +SearchAsync(query) Task~List~MovieDto~~
        +GetMovieDetailsAsync(externalId) Task~MovieDetailsDto~
    }
    
    class TmdbMovieService {
        -HttpClient _httpClient
        -string _apiKey
        +SearchAsync(query) Task~List~MovieDto~~
        +GetMovieDetailsAsync(externalId) Task~MovieDetailsDto~
    }
    
    %% SignalR Hub
    class VotingRoomHub {
        -IRoomService _roomService
        -IRoomConnectionService _connectionService
        +JoinRoom(roomId, displayName) Task~RoomState~
        +LeaveRoom(roomId) Task
        +SpinWheel(roomId) Task
        +CastVeto(roomId, movieId) Task
        +FinalizeWinner(roomId) Task
        +TransferMaster(roomId, targetParticipantId) Task
        +OnDisconnectedAsync(exception) Task
    }
    
    class IVotingRoomHub {
        <<interface>>
        +ReceiveRoomState(state) Task
        +ParticipantJoined(displayName, participantId) Task
        +ParticipantLeft(displayName, participantId) Task
        +ReceiveError(message, action) Task
        +SpinStarted() Task
        +SpinCompleted(movieId) Task
        +CountdownStarted(duration) Task
    }
    
    %% Database Context
    class ApplicationDbContext {
        +DbSet~MovieList~ MovieLists
        +DbSet~Movie~ Movies
        +DbSet~MovieListItem~ MovieListItems
        +DbSet~VotingRoom~ VotingRooms
        +DbSet~RoomParticipant~ RoomParticipants
        +DbSet~CastedVeto~ CastedVetos
        +DbSet~RoomAction~ RoomActions
        +DbSet~GuestSession~ GuestSessions
        #OnModelCreating(modelBuilder) void
    }
    
    %% Relationships - Identity & Lists
    ApplicationUser "1" --> "*" MovieList : owns
    ApplicationUser "1" --> "*" RoomParticipant : can be
    
    %% Relationships - Movie Lists
    MovieList "1" --> "*" MovieListItem : contains
    MovieList "1" --> "0..1" VotingRoom : has
    Movie "1" --> "*" MovieListItem : appears in
    
    %% Relationships - Voting Rooms
    VotingRoom "1" --> "1" MovieList : tied to
    VotingRoom "1" --> "*" RoomParticipant : has
    VotingRoom "1" --> "*" CastedVeto : tracks
    VotingRoom "1" --> "*" RoomAction : logs
    
    RoomParticipant "1" --> "*" CastedVeto : casts
    RoomParticipant "1" --> "*" RoomAction : initiates
    Movie "1" --> "*" CastedVeto : receives
    
    %% Service Dependencies
    RoomService ..|> IRoomService : implements
    RoomService --> ApplicationDbContext : uses
    
    MovieListService ..|> IMovieListService : implements
    MovieListService --> ApplicationDbContext : uses
    
    TmdbMovieService ..|> IMovieService : implements
    
    VotingRoomHub --> IRoomService : depends on
    VotingRoomHub ..|> Hub~IVotingRoomHub~ : extends
    
    ApplicationDbContext --> ApplicationUser : manages
    ApplicationDbContext --> MovieList : manages
    ApplicationDbContext --> Movie : manages
    ApplicationDbContext --> MovieListItem : manages
    ApplicationDbContext --> VotingRoom : manages
    ApplicationDbContext --> RoomParticipant : manages
    ApplicationDbContext --> CastedVeto : manages
    ApplicationDbContext --> RoomAction : manages
    ApplicationDbContext --> GuestSession : manages
```
