# System Architecture Diagram: Movie Picker Application

```mermaid
graph TB
    subgraph "Client Layer"
        Browser[Web Browser]
        Blazor[Blazor Components<br/>Interactive Server Mode]
        JS[JavaScript<br/>Roulette Animation]
    end
    
    subgraph "Presentation Layer - ASP.NET Core"
        Pages[Razor Pages/Components<br/>Home, Browse, VotingRoom]
        SignalRClient[SignalR Client]
    end
    
    subgraph "Communication Layer"
        VotingHub[VotingRoomHub<br/>Real-time Coordination]
        ConnectionSvc[RoomConnectionService<br/>Presence Tracking]
    end
    
    subgraph "Service Layer - Business Logic"
        RoomSvc[RoomService<br/>Voting Operations]
        ListSvc[MovieListService<br/>List Management]
        TmdbSvc[TmdbMovieService<br/>Movie Search]
        GuestSvc[GuestIdentityService<br/>Anonymous Sessions]
        DisplaySvc[DisplayNameService<br/>Unique Names]
        ReportSvc[ReportService<br/>CSV Generation]
    end
    
    subgraph "Data Access Layer"
        EFCore[Entity Framework Core<br/>ORM]
        Identity[ASP.NET Core Identity<br/>Authentication]
    end
    
    subgraph "Data Storage"
        SQLite[(SQLite Database<br/>Application Data)]
    end
    
    subgraph "External Services"
        TMDB[The Movie Database API<br/>Movie Metadata]
    end
    
    %% Client to Presentation
    Browser -->|HTTP/HTTPS| Pages
    Browser -->|WebSocket| SignalRClient
    Blazor -.->|Renders| Pages
    JS -.->|Animation| Blazor
    
    %% Presentation to Communication
    SignalRClient <-->|Real-time Events| VotingHub
    Pages -->|User Actions| VotingHub
    
    %% Communication Layer
    VotingHub -->|Orchestrates| RoomSvc
    VotingHub -->|Tracks| ConnectionSvc
    
    %% Service Layer Interactions
    RoomSvc -->|Uses| DisplaySvc
    RoomSvc -->|Uses| GuestSvc
    RoomSvc -->|Generates| ReportSvc
    Pages -->|CRUD Operations| ListSvc
    Pages -->|Search Movies| TmdbSvc
    
    %% Data Access
    RoomSvc -->|Query/Update| EFCore
    ListSvc -->|Query/Update| EFCore
    GuestSvc -->|Query/Update| EFCore
    DisplaySvc -->|Query| EFCore
    ReportSvc -->|Query| EFCore
    Pages -->|Authenticate| Identity
    
    %% Database
    EFCore -->|Read/Write| SQLite
    Identity -->|User Data| SQLite
    
    %% External API
    TmdbSvc -->|HTTP GET| TMDB
    
    %% Styling
    classDef client fill:#2196f3,stroke:#1565c0,stroke-width:2px,color:#fff
    classDef presentation fill:#ff9800,stroke:#e65100,stroke-width:2px,color:#fff
    classDef communication fill:#9c27b0,stroke:#6a1b9a,stroke-width:2px,color:#fff
    classDef service fill:#4caf50,stroke:#2e7d32,stroke-width:2px,color:#fff
    classDef data fill:#ffc107,stroke:#f57f17,stroke-width:2px,color:#fff
    classDef storage fill:#f44336,stroke:#c62828,stroke-width:2px,color:#fff
    classDef external fill:#009688,stroke:#00695c,stroke-width:2px,color:#fff
    
    class Browser,Blazor,JS client
    class Pages,SignalRClient presentation
    class VotingHub,ConnectionSvc communication
    class RoomSvc,ListSvc,TmdbSvc,GuestSvc,DisplaySvc,ReportSvc service
    class EFCore,Identity data
    class SQLite storage
    class TMDB external
```

## Architecture Overview

The system follows a layered architecture pattern with clear separation of responsibilities across seven distinct layers. The client layer consists of the user's web browser which hosts Blazor server-rendered components and JavaScript for handling roulette animations. The presentation layer contains Razor pages that compose the user interface and a SignalR client that maintains WebSocket connections for real-time communication.

The communication layer is built around a SignalR hub that coordinates real-time voting sessions across all connected participants. This layer also includes a connection service that tracks participant presence and handles reconnection scenarios when users refresh their browsers or lose connectivity. The service layer encapsulates all business logic through dedicated services for voting operations, list management, movie search, guest session handling, and report generation.

Data access is handled through Entity Framework Core which serves as the object-relational mapper between the application and the database. ASP.NET Core Identity provides authentication services for registered users while supporting optional registration through the guest identity system. All application data including users, movie lists, voting rooms, and action logs are persisted in a SQLite database. External movie data is retrieved from The Movie Database API which provides search capabilities and detailed metadata for movies.

---

## Key Data Flows

### Movie Search Flow
1. User enters search query in Browse page
2. Component calls TmdbMovieService
3. Service sends HTTP request to TMDB API
4. Results returned and displayed in grid

### Voting Room Flow
1. User triggers wheel spin in VotingRoom component
2. Component calls VotingRoomHub method via SignalR
3. Hub invokes RoomService to update state
4. RoomService updates database via Entity Framework
5. Hub broadcasts state change to all connected participants
6. All clients receive update and re-render UI

### Guest Participation Flow
1. Guest user joins room without registration
2. GuestIdentityService creates temporary session
3. DisplayNameService validates unique name
4. RoomService adds participant to room
5. Guest receives full voting capabilities
