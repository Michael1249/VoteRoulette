# Design Document: Movie Picker Group Voting Application

**Project:** Movie Picker - Group Decision Application  
**Course:** WGU D424 Software Engineering Capstone  
**Date:** February 3, 2026  
**Status:** Final Submission Version

## Document History

This design document represents the final system architecture at the time of project submission. During development, multiple requirement documents were created for different features as the application evolved. Some features were reworked and requirements were refined based on implementation learnings and testing outcomes. This document consolidates the final design decisions and technical specifications relevant to the submitted application.

---

## 1. Project Overview

### 1.1 Business Problem

Friend groups often experience decision paralysis when choosing movies to watch together. Traditional voting methods lead to lengthy debates, veto battles, and dissatisfaction among participants. The process lacks structure, fairness, and entertainment value.

### 1.2 Solution

Movie Picker is a web-based group voting application that gamifies the movie selection process through a roulette-style wheel mechanism. The application provides structured voting sessions with fair veto systems, role-based permissions, and real-time synchronization across all participants. Users can browse movies from The Movie Database, create shared lists, and host interactive voting rooms that make group decisions engaging rather than argumentative.

### 1.3 Core Value Proposition

The application transforms group movie selection from a frustrating experience into an entertaining event by providing structure, fairness, and gamification. The wheel-spinning mechanism creates anticipation and excitement while the veto system ensures everyone has a voice in the final decision.

### 1.4 Registration and Access Philosophy

The application is designed to reduce friction and maximize accessibility. Core functionality is available without registration to encourage immediate participation and exploration. Users can join voting rooms, participate in voting sessions, search for movies, and view public collections as guests without creating an account. Registration is only required for persistence operations such as creating and managing movie lists, owning voting rooms, and maintaining personalized collections across sessions. This approach balances ease of access with the need for accountability in content management.

---

## 2. User Stories and Requirements

### User Story 1: Browse and Save Movies (Requires Registration)

**As a** movie enthusiast  
**I want to** search for movies and save them to custom lists  
**So that** I have organized collections ready for group voting sessions

**Acceptance Criteria:**
- Any user can search The Movie Database by title without registration
- Search results display movie posters, titles, release years, ratings, and genres for all users
- Registered users can save movies to existing lists via bookmark dropdown
- Registered users can create new lists during the save process
- Multiple lists can be selected for the same movie simultaneously
- Guest users see search results but cannot save to lists without registering

### User Story 2: Create and Join Voting Rooms (Join Without Registration)

**As a** group organizer  
**I want to** create a voting room from my movie list  
**So that** friends can join and participate in movie selection

**Acceptance Criteria:**
- Registered users can create a room by clicking on a movie list tile
- Room generates a unique shareable link automatically
- Any user can join the room using the shareable link without registration
- Both registered users and guests can participate without barriers
- Guest users choose a display name when joining

### User Story 3: Participate in Voting Sessions (No Registration Required)

**As a** voting room participant  
**I want to** spin the roulette wheel and veto movies I dislike  
**So that** I have a fair chance at selecting a movie everyone will enjoy

**Acceptance Criteria:**
- Any participant can see a scrolling roulette of movie posters from the list
- Any participant can trigger the wheel spin animation
- Wheel spins through all movies and selects one as the candidate
- Each participant has three veto points per session regardless of registration status
- Any participant can veto the current candidate by spending one point
- Vetoed movies are visually marked and remain vetoed for the session
- Guest participants have full voting capabilities equal to registered users

### User Story 4: Manage Room as Master (Registration Not Required for Role)

**As a** room master (first participant or assigned)  
**I want to** control room actions and finalize the winner  
**So that** I can guide the session toward a successful conclusion

**Acceptance Criteria:**
- First participant to join a room automatically becomes master regardless of registration
- Master can transfer the master role to another participant
- Master can grant additional veto points to specific participants
- Master can cancel the current candidate selection
- Master can finalize the current candidate as the winner
- Winner status triggers a countdown timer before room closure
- Guest users can be masters with full control capabilities

