# Gomoku AI

A full-stack **Gomoku (five-in-a-row)** web game in which a human player competes against a server-side AI with three difficulty levels. Every game and every move is stored in SQL Server, so games can be browsed, replayed move by move and summarized in a statistics dashboard.

![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![ASP.NET Core MVC](https://img.shields.io/badge/ASP.NET%20Core-MVC-512BD4)
![Entity Framework Core](https://img.shields.io/badge/EF%20Core-8-6C3483)
![SQL Server](https://img.shields.io/badge/SQL%20Server-LocalDB-CC2927?logo=microsoftsqlserver&logoColor=white)
![JavaScript](https://img.shields.io/badge/JavaScript-Fetch%20API-F7DF1E?logo=javascript&logoColor=black)
![Bootstrap](https://img.shields.io/badge/Bootstrap-5-7952B3?logo=bootstrap&logoColor=white)
![Tests](https://img.shields.io/badge/tests-78%20passing-2EA44F)

<p align="center">
  <img src="docs/screenshots/board-hard.png" alt="Gomoku board during a game against the Hard AI" width="720">
</p>

---

## Table of Contents

- [Overview](#overview)
- [Main Features](#main-features)
- [Technology Stack](#technology-stack)
- [System Architecture](#system-architecture)
- [Client–Server Communication](#clientserver-communication)
- [Database Design](#database-design)
- [AI Engine](#ai-engine)
- [User Registration and Authentication](#user-registration-and-authentication)
- [Game History, Replay and Statistics](#game-history-replay-and-statistics)
- [Security](#security)
- [Screenshots](#screenshots)
- [Getting Started](#getting-started)
- [Automated Tests](#automated-tests)
- [Verification Status](#verification-status)
- [Project Structure](#project-structure)
- [Known Limitations](#known-limitations)
- [Future Improvements](#future-improvements)
- [Presentation](#presentation)
- [Contributors](#contributors)

---

## Overview

Gomoku is played on a **15 × 15** board. The human player places **X** and the AI places **O**. The first side to line up **five consecutive symbols** horizontally, vertically or diagonally wins; if the board fills up with no winner, the game is a draw.

The project was built as an academic course project. It demonstrates a complete **client–server web application**:

- The **browser** renders the board and sends each move asynchronously with the Fetch API, with no page reloads.
- The **ASP.NET Core MVC server** is the single source of truth: it rebuilds the board from the stored moves, validates the move, checks for a winner, computes the AI's reply and returns the updated board as JSON.
- **Entity Framework Core** saves users, games, every individual move and final results to **SQL Server**.

## Main Features

| Area | What is implemented |
|---|---|
| Gameplay | 15 × 15 board, human (X) vs. AI (O), five-in-a-row win detection in all four directions, draw detection, "New Game" button |
| AI | Three difficulty levels (**Easy**, **Medium**, **Hard**), all computed on the server in C# |
| Persistence | Every game and every move is saved to SQL Server through EF Core; finished games get a result record |
| History | Table of the player's saved games with difficulty, status, winner, move count and timestamps |
| Replay | Step-by-step replay of a saved game (next, previous, restart, show full game) |
| Statistics | The player's total games, wins, AI wins, draws, active games, total moves, win rate and last five games |
| Accounts | Registration and login with salted password hashes, cookie authentication, logout, and guest play without an account |
| Security | Server-authoritative board, per-player access control, anti-forgery tokens, login rate limiting, hardened cookies |
| Tests | 78 automated unit and integration tests (xUnit) |
| Help page | "Rules & AI" page explaining the game rules and the AI levels |

## Technology Stack

| Layer | Technologies |
|---|---|
| Backend | C#, **.NET 8**, **ASP.NET Core MVC**, dependency injection, ASP.NET Core Session |
| Data access | **Entity Framework Core 8** (code-first, migrations), SQL Server provider |
| Database | **SQL Server** (configured for SQL Server Express **LocalDB** by default) |
| Security | Cookie authentication, `PasswordHasher<TUser>` (salted PBKDF2 hashes), anti-forgery tokens, `Microsoft.AspNetCore.RateLimiting` |
| Frontend | Razor views, HTML5, CSS3, **Bootstrap 5**, vanilla **JavaScript** with the **Fetch API** |
| Testing | **xUnit v3**, `WebApplicationFactory` (in-process integration tests), EF Core in-memory provider |
| Tooling | Visual Studio 2022, EF Core CLI / Package Manager Console |

## System Architecture

The application follows the **Model–View–Controller** pattern, with the game logic moved out of the controllers into dedicated services that ASP.NET Core injects as scoped dependencies.

```mermaid
flowchart LR
    subgraph Browser["Browser (client)"]
        V["Razor views<br/>Bootstrap UI"]
        JS["game.js / replay.js<br/>Fetch API"]
    end

    subgraph Server["ASP.NET Core MVC (server)"]
        C1["GamesController<br/>Board · History · Replay"]
        C2["MovesController<br/>MakeMove (JSON API)"]
        C3["AccountController<br/>Register · Login · Logout"]
        C4["StatisticsController"]
        S1["AIService<br/>Easy · Medium · Hard"]
        S2["WinCheckerService<br/>five-in-a-row"]
        S3["GameService<br/>games · moves · ownership"]
        DB[("AppDbContext<br/>EF Core")]
    end

    SQL[("SQL Server")]

    V --> C1 & C3 & C4
    JS -- "POST /Moves/MakeMove (JSON + anti-forgery header)" --> C2
    C2 --> S1 & S2 & S3
    C1 --> S3
    C4 --> S3
    C3 --> DB
    S3 --> DB
    DB --> SQL
```

| Component | Responsibility |
|---|---|
| `GamesController` | Shows the board, plus the player's history and replay pages |
| `MovesController` | JSON endpoint that processes one full turn (player move, then AI move); creates the game on the first move |
| `AccountController` | Registration, login and logout |
| `StatisticsController` | Aggregates the player's games with EF Core `CountAsync` queries |
| `AIService` | Chooses the AI move for the selected difficulty |
| `WinCheckerService` | Detects five consecutive symbols horizontally, vertically or diagonally |
| `GameService` | Creates games, rebuilds boards from stored moves, saves moves with sequential move numbers, finishes games, and restricts every query to the current player's games |
| `PlayerIdentity` | Identifies the current player: the signed-in user and/or the games this browser session started as a guest |
| `AppDbContext` | EF Core context that defines the tables, keys and relationships |

## Client–Server Communication

The board is rendered once by Razor. After that, each click is handled asynchronously:

```mermaid
sequenceDiagram
    participant U as Player
    participant B as Browser (game.js)
    participant M as MovesController
    participant G as GameService
    participant A as AIService
    participant W as WinCheckerService
    participant D as SQL Server

    U->>B: Click empty cell (row, col)
    B->>M: POST /Moves/MakeMove {gameId, row, col, difficulty} + anti-forgery header
    M->>M: Validate token, JSON and cell range
    alt First move (no gameId)
        M->>G: CreateGameAsync(difficulty)
    else Existing game
        M->>G: GetOwnedGameAsync(gameId) (404 if not the player's game)
    end
    M->>G: GetBoardAsync(gameId)
    G->>D: SELECT GameMoves
    M->>M: Reject if the game is over (409) or the cell is taken
    M->>G: SaveMoveAsync(X)
    M->>W: HasWinner(board, "X")?
    alt Player wins / board full
        M->>G: FinishGameAsync(...)
    else Game continues
        M->>A: GetMove(board, game.Difficulty)
        M->>G: SaveMoveAsync(O)
        M->>W: HasWinner(board, "O")?
    end
    M-->>B: JSON {gameId, board, gameOver, winner, message}
    B->>U: Re-render board and status (no page reload)
```

**Request.** The board is *not* sent; the server rebuilds it from the stored moves:

```jsonc
// Header: RequestVerificationToken: <anti-forgery token from the page>
{ "gameId": 5, "row": 7, "col": 8, "difficulty": "Hard" }   // gameId is null on the first move
```

**Response**

```jsonc
{ "gameId": 5, "board": [["", "X", ...], ...], "gameOver": false, "winner": "None",
  "message": "AI placed O at row 6, column 7. Your turn." }
```

| Situation | Response |
|---|---|
| Malformed JSON, cell outside the 15 × 15 grid, unsupported difficulty | **400 Bad Request** |
| Missing or invalid anti-forgery token | **400 Bad Request** |
| Game does not exist or belongs to another player | **404 Not Found** |
| Game already finished | **409 Conflict** (with the final board) |
| Occupied cell | 200 with the message "This cell is already used." |

Moves for the same game are processed one at a time, so a fast double click cannot place two stones.

## Database Design

The schema is created with an EF Core code-first migration (`Migrations/20260616205426_InitialCreate`).

```mermaid
erDiagram
    Users ||--o{ Games : plays
    Users ||--o| PlayerStats : has
    Games ||--o{ GameMoves : contains
    Games ||--o| GameResults : "ends with"

    Users {
        int Id PK
        nvarchar FullName
        nvarchar Email UK "unique index"
        nvarchar PasswordHash
        datetime2 CreatedAt
    }
    Games {
        int Id PK
        int UserId FK
        datetime2 StartedAt
        datetime2 FinishedAt "nullable"
        nvarchar Status "Active / Finished / Draw"
        nvarchar Winner "None / Player / AI / Draw"
        nvarchar Difficulty "Easy / Medium / Hard"
    }
    GameMoves {
        int Id PK
        int GameId FK
        int Row
        int Col
        nvarchar Symbol "X or O"
        int MoveNumber
        datetime2 CreatedAt
    }
    GameResults {
        int Id PK
        int GameId FK "unique"
        nvarchar Winner
        int TotalMoves
        datetime2 FinishedAt
    }
    PlayerStats {
        int Id PK
        int UserId FK "unique"
        int Wins
        int Losses
        int Draws
        int TotalGames
    }
    AISettings {
        int Id PK
        nvarchar Difficulty
        int SearchDepth
        nvarchar Description
    }
```

| Relationship | Type | Configuration |
|---|---|---|
| `User` → `Games` | one-to-many | `Games.UserId` foreign key, cascade delete |
| `Game` → `GameMoves` | one-to-many | `GameMoves.GameId` foreign key, cascade delete |
| `Game` → `GameResult` | one-to-zero-or-one | unique index on `GameResults.GameId` |
| `User` → `PlayerStats` | one-to-zero-or-one | unique index on `PlayerStats.UserId` |
| `Users.Email` | — | unique index (prevents duplicate accounts) |

`GameMoves` is the source of truth for every board: `MoveNumber` is assigned per game when a move is saved, which makes both server-side board reconstruction and move-by-move replay possible.

> **Note:** The `PlayerStats` and `AISettings` tables are part of the schema but are not yet read or written by the application. The statistics page computes its figures directly from `Games` and `GameMoves`.

## AI Engine

All AI logic lives in [`Services/AIService.cs`](GomokuAIProject/Services/AIService.cs). On an empty board the AI always takes the center cell (7, 7).

### Candidate move optimization

Instead of evaluating all 225 cells, the AI only considers **empty cells within two rows/columns of an existing stone** (a 5 × 5 neighborhood around every placed symbol). A `HashSet` removes duplicates where neighborhoods overlap. Strong Gomoku moves almost always appear near existing stones, so this keeps the search small. The candidate list is used by all three difficulty levels and by the win/block checks.

### The three difficulty levels

| Level | Strategy |
|---|---|
| **Easy** | Picks a **random candidate cell** near the existing stones. No tactical awareness. |
| **Medium** | **Reactive tactics:** (1) if the AI can win in one move, it plays it; (2) otherwise, if the player could win with their next move, it blocks that cell; (3) otherwise it plays a random nearby cell. |
| **Hard** | Applies the same win/block checks first, then **scores every candidate move heuristically** (see below) and plays the highest-scoring one. |

### Hard level: heuristic scoring

For each candidate cell, the Hard AI temporarily places an **O** there and computes:

```
total = 4 × attackScore(cell, O)          // how strong the new O line is
      + 2 × boardPotential(O)             // O's potential across all candidate cells
      − 3 × boardPotential(X)             // X's remaining potential (defense)
      − 250 000  if X would then have an immediate winning move   // danger penalty
      − 2 × bestReplyScore(X)             // strongest reply the player could make
      + centerBonus(cell)                 // max(0, 20 − Manhattan distance to center)
```

The weights favor defense: the player's potential is weighted ×3 and their best reply ×2. This is a **one-ply search with an estimate of the opponent's best reply**, not a full minimax search. On a board with more than 100 stones, the Hard AI still answers in well under a second.

### Pattern evaluation (open and closed sequences)

`EvaluateDirection` scores the line through a cell in each of the four directions. It counts consecutive identical symbols and the number of **open ends** (empty cells at either end of the line):

| Pattern | Open ends | Score |
|---|---|---|
| Five in a row | — | 500 000 |
| Four | 2 (open four) | 100 000 |
| Four | 1 (closed four) | 50 000 |
| Three | 2 (open three) | 15 000 |
| Three | 1 | 3 000 |
| Two | 2 | 800 |
| Two | 1 | 200 |
| Anything else | — | 20 |

Summing the four directions rewards moves that build several threats at once, such as a four combined with an open three. Because an open four scores much higher than a closed one, the AI prefers lines the opponent cannot easily block.

### Attack and defense in practice

- **Attack:** completing five ends the game immediately; otherwise the attack term and the O board potential push the AI toward open threes and fours.
- **Defense:** any immediate player win is blocked first. After that, the X potential, the danger penalty and the best-reply estimate steer the AI away from moves that leave the player a strong continuation. For example, the Hard AI blocks an open three before it becomes an open four (covered by a unit test).

### Win detection

[`WinCheckerService`](GomokuAIProject/Services/WinCheckerService.cs) scans the board and, from every cell holding the symbol, checks five consecutive cells in four directions: → ↓ ↘ ↙.

## User Registration and Authentication

- **Register** (`/Account/Register`) asks for full name, email, password and password confirmation. Passwords must be **at least 8 characters and contain a letter and a number**; this is enforced on the server, and the form shows the rule as a hint.
- Emails are trimmed and stored in lower case, and must be unique (checked in code and enforced by a unique database index). The address reserved for the built-in demo player cannot be registered.
- Passwords are **never stored in plain text**: they are hashed with ASP.NET Core Identity's `PasswordHasher<User>`, which produces salted PBKDF2 hashes. Hashes made with older settings are upgraded automatically at the next login.
- **Login** (`/Account/Login`) verifies the password against the stored hash. It shows the same "Invalid email or password." message whether the email or the password is wrong.
- A successful sign-in issues a new **authentication cookie** (`HttpOnly`, `SameSite=Lax`, `Secure` outside Development, 8-hour sliding expiration). The navigation bar then greets the user by name.
- **Logout** is a POST form protected by an anti-forgery token. It signs the user out and clears the session.
- **Guests** can play without an account. Their games are stored under a shared "Demo Player" account, and the browser session remembers which of those games it started, so a guest can see only their own games.

## Game History, Replay and Statistics

- **History** (`/Games/History`) lists the current player's saved games, newest first, with difficulty, status, winner, number of moves and start and finish times. Each row has a **Replay** button.
- **Replay** (`/Games/Replay/{id}`) loads the game's moves ordered by `MoveNumber` and steps through them on the client with **Next Move**, **Previous Move**, **Restart Replay** and **Show Full Game**. Other players' games return 404.
- **Statistics** (`/Statistics`) shows the player's totals for games, wins, AI wins, draws, active games and moves, plus the win rate (player wins ÷ finished games) and the five most recent games.

"The current player" means the signed-in user's games plus any games started as a guest in the same browser session.

## Security

| Protection | Implementation |
|---|---|
| Server-authoritative game state | The board is rebuilt from `GameMoves` on every move; the client sends only the cell it clicked |
| Access control | Every game query is filtered to the current player; other games return 404 |
| Game integrity | Finished games reject further moves (409); a game gets exactly one result; moves for the same game are serialized |
| Input validation | Malformed JSON, out-of-range cells and unsupported difficulties return 400; difficulty names are normalized |
| CSRF | A global `AutoValidateAntiforgeryToken` filter covers all form posts and the JSON endpoint (token sent in a request header) |
| Brute-force protection | Login and registration POSTs are rate-limited per IP address (default **5 per minute**, configurable via `Security:AuthAttemptsPerMinute`), returning HTTP 429 |
| Cookies | Authentication, session and anti-forgery cookies are `HttpOnly`, `SameSite=Lax` and `Secure` outside Development |
| Passwords | Salted PBKDF2 hashes, minimum length and complexity rules, generic login errors |
| HTTP headers | `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy`; HSTS and HTTPS redirection outside Development |
| SQL injection / XSS | All data access goes through parameterized EF Core queries; Razor HTML-encodes output |
| Secrets | No credentials in the repository; the default connection string uses Windows integrated authentication |
| Dependencies | NuGet packages pinned to patched versions; `dotnet list package --vulnerable --include-transitive` reports no known vulnerabilities |

## Screenshots

| Home | Game against the Hard AI |
|---|---|
| ![Home page](docs/screenshots/home.png) | ![Game board](docs/screenshots/board-hard.png) |

| Game history | Step-by-step replay |
|---|---|
| ![Game history](docs/screenshots/history.png) | ![Replay](docs/screenshots/replay.png) |

| Statistics | Registration |
|---|---|
| ![Statistics](docs/screenshots/statistics.png) | ![Register](docs/screenshots/register.png) |

<details>
<summary>Rules &amp; AI page</summary>

![Rules and AI explanation](docs/screenshots/rules.png)

</details>

## Getting Started

### Prerequisites

| Requirement | Notes |
|---|---|
| [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) | Both projects target `net8.0` |
| SQL Server **2016 or later** | **Windows:** SQL Server Express LocalDB, installed with Visual Studio's *ASP.NET and web development* workload. **macOS / Linux:** LocalDB is not available, so use a SQL Server instance such as the official Docker image (see below). Version 2016+ is required because EF Core 8 uses `OPENJSON` for list parameters. |
| EF Core CLI (optional) | `dotnet tool install --global dotnet-ef --version 8.*` |
| IDE (optional) | Visual Studio 2022 (17.8 or later), JetBrains Rider or VS Code |

### 1. Clone the repository

```bash
git clone https://github.com/minaabokrenat/Gomoku-AI.git
cd Gomoku-AI
```

### 2. Configure the database connection

The default connection string in `GomokuAIProject/appsettings.json` points to LocalDB with Windows integrated authentication, so it contains no passwords:

```json
"DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=GomokuAIDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
```

On **Windows with LocalDB**, no change is needed.

On **macOS or Linux**, run SQL Server in Docker and supply the connection string through **user secrets**, so that no password is ever committed:

```bash
docker run -e "ACCEPT_EULA=Y" -e "MSSQL_SA_PASSWORD=<YourStrong!Passw0rd>" \
  -p 1433:1433 -d mcr.microsoft.com/mssql/server:2022-latest

cd GomokuAIProject
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" \
  "Server=localhost,1433;Database=GomokuAIDb;User Id=sa;Password=<YourStrong!Passw0rd>;TrustServerCertificate=True"
```

You can also set the environment variable `ConnectionStrings__DefaultConnection` instead.

### 3. Create the database

```bash
cd GomokuAIProject
dotnet ef database update
```

Or, in Visual Studio: **Tools → NuGet Package Manager → Package Manager Console** → `Update-Database`.

The security changes did not alter the database schema, so an existing `GomokuAIDb` database keeps working without a new migration.

### 4. Run the application

**Visual Studio:** open `GomokuAI.sln`, set **GomokuAIProject** as the startup project, select the **https** profile and press **F5**.

**Command line:**

```bash
cd GomokuAIProject
dotnet dev-certs https --trust     # first time only
dotnet run --launch-profile https
```

Then open **https://localhost:7249** (or **http://localhost:5272** with the `http` profile).

To open the board at a specific difficulty:

```
/Games/Board?difficulty=Easy
/Games/Board?difficulty=Medium
/Games/Board?difficulty=Hard
```

### Optional configuration

| Setting | Default | Purpose |
|---|---|---|
| `Security:AuthAttemptsPerMinute` | `5` | Login/registration attempts allowed per IP address per minute |

### Platform notes

- The project was originally developed and run on **Windows** with Visual Studio and LocalDB.
- The code is cross-platform. The only Windows-specific part is the default LocalDB connection string; on macOS or Linux, point the app at another SQL Server instance as shown above.

### Pages and endpoints

| Route | Description |
|---|---|
| `/` | Home page |
| `/Games/Board?difficulty=…` | Shows the board (the game is saved with the first move) |
| `POST /Moves/MakeMove` | JSON endpoint that plays one turn |
| `/Games/History` | The player's saved games |
| `/Games/Replay/{id}` | Step-by-step replay of one of the player's games |
| `/Statistics` | The player's statistics |
| `/Home/Rules` | Game rules and AI explanation |
| `/Account/Register`, `/Account/Login` | Accounts |
| `POST /Account/Logout` | Sign out |

## Automated Tests

```bash
dotnet test GomokuAI.sln
```

The tests need no database server. Integration tests host the real application in memory with `WebApplicationFactory`, and swap only SQL Server for the EF Core in-memory provider.

| Suite | What it covers |
|---|---|
| `Unit/WinCheckerServiceTests` | Five in a row in every direction and at the board edges; four in a row, interrupted lines and wrap-around are not wins |
| `Unit/AIServiceTests` | Center opening; Medium/Hard win-in-one, block-in-one and win-before-block; Hard blocks an open three; Easy stays near existing stones; every level always picks an empty cell and never changes the board |
| `Integration/GameFlowTests` | Opening the board creates no record; first move creates the game; a client-supplied board is ignored; occupied cells; AI block and win through the API; a finished game rejects moves and has one result; simultaneous moves; replay order; per-player history and statistics; guest sessions |
| `Integration/SecurityTests` | Users and guests cannot play or replay other games; unknown games; malformed JSON; out-of-range cells; invalid difficulties; missing anti-forgery tokens on every POST; logout by GET is refused; security headers |
| `Integration/AccountTests` | Registration and sign-in with hardened cookies; hashed passwords and normalized emails; password rules; duplicate and reserved emails; generic login errors; the demo account cannot sign in; logout; rate limiting (HTTP 429) |

## Verification Status

What has been verified, and how:

| Area | Verified with | Status |
|---|---|---|
| Build (`Release`, clean clone) | .NET SDK 8.0 on macOS | ✅ 0 warnings, 0 errors |
| Dependency audit | `dotnet list package --vulnerable --include-transitive` and `--deprecated` | ✅ no known vulnerable or deprecated packages |
| Game logic, AI and win detection | Unit tests | ✅ |
| Controllers, security rules, authentication, rate limiting | Integration tests with the **EF Core in-memory database** | ✅ 78/78 tests pass |
| Real UI in a browser (gameplay, anti-forgery header, logout, guest isolation, no JavaScript errors) | Headless Chrome against the app running with the **in-memory database** | ✅ |
| Database schema | `dotnet ef migrations has-pending-model-changes` and `migrations script` (offline) | ✅ no pending changes; migration scripts to SQL Server DDL |
| Running against a **real SQL Server / LocalDB** | — | ⚠️ **Not re-verified after the security changes** |

The in-memory provider does **not** enforce foreign keys, unique indexes or SQL Server–specific SQL. The following therefore still need a check against a real SQL Server or LocalDB instance:

- `dotnet ef database update` on a fresh database, and the app running against it
- The per-player queries, which EF Core translates to `OPENJSON` on SQL Server (the generated SQL was inspected, but not executed)
- Database-level constraints, such as the unique `GameResults.GameId` index and the unique-email index
- Recovery when two guests create the shared demo player at the same moment (relies on the unique-email index)

## Project Structure

```
Gomoku-AI/
├── GomokuAI.sln
├── README.md
├── docs/
│   ├── Gomoku_AI_Final_Presentation_Detailed_Code.pptx
│   └── screenshots/
├── GomokuAIProject/
│   ├── Program.cs                 # DI, EF Core, authentication, session, anti-forgery, rate limiting
│   ├── appsettings.json           # Connection string (LocalDB, no credentials)
│   ├── Controllers/               # Account, Games, Moves, Statistics, Home
│   ├── Services/                  # AIService, GameService, WinCheckerService, PlayerIdentity
│   ├── Models/                    # User, Game, GameMove, GameResult, PlayerStats, AISettings
│   ├── ViewModels/                # LoginViewModel, RegisterViewModel
│   ├── Data/AppDbContext.cs       # EF Core context and relationships
│   ├── Migrations/                # InitialCreate migration
│   ├── Views/                     # Razor views (Home, Games, Account, Statistics, Shared)
│   └── wwwroot/                   # CSS, game.js, replay.js, Bootstrap, jQuery
└── tests/
    └── GomokuAIProject.Tests/     # xUnit unit and integration tests
```

## Known Limitations

This is an academic project. These points are known and documented, not hidden:

- **Guest games belong to the browser session.** When the session expires (60 minutes idle) or the browser's cookies are cleared, a guest can no longer open those games. Create an account to keep a permanent history.
- **Per-game move locking is in-process.** It protects a single server instance; running several instances behind a load balancer would also need a database-level guard.
- **Rate limiting is per IP address and in memory.** There is no per-account lockout, and the counters reset when the app restarts.
- **No account management features** such as email verification, password reset or account deletion.
- The `PlayerStats` and `AISettings` tables are not used yet.
- The Hard AI looks one move ahead with a reply estimate; it does not perform a deeper minimax / alpha-beta search.
- The Privacy page still contains the ASP.NET template placeholder text.
- See [Verification Status](#verification-status) for what has not yet been re-tested against a real SQL Server.

## Future Improvements

- Minimax with alpha-beta pruning for a stronger Hard level (`AISettings.SearchDepth` is already in the schema)
- Fill in `PlayerStats` for faster per-user statistics
- Unique database index on `(GameId, MoveNumber)` for multi-instance deployments
- Password reset and email confirmation
- Online two-player mode

## Presentation

The final project presentation (20 slides, with code walkthroughs of the architecture, AI and database) is available here:

**[docs/Gomoku_AI_Final_Presentation_Detailed_Code.pptx](docs/Gomoku_AI_Final_Presentation_Detailed_Code.pptx)**

The slides show the code as it was originally submitted for the course. The security changes described above came later, so some code excerpts in the slides (for example the move request that includes the board, and session-based login) differ from the current code.

GitHub does not preview `.pptx` files in the browser; use **Download raw file** to open it in PowerPoint, Keynote or Google Slides.

## Contributors

This project was designed and developed by:

| Name | GitHub |
|---|---|
| **Razan Knaani** | — |
| **Mina Abu Krenat** | [@minaabokrenat](https://github.com/minaabokrenat) |
