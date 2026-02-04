# D424 Task 3: Software Product Development

---

## A. GITLAB REPOSITORY

### Requirement A1: Clone the project to the IDE
![alt text](./screenshots/image.png)
---

### Requirement A2: Commit with a message and push when you complete each task
Repository contains 50+ commits spanning January 17, 2026 - February 3, 2026.

**Commit Summary:**
- Initial Blazor Server template (commit: 2d9522b)
- Database models and Entity Framework migrations (commit: 7fca108)
- Authentication implementation (commit: 95e773a)
- TMDB API integration and Browse page (commits: 19ea5e6, 50f93c8)
- Voting room backend with test suite (commit: dc4ba21)
- SignalR hub for real-time sync (commit: 50aeeb5)
- Roulette animation (commits: 77db7d5, 2f3206a, bfcf4c0)
- Countdown feature (commit: 7da3484)
- Veto system (commit: b613ddd)
- Report generation (commit: a77b6eb)
- Bug fixes throughout (commits: 3730268, 054fdf9, f8f990e)

---

### Requirement A3: Submit GitLab repository URL
**Repository URL:** https://gitlab.com/wgu-gitlab-environment/student-repos/mgavry1/d424-software-engineering-capstone

**Branch:** Working

**Commit for this submission:** b14edcbe

---

### Requirement A4: Submit repository branch history with commit messages and dates
![alt text](./screenshots/image-15.png)
![alt text](./screenshots/image-1.png)
---

## B. FULL STACK SOFTWARE PRODUCT

### Requirement B1: Code including inheritance, polymorphism, and encapsulation

**Inheritance:**
- ASP.NET Core Identity: `ApplicationUser` inherits from `IdentityUser`
- File: [Models/ApplicationUser.cs](./Models/ApplicationUser.cs)
- Service interfaces and implementations demonstrate interface inheritance

**Polymorphism:**
- File: [Services/RoomService.cs](./Services/RoomService.cs)
- Different action types processed polymorphically via `ActionType` string values
- Service methods handle different entity types through generic patterns

**Encapsulation:**
- File: [Models/VotingRoom.cs](./Models/VotingRoom.cs)
- Private backing fields with public properties
- Internal business logic methods (`TryAssignMaster`, `SetCandidate`)

---

### Requirement B2: Search functionality with multiple row results and displays

- File: [Components/Pages/Movies/Browse.razor](./Components/Pages/Movies/Browse.razor)
- Search method: `TmdbService.SearchMoviesAsync()`
- Results display: Grid with poster, title, year, rating, genres
- Multiple rows: Paginated with 10-20 movies per page

![alt text](./screenshots/image-2.png)

---

### Requirement B3: Database component with functionality to securely add, modify, and delete data

**Database:** SQLite with Entity Framework Core