---

## 3. Functional Requirements

### 3.1 Guest User Capabilities (No Registration Required)

- Search movies via TMDB API with full search functionality
- View search results with complete movie metadata
- Browse public movie lists created by registered users
- Join voting rooms using shareable links
- Participate in voting sessions with spin and veto actions
- Serve as room master if first to join
- Transfer master role and grant veto points when master
- View current room state and participant list
- Receive real-time updates via SignalR
- Maintain persistent identity during session via guest session tokens

### 3.2 Registered User Additional Capabilities (Registration Required)

- Create and name custom movie lists
- Add movies to owned lists from search results
- Edit list names and descriptions
- Delete owned movie lists
- Create voting rooms from owned lists
- Manage list privacy settings
- Maintain permanent display name across all rooms
- Access owned lists across multiple sessions
- View owned room history

### 3.3 Write Operations Requiring Registration

Movie list creation, movie list modification, movie list deletion, room creation from owned lists, and permanent display name registration. All read operations and participation actions are available to guest users.

---

## 4. System Architecture

### 4.1 Technology Stack

**Framework:** ASP.NET Core Blazor Server with .NET 9.0  
**UI Components:** Razor components with interactive server rendering mode  
**Authentication:** ASP.NET Core Identity with optional user registration and login  
**Database:** SQLite with Entity Framework Core for data persistence  
**Real-Time Communication:** SignalR for voting room synchronization  
**External API:** The Movie Database (TMDB) API for movie search and metadata  
**Styling:** Bootstrap 5 with custom glassmorphism CSS theme  
**Testing:** NUnit framework with 278 comprehensive tests

### 4.2 Architecture Pattern

The application follows a layered architecture pattern with clear separation of concerns.

**Presentation Layer:**
- Razor components for interactive user interface
- Client-side JavaScript for roulette animation and UI effects
- SignalR hub client for real-time state updates

**Service Layer:**
- Business logic encapsulated in service classes
- Validation and authorization rules enforced at service boundaries
- Dependency injection for loose coupling and testability

**Data Access Layer:**
- Entity Framework Core with repository pattern
- DbContext manages database connections and transactions
- Migrations for schema version control

**Communication Layer:**
- SignalR hubs broadcast state changes to connected clients
- Connection tracking service manages participant presence
- Notification service handles client-to-client messaging

### 4.3 Key Services

**RoomService:** Core business logic for voting room operations including join, spin, veto, master actions, countdown management, and winner finalization. Validates all state transitions and enforces business rules. Supports both authenticated and guest participants.

**MovieListService:** Handles creation, modification, and deletion of movie lists with owner authorization checks. Enforces registration requirement for write operations. Allows read access for all users.

**TmdbMovieService:** Integrates with The Movie Database API to search movies and retrieve detailed metadata. Available to all users without authentication. Handles API key authentication and response parsing.

**RoomConnectionService:** Tracks SignalR connections for each participant across multiple browser tabs. Manages participant presence state and connection lifecycle events. Supports both authenticated and guest connections.

**DisplayNameService:** Ensures unique display names across all rooms by validating against both registered users and active guest sessions. Prevents name collisions during room join for all user types.

**GuestIdentityService:** Manages anonymous guest sessions with persistent identities. Allows unauthenticated users to participate in voting rooms without registration. Issues temporary session tokens for guest persistence.

**RouletteAnimationService:** Coordinates roulette wheel animations and countdown timers across all connected clients. Ensures synchronized visual state for fair voting experience. Works transparently for all participant types.

---

## 5. Database Schema

### 5.1 Core Entities

**ApplicationUser:** Extends ASP.NET Core Identity user with display name property. Inherits from IdentityUser for authentication integration. Supports one-to-many relationship with owned movie lists. Optional for system participation.

**MovieList:** Collection of movies with title, description, owner, and privacy settings. Maintains one-to-one relationship with voting room. Contains metadata timestamps for creation and updates. Requires registered owner for creation.