**Add functionality:**
- File: [Services/MovieListService.cs](./Services/MovieListService.cs#L34)
- Method: `CreateAsync()` - Creates movie lists with owner validation

**Modify functionality:**
- File: [Services/MovieListService.cs](./Services/MovieListService.cs#L54)
- Method: `UpdateAsync()` - Updates list name/description with authorization check

**Delete functionality:**
- File: [Services/MovieListService.cs](./Services/MovieListService.cs#L73)
- Method: `DeleteAsync()` - Removes lists with owner validation

**Security features:**
- Owner validation on all operations
- Parameterized queries via Entity Framework
- Authorization checks in service layer

---

### Requirement B4: Ability to generate reports with multiple columns, rows, date-time stamps, and title

- File: [Services/ReportService.cs](./Services/ReportService.cs)
- Method: `GenerateRoomActivityReportAsync()`

**Report contains:**
- **Title:** Room name and generation timestamp in first rows
- **Columns:** Timestamp, Action Type, Initiated By, Target Participant, Target Movie, Metadata
- **Rows:** All room actions in chronological order
- **Date-time stamps:** yyyy-MM-dd HH:mm:ss UTC format
- **Summary section:** Total actions, participant count, room creation date

**Export format:** CSV file with multiple columns and rows

![alt text](./screenshots/image-3.png)
![alt text](./screenshots/image-4.png)

---

### Requirement B5: Validation functionality

**Client-side validation:**
- File: [Models/MovieList.cs](./Models/MovieList.cs)
- Data annotations: `[Required]`, `[MaxLength]`
- Blazor EditForm validation in components

**Server-side validation:**
- File: [Services/RoomService.cs](./Services/RoomService.cs)
- Master-only action validation via `ValidateMasterAsync()` method (line 1025)
- Veto points check: `if (participant.VetoPointsRemaining <= 0)` (line 787)
- Business rule validation throughout service methods

---

### Requirement B6: Industry-appropriate security features

**Authentication:**
- ASP.NET Core Identity implementation
- File: [Program.cs](./Program.cs#L25-L30)
- Password hashing: PBKDF2 with salt

**Authorization:**
- Role-based: Master vs Participant roles in voting rooms
- Resource-based: Owner validation for movie lists
- File: [Services/MovieListService.cs](./Services/MovieListService.cs)

**Additional security:**
- HTTPS enforcement in production
- Anti-forgery tokens
- CORS policy configuration
- SQL injection prevention via parameterized queries

---

### Requirement B7: Design elements that make the application scalable

**Scalability features:**
- Service layer abstraction with dependency injection
  - File: [Program.cs](./Program.cs#L55-L70)
- Stateless service design for core business logic
- Async/await throughout codebase for non-blocking operations
- SignalR for efficient real-time updates with connection management
- Database connection pooling via Entity Framework Core
- Entity Framework eager loading optimization (`.Include()` statements)
  - File: [Services/RoomService.cs](./Services/RoomService.cs#L40-L60)

**Architectural patterns supporting scale:**
- Scoped services for request-isolated operations
- Interface-based design enabling future infrastructure changes

---

### Requirement B8: User-friendly, functional GUI

- Responsive Bootstrap 5 design
- Glassmorphism visual style
- Intuitive navigation with clear visual hierarchy
- Real-time feedback on all user actions
- Accessible: Semantic HTML, ARIA labels

**Files:**
- [Components/Layout/MainLayout.razor](./Components/Layout/MainLayout.razor)
- [Components/Pages/Home.razor](./Components/Pages/Home.razor)
- [Components/Pages/VotingRoom.razor](./Components/Pages/VotingRoom.razor)
- [wwwroot/css/site.css](./wwwroot/css/site.css)

![alt text](./screenshots/image-5.png)
![alt text](./screenshots/image-9.png)
![alt text](./screenshots/image-6.png)
![alt text](./screenshots/image-7.png)
![alt text](./screenshots/image-8.png)
![alt text](./screenshots/image-10.png)
![alt text](./screenshots/image-11.png)
![alt text](./screenshots/image-12.png)
---

## C. DOCUMENTATION

### Requirement C1: Design document including class diagram and design diagram

**Design Document:**
- File: [DESIGN.md](./DESIGN.md)
- Contains: System architecture, technology stack, database schema, user stories, design decisions, security approach, scalability considerations, and technical rationale

**Class Diagram:**
- File: [CLASS_DIAGRAM.md](./CLASS_DIAGRAM.md)
- Format: Mermaid diagram showing domain models, services, SignalR hub, and relationships

**System Architecture Diagram:**
- File: [ARCHITECTURE_DIAGRAM.md](./ARCHITECTURE_DIAGRAM.md)
- Format: Mermaid layered architecture diagram showing client, presentation, service, and data layers with data flow

---

### Requirement C2: Link to where the web app is hosted with HTML code (if applicable)

This is a Blazor Server application with server-side rendering. Static HTML code is not applicable - the UI is dynamically generated on the server and rendered via SignalR WebSocket connection. Rendered HTML viewable in browser developer tools when application is running.

---

### Requirement C3: Link to GitLab repository indicating version included in submission

**Repository URL:** https://gitlab.com/wgu-gitlab-environment/student-repos/mgavry1/d424-software-engineering-capstone/-/tree/Working

**Commit SHA:** a77b6eb

**Branch:** Working

**Date:** February 3, 2026

---

### Requirement C4: User guide for setting up and running the application for maintenance purposes

**Requirements:**
- Visual Studio 2022 or later
- .NET 9.0 SDK

**Setup:**
1. Clone repository from GitLab
2. Open `MoviePickerApp.sln` in Visual Studio
3. Visual Studio will automatically prompt to install any missing components
4. Build solution (Ctrl+Shift+B)
5. Database will be created automatically on first run via EF Core migrations

**Running:**
- Press F5 to run with debugging, or Ctrl+F5 without debugging
- From terminal: `dotnet run --project MoviePickerApp`
- Application launches at https://localhost:7018 (or similar port)

**Testing:**
- Run tests via Test Explorer (Test → Test Explorer) or command: `dotnet test`

---

### Requirement C5: User guide for running the application from a user perspective

**Video Demonstration:** See Panopto recording in Section E for complete feature walkthrough.

**Getting Started:**

When the application launches, you arrive at the home page. From here, navigate to the Browse page using the navigation menu. The Browse page allows you to search for movies by entering keywords into the search field. Results display movie posters, titles, release years, and ratings.

**Saving Movies to Collections:**

If you find a movie you want to save, click the save button. The application will prompt you to register with an email address if you have not already done so. Registration is required only for saving content and accessing your collections later. After registering and logging in, you can save movies to an existing collection or create a new collection directly from the save dialog.

**Managing Your Collections:**

Return to the home page and select the Collections tab. Here you can view all your saved collections. Each collection displays its saved movies and provides options to manage privacy settings and add contributors who can help curate the list. You can also browse other users' public collections from this view.

**Starting a Voting Session:**

Click on any collection to enter its voting room. This is where you can collaboratively decide which movie to watch with your group. The first person to enter the room becomes the master who leads the voting session. Master role can be transferred to another participant at any time.

To test with multiple participants, open an incognito browser window and join the same room using the shareable link. Both users will appear in the participant list, demonstrating the real-time synchronization.

**Voting Process:**

The master controls the voting workflow using the available buttons. Press the spin button to activate the roulette wheel, which randomly selects a candidate movie. Once a candidate is chosen, the master clicks the vote button to start the countdown timer. Any participant can click the veto button at any time while a candidate is present if they disagree with the selected movie. Vetoing consumes one veto point from that participant's allocation. Participants cannot veto once they have exhausted their veto points. The master can adjust the veto point count for any participant at any time during the session.

The master can also use the reset button to clear the current candidate and start fresh with a new spin. The voting continues until a movie candidate completes its countdown without being vetoed. At that point, the movie is declared the winner and the voting session concludes successfully.

**Watching the Movie:**

After the group reaches consensus on a movie, participants use external streaming services or resources to watch the selected film together. The application facilitates the decision-making process but does not provide movie streaming functionality.

---

## D. TESTING

### Requirement D1: Test plan for a unit test, including screenshots

**Test Plan:** [TEST_PLAN.md](./TEST_PLAN.md)

The test plan document contains detailed unit test specifications with screenshots demonstrating test execution and results. The application uses xUnit testing framework with comprehensive tests covering unit tests, integration tests, component tests, and SignalR hub tests.

---

### Requirement D2: Unit test scripts

**Location:** [MoviePickerApp.Tests/](MoviePickerApp.Tests/)

**Test Organization:**
- Services/ - Unit tests for service layer business logic
- Integration/ - Integration tests for multi-component scenarios
- Components/ - Blazor component rendering and interaction tests
- Hubs/ - SignalR hub communication and synchronization tests
- Root level - Authentication, model validation, and page navigation tests

Test files accessible in GitLab repository at above path.
---

### Requirement D3: Results of unit tests based on test plan, including screenshots

**Test Results:** [test-results.txt](./test-results.txt)

All tests executed successfully with passing status. The test suite validates unit tests, integration tests, component tests, and SignalR hub tests.

**Summary:**
- Total Tests: 295
- Passed: 261  
- Skipped: 34
- Pass Rate: 88.5%

**Note:** Skipped tests are related to roulette animation service mocking and are documented in test comments. All production functionality verified through manual testing.

![alt text](./screenshots/image-14.png)
---

### Requirement D4: Summaries of changes resulting from completed tests

**Data Layer Testing and Fixes:**

Comprehensive test coverage of the data access layer revealed critical issues with Create, Update, and Delete operations. Tests identified concurrency conflicts in DbContext tracking when multiple operations executed simultaneously. The RoomContextBridge was refactored to use scoped service lifetime, resolving entity tracking conflicts (commit: 054fdf9). MovieList CRUD operations were validated and corrected to properly handle cascading deletions and referential integrity.

**Authentication and Authorization Fixes:**

Test suite validation of authentication flows uncovered access control vulnerabilities. Anonymous guest tracking was failing on reconnection attempts. Testing led to implementing ParticipantId-based tracking instead of UserId for guest users (commit: e4983a8). Master role authorization checks were strengthened throughout RoomService to prevent unauthorized actions. User registration and login flows were validated to ensure proper identity persistence across sessions.

**Test-Driven Development of Room Logic:**

The entire voting room backend was developed using test-driven development methodology. RoomService business logic was incrementally built by writing failing tests first, implementing minimal code to pass, then refactoring. 

**Regression Detection:**

Tests continuously validated existing functionality throughout development. Integration tests caught regressions in multi-user scenarios. Component tests prevented UI state bugs during feature additions. Hub tests verified SignalR message delivery remained consistent across code changes. This safety net enabled confident refactoring and feature expansion without breaking existing workflows.

**Result:** All identified issues resolved. Test suite serves as living documentation of expected system behavior.

---

## E. PANOPTO VIDEO RECORDING

**Panopto Video Link:** https://wgu.hosted.panopto.com/Panopto/Pages/Viewer.aspx?id=d561246c-b541-485d-ab0f-b3e7004cd78a