**Movie:** Movie entity with TMDB external identifier, title, release year, genres, poster image URL, and additional metadata. Shared across all lists through many-to-many relationship. Accessible to all users.

**MovieListItem:** Junction table connecting movie lists to movies with timestamp of when movie was added. Enables many-to-many relationship between lists and movies.

**VotingRoom:** Persistent room tied to a movie list with unique identifier. Tracks room state including active status, creation timestamp, and last activity time. Contains one-to-many relationships with participants, actions, and vetoes. Accessible to all users via shareable link.

**RoomParticipant:** Participant record with display name, master role flag, and remaining veto points. Links to optional user account or operates as guest. Maintains join timestamp and connection status. Supports both authenticated and anonymous participants.

**CastedVeto:** Veto cast by a participant against a specific movie with active status flag. Contains timestamp and metadata about veto reason. Linked to both participant and movie. Available to all participant types.

**RoomAction:** Audit log entry for all room events including action type, initiating participant, target participant, target movie, timestamp, and metadata. Enables report generation and activity tracking. Records actions from all participant types.

**GuestSession:** Temporary identity for unauthenticated participants with unique display name, expiration timestamp, and persistence token. Allows returning guests to rejoin rooms after disconnection. Enables guest participation without registration.

### 5.2 Key Relationships

Movie lists have a one-to-one relationship with voting rooms. Each list can host one permanent room that remains available for future sessions. Participants have a many-to-one relationship with rooms and can cast multiple vetoes within a session. Room actions log all participant interactions with appropriate foreign key relationships for reporting. Guest sessions provide identity for participants without user accounts.

---

## 6. Real-Time Synchronization

### 6.1 SignalR Hub Architecture

The VotingRoomHub serves as the central coordination point for all real-time room operations. Clients connect to the hub using WebSocket transport with automatic fallback to Server-Sent Events or long polling. Connections support both authenticated users through ASP.NET Core Identity integration and anonymous guest users through session tokens.

### 6.2 Connection Management

When a participant joins a room, the connection identifier is mapped to their participant record in the RoomConnectionService. This allows tracking multiple browser tabs for the same participant. Disconnection events are processed through OnDisconnectedAsync with logic to differentiate between tab closure and full participant departure. Guest participants are tracked with the same fidelity as registered users.

### 6.3 State Broadcasting

All room state changes are broadcast through the SignalR hub to all connected clients in the room group. State updates include participant list changes, current candidate updates, veto status changes, countdown timer state, and master role transfers. Clients receive the full room state object for rendering updates. All participants receive identical state regardless of registration status.

### 6.4 Animation Synchronization

The RouletteAnimationService coordinates wheel spin animations across all clients. When a spin is initiated, the service broadcasts spin start events with synchronized timestamps. All clients begin animation simultaneously based on server-coordinated timing. The service tracks animation phases including spin start, deceleration, candidate selection, and completion. Animation synchronization works identically for all participant types.

---

## 7. Security and Validation

### 7.1 Authentication

The application uses ASP.NET Core Identity for optional user registration and login. Passwords are hashed using PBKDF2 algorithm with salting. Guest users can participate without authentication through session-based identity management. Guest sessions expire after a configured timeout period. Authentication is only required for list management operations.

### 7.2 Authorization

Authorization is enforced at the service layer through role-based and resource-based checks. Master-only actions are validated through the ValidateMasterAsync method in RoomService regardless of participant registration status. Movie list operations verify ownership before allowing modifications and require registered users. Room access is unrestricted for all users. List creation and modification require authentication.

### 7.3 Input Validation

All user inputs are validated through data annotations on model classes. Display names enforce maximum length constraints for both registered and guest users. Server-side validation in service methods prevents invalid state transitions such as vetoing with insufficient points or master actions by non-master participants. Validation applies equally to all user types.

### 7.4 SQL Injection Prevention

Entity Framework Core parameterized queries prevent SQL injection attacks. No raw SQL is executed with user input. LINQ queries are translated to safe parameterized database commands automatically.

---

## 8. Scalability Design

### 8.1 Service Architecture

The service layer is designed with dependency injection and interface-based abstractions. Services are registered with scoped lifetimes for request-isolated operations. Core business logic services maintain stateless designs to support horizontal scaling scenarios. Guest session management uses in-memory storage with future migration path to distributed cache.

### 8.2 Asynchronous Operations

All database operations use async/await patterns for non-blocking execution. SignalR communication is fully asynchronous. External API calls to TMDB are non-blocking. Asynchronous design maximizes thread pool utilization and request throughput.

### 8.3 Database Optimization

Entity Framework Core eager loading with Include statements reduces query round trips. Database connection pooling is managed automatically by the framework. Indexes on frequently queried columns improve lookup performance. Junction tables optimize many-to-many relationship queries.

### 8.4 Real-Time Efficiency

SignalR manages connection lifecycles efficiently with automatic reconnection support. Room groups isolate broadcast traffic to relevant participants only. Connection tracking service uses in-memory dictionaries for fast participant lookups. Message serialization uses compact JSON representations.

---

## 9. User Interface Design

### 9.1 Design Philosophy

The user interface emphasizes simplicity, clarity, and responsive feedback. The glassmorphism visual style creates modern aesthetics with translucent panels and subtle shadows. Navigation follows flat structure with minimal hierarchy. Interactive elements provide immediate visual feedback. Guest users experience the same interface quality as registered users with appropriate contextual prompts for registration-required features.

### 9.2 Key Components

**Home Dashboard:** Displays welcome message with clear navigation to primary features including browse movies, create room, and account management. Guest users see options to browse and join rooms.

**Browse Movies:** Grid layout with movie poster tiles featuring search bar, pagination controls, and save dropdown on each tile for list management. Available to all users. Guest users see registration prompt when attempting to save movies.

**Room Management:** Displays owned and public movie lists as stacked card visuals showing preview posters. Click-to-create interaction launches voting room immediately. Registered users see owned lists. All users can view public lists.

**Voting Room:** Three-section layout with roulette wheel, movie details panel, and participant visualization. Action buttons adapt based on participant role and room state. Interface is identical for registered and guest participants.

**Participant Display:** Visual representation of all participants showing who is in the room. Each participant is shown with avatar circles displaying initials, crown icon for master, and veto point indicators. All participant types are displayed equally.

### 9.3 Responsive Design

Bootstrap 5 responsive grid system ensures optimal layout across device sizes. Media queries adjust component sizing and positioning for mobile, tablet, and desktop viewports. Touch targets meet minimum size requirements for mobile interactions.

### 9.4 Accessibility

Semantic HTML5 elements provide proper document structure. ARIA labels enhance screen reader compatibility. Form inputs include associated labels. Interactive elements support keyboard navigation where applicable.

---

## 10. Testing Strategy

### 10.1 Test Coverage

The application includes comprehensive tests covering all system layers. Unit tests validate service logic in isolation using mocked dependencies. Integration tests verify database operations with in-memory databases. Component tests validate Blazor rendering behavior. Hub tests ensure SignalR synchronization correctness. Tests cover both authenticated and guest user scenarios.

### 10.2 Test Categories

**Authentication Tests:** User registration, login, password validation, and Identity integration. Guest session management.

**Model Validation Tests:** Data annotation enforcement and entity validation rules.

**Room Service Tests:** Voting room operations including join, leave, spin, veto, master actions, and state transitions. Guest participant scenarios.

**Movie List Tests:** List creation, modification, deletion with authorization checks. Registration requirement enforcement.

**Connection Tracking Tests:** Participant presence management across multiple connections for all user types.

**Display Name Tests:** Unique name validation and collision prevention for registered users and guests.

**Guest Identity Tests:** Anonymous session management and persistence. Guest rejoin scenarios.

**Hub Integration Tests:** SignalR connection lifecycle and message broadcasting for mixed participant types.

**Component Tests:** Blazor component rendering and interaction logic.

### 10.3 Bug Fixes Driven by Testing

Testing identified and resolved critical issues including candidate reset on spin cancellation, master role loss during reconnection, veto persistence across multiple spins, database context leakage in concurrent operations, and guest rejoin failures after disconnection.

---

## 11. External API Integration

### 11.1 The Movie Database (TMDB)

The application integrates with TMDB API for movie search and metadata retrieval. API key authentication is configured through application settings. Search queries return paginated results with poster images, titles, release dates, ratings, and genre information. API access is available to all users without authentication requirement.

### 11.2 Search Implementation

The TmdbMovieService encapsulates all TMDB communication. Search queries are URL-encoded and sent as HTTP GET requests. Response JSON is deserialized into MovieDto objects for display. Error handling includes timeout protection and fallback behavior for failed requests. Service does not require user authentication.

### 11.3 Movie Details

Detailed movie information is fetched on-demand when movies are selected as candidates. Details include full overview text, tagline, runtime, vote average, genre list, and IMDB identifier. Poster images are fetched from TMDB CDN with appropriate size parameters. Available to all room participants.

---

## 12. Deployment and Configuration

### 12.1 Environment Configuration

Application settings are managed through appsettings.json with environment-specific overrides. Connection strings configure database location. TMDB API key is stored securely in configuration. Logging levels are adjustable per environment.

### 12.2 Database Migrations

Entity Framework Core migrations manage schema evolution. Initial migration creates all required tables with proper relationships and indexes. Migrations are applied automatically on application startup during development.

### 12.3 Build and Deployment

The application is built using .NET 9.0 SDK with dotnet build command. Tests are executed with dotnet test command for validation. Application runs on Kestrel web server with HTTPS enforcement in production. Deployment targets Azure App Service with Azure SQL Database for production or localhost with SQLite for evaluation.

---

## 13. Future Enhancements

### 13.1 Identified Improvements

List configuration interface for detailed movie management. List sharing and collaboration features. Advanced filtering options in movie search. Room history and statistics dashboard. Mobile-optimized touch interactions. Keyboard navigation for accessibility. Redis caching for improved performance. SignalR backplane for multi-server deployments. Guest account conversion to registered accounts with data migration.

### 13.2 Technical Debt

Some areas identified for refactoring include connection tracking service scalability, animation state management complexity, guest session storage migration to distributed cache, and test suite execution time optimization. Code comments and documentation could be expanded for maintainability.

---

## 14. Technical Decisions Summary

**Blazor Server over Blazor WebAssembly:** Chosen for real-time SignalR integration, reduced initial payload size, and server-side security validation.

**SQLite over SQL Server:** Selected for simplified deployment, zero-configuration development, and evaluation portability while maintaining production SQL Server compatibility.

**Service layer pattern:** Implemented for testability, business logic encapsulation, and clear separation from presentation concerns.

**Scoped service lifetimes:** Used for request-isolated operations with proper database context management and dependency injection.

**SignalR for real-time sync:** Chosen for efficient bidirectional communication, automatic reconnection handling, and cross-platform browser support.

**TMDB API integration:** Provides comprehensive movie data, high-quality poster images, and reliable metadata without local storage overhead.

**Guest session support:** Enables frictionless participation without registration barriers while maintaining identity across disconnections. Core design principle to maximize accessibility.

**Optional registration model:** Registration required only for persistence operations (list management). Core features available to all users. Reduces friction while maintaining data ownership accountability.

---

## Document Conclusion

This design document captures the final system architecture and technical decisions for the Movie Picker application as submitted for WGU D424 Software Engineering Capstone. The application successfully demonstrates full-stack web development skills including authentication, database design, real-time synchronization, external API integration, comprehensive testing, and responsive user interface implementation. The optional registration model balances accessibility with accountability by allowing immediate participation while requiring registration only for content management operations.
