# CLAUDE.md

## Project Overview

Ordning is an inventory system for organizing items and locations. Locations are the core organizing concept (each with a unique, human-readable string ID, and a parent/child chain), and items live inside locations and can be moved between them. See [spec.md](spec.md) for the full requirements (must/should/could/won't), and [README.md](README.md) for running it locally and the list of domain docs.

| Component    | Technology                                                 |
|-------------|-----------------------------------------------------------|
| Backend     | .NET 10 / ASP.NET Core 10.0 / C#                          |
| Frontend    | React 19 + TypeScript + Vite + Tailwind CSS               |
| Database    | PostgreSQL (dbup migrations, auto-run at startup)         |
| API Client  | Auto-generated TypeScript types via `openapi-typescript`  |
| Data Access | Dapper + EasyReasy.Database / EasyReasy.Database.Npgsql   |
| Auth/Config | EasyReasy.EnvironmentVariables, EasyReasy.Auth            |
| Testing     | xUnit (backend), Vitest (frontend)                        |

## Git Workflow

Default branch is `master`, NOT `main`. Always use `master` for PRs and git operations.

## Build & Development Commands

### Backend
```bash
dotnet build                                  # Build entire solution (Ordning.slnx)
dotnet test Ordning.Server.Tests              # Run unit/integration tests (requires PostgreSQL)
dotnet test --filter "FullyQualifiedName~ClassName.MethodName" Ordning.Server.Tests  # Single test
```

`Directory.Build.props` sets the target framework, nullability and analysis for every project: every analyzer rule is on, and a warning fails the build. Fix what it raises. Only where a rule does not fit this code, turn it off in `.editorconfig` with the reason beside it, never with a `#pragma` or in a project file.

Tests need a PostgreSQL instance on `localhost:5432`. `setup_test_db.sh` spins one up in Docker (`postgres:14-alpine`, user/password `postgres`, db `ordning_test`).

### Frontend
```bash
cd ordning.client
npm install        # Install dependencies
npm run build      # Type-check + build
npm run lint       # Run ESLint
npm test           # Run the Vitest tests
npm run dev        # Vite dev server on port 44903 (normally started automatically by the backend via SpaProxy)
npm run codegen    # Regenerate API types from backend Swagger
```

The frontend is never started separately — the backend serves it automatically (SpaProxy on `http://localhost:44903`). The backend listens on `http://localhost:5196`. Both are plain http, with no dev certificate. `remote-claude.json` declares the same `dotnet run` as remote-claude's dev server. Port 44903 is shared by every app on the dev machine: if another holds it, ask before stopping that one, and leave the committed port as it is.

### Codegen (regenerating API types)
Swagger is only enabled in Development. After changing backend API endpoints or DTOs, start the backend in Development and regenerate:
```bash
# Terminal 1: run the backend (Development) so the Swagger JSON is served on :5196
dotnet run --project Ordning.Server

# Terminal 2: regenerate src/types/api.ts
cd ordning.client && npm run codegen
```
`npm run codegen` reads `http://localhost:5196/swagger/v1/swagger.json`.

A generated property follows its C# declaration: it may be null only where the C# type is nullable (`string?`, `ItemTakeOut?`), and the client always has it only where the C# property is `required`; any other property is optional (`name?: string`). So a DTO the client reads declares its properties `required`, as `Item` does.

### User commands
Accounts are made and their passwords reset on the server's machine, never seeded. What each command does and its exit status are in [Users.md](Ordning.Server/Users/Users.md#the-user-commands).
```bash
Ordning.Server --create-user <email> --name "<display name>" [--roles admin,write]
Ordning.Server --reset-password <email>
Ordning.Server --set-roles <email> <roles>     # comma-separated; "" clears them
```
- **Locally**: `dotnet run --project Ordning.Server -- <command>`, which takes the database from the launch profile.
- **On the host**: the installed `Ordning.Server`, with the service's environment ([Publishing](#publishing)).

## Solution Structure

```
Ordning.slnx
├── Directory.Build.props            # Build settings every project shares
├── .editorconfig                    # Code style and the analyzer rules turned off, each with its reason
├── .mcp.json                        # The MCP servers (see MCP Tools)
├── remote-claude.json               # The dev server, for remote-claude
├── Ordning.Server/                  # ASP.NET Core 10.0 API
│   ├── Auth/                        # Roles (UserRole) and what a request's token says (see Auth.md)
│   ├── ByteShelf/                   # The ByteShelf shelf: address, key, HTTP client, IShelfClient
│   ├── CommandLine/                 # Arguments and the terminal, for the user commands
│   ├── Database/                    # Migrator, DI config, the database's own id (see Database.md)
│   ├── Hosting/                     # Web host settings, services and pipeline; APP_BASE_URL, trusted proxies
│   ├── Items/                       # Items and their history: take-outs, notes, put-backs, moves (see Items.md); photos in Items/Photos (see Photos.md)
│   ├── Locations/                   # Locations domain (see Locations.md)
│   ├── Users/                       # Accounts, sessions, passkeys, user commands (see Users.md)
│   ├── Refusals/                    # The base of every domain's refusals and their kinds
│   ├── Search/                      # The page of results every domain's search answers
│   ├── Middleware/                  # Exception handling middleware, and the filter that reads a form before binding
│   ├── OpenApi/                     # Swagger schema filters
│   ├── RateLimiting/                # Rate limit policies (see RateLimiting.md)
│   ├── Migrations/                  # dbup SQL migrations (embedded resources)
│   └── Properties/                  # Launch settings
├── Ordning.Server.Tests/            # xUnit tests (requires PostgreSQL)
└── ordning.client/                  # React 19 + TypeScript + Vite + Tailwind frontend
    └── src/
        ├── components/              # UI components (reusable library in ui/)
        ├── contexts/               # React contexts (AuthContext)
        ├── hooks/                  # React hooks
        ├── lib/                    # Plain helpers (password rules, WebAuthn support)
        ├── pages/                  # Page components
        ├── services/               # API client, item photo and history requests, session, refresh and passkey clients
        ├── styles/                 # Global styles / CSS variables
        ├── test/                   # Test doubles and data for Vitest (fake server, fake WebAuthn, items)
        └── types/                  # Generated API types (api.ts)
```

Each backend domain follows: **Controllers → Services → Repositories → Models**, and keeps its refusals in `Exceptions/`. Users adds `Commands/` (the user commands); Items adds `Photos/` (storing, signing and sweeping its photos).

All `EasyReasy.*` NuGet packages are in separate repos but we own the source.

### Domain docs

A domain's rules are written once, in the `<Domain>.md` in its folder: what it stores, the rules it holds and why, its endpoints, and its part of the client.

- **Read it before changing the domain, and change it in the same commit** when what it says stops being true.
- **A new domain gets one**, linked from the README's [Documentation](README.md#documentation) list.
- **State what holds, not what changed**: no "now", "new" or "used to". Link to another doc's rule instead of repeating it.

## Architecture

### Key Patterns

- **Repository Pattern**: Repositories (data access) → Services (business logic) → Controllers (HTTP only, no business logic)
- **SOLID principles**: Dependency inversion, low coupling, one public type per file
- **Test coverage**: Aim for full unit test coverage with proper dependency injection. Integration tests run against PostgreSQL in `Ordning.Server.Tests`.
- **Convention-first**: Look at how similar features are implemented before building new ones
- **Refusals**: What a service's rules refuse (a value they do not allow, an id that names nothing, a clash with what is stored) it throws as an exception deriving from `Refusals/RefusalException`, kept in the domain's `Exceptions/`. Its `Kind` sets the HTTP status in `ExceptionHandlingMiddleware`; a controller does not catch it. A clash only the database catches (a unique index, a row gone) the repository throws as the refusal itself, not as a value to check: PostgreSQL has then ended the transaction, so nothing may carry on in it.

### Database

Sessions, transactions and what a repository may assume are in [Database.md](Ordning.Server/Database/Database.md).

- PostgreSQL with dbup migrations in `Ordning.Server/Migrations/`, run at startup.
- **Migrations**: one per feature branch, changed in place until it merges, and never changed once on `master` ([Migrations](Ordning.Server/Database/Database.md#migrations)).

### Auth

The full account and session rules are in [Users.md](Ordning.Server/Users/Users.md), and how an endpoint asks who is calling in [Auth.md](Ordning.Server/Auth/Auth.md).

- JWT-based via EasyReasy.Auth (`AddEasyReasyAuth`, issuer `ordning`). Sign-in is by email, with a password (`/api/auth/login`) or a passkey (`/api/auth/passkey`); `/api/auth/refresh` renews a session and `/api/auth/logout` ends it. No API keys.
- **One session rule**: `Users/Services/UserSessionCheck`, on every request and every refresh. What makes a session stand or end belongs there.
- **Roles**: use the `Auth/UserRole` constants, in `[Authorize(Roles = …)]` too. Roles change only through `UserService.SetRolesAsync`.
- **Passwords** go through `PasswordPolicy`, hashed via `IPasswordHasher` / `SecurePasswordHasher`.
- **Client**: `services/session.ts` alone owns the tokens.

### Key Libraries

| Library                       | Purpose                                       |
|------------------------------|-----------------------------------------------|
| EasyReasy.EnvironmentVariables | Strongly-typed env vars, validated at startup |
| EasyReasy.Auth               | JWT, rotating refresh tokens, passkeys (WebAuthn) |
| EasyReasy.Database / .Npgsql | Database session/connection layer over Npgsql; `IDbTransactionSession` where a transaction is required |
| EasyReasy.Database.Testing   | The tests' database, one transaction per test. Its major version goes with EasyReasy.Database's: upgrade both together |
| ByteShelfClient              | The ByteShelf shelf item photos are kept on   |
| Swashbuckle                  | The API document the client's types are generated from |
| Dapper                       | Query mapping extension methods               |
| dbup                         | Database migration runner                     |

`Microsoft.*` packages that track .NET stay on the major version of the target framework.

Use the `nugetdocs` MCP tool for NuGet package usage questions.

## Hard Rules — Stop and Ask

If any of these arise, **stop immediately** and ask for guidance before continuing:

1. **Architectural dead-end**: Implementation cannot be solved cleanly — explain the constraint, suggest clean alternatives
2. **Missing API types**: Frontend needs types that don't exist yet — never use `any` or manual type definitions; codegen must run first
3. **Hacky path**: Mid-implementation you realize the approach involves workarounds or quality compromises — discard and propose the clean path. No sunk cost fallacy. No "just make it work for now."

## Code Style — C#

| Rule | Detail |
|------|--------|
| Types | **Never use `var`** — always explicit types (the build enforces it) |
| Nullability | Nullable reference types enabled. No `null!` or `string.Empty` bypass (exception: test classes with good reason) |
| Null safety | Use `required` keyword or proper constructors to enforce nullability |
| File structure | One public type per file, file name matches type name |
| Return types | No tuples for public return types |
| Namespaces | Block-scoped namespaces (the build enforces it) and using statements |
| Async | Async all the way — never use `.Result()` |
| Naming | Microsoft C# conventions; prefer clear names over short ones |
| Tests | `MethodName_Scenario_ExpectedBehavior` |

## Code Style — TypeScript

- Reusable, small, focused components
- **Always use UI components from `components/ui/`** (`Button`, `Input`, `PasswordInput`, `Select`, `Textarea`, `Modal`, `ModalActions`, `ConfirmationModal`, `IconButton`, `Photo`, `PhotoPicker`, `PhotoPreview`) — never raw `<button>`, `<input>`, `<img>`, etc. If the needed component doesn't exist, stop and ask
- A titled card on a page is `components/Section`; an item in a list is `components/ItemListEntry`; a panel that needs attention, in the warning colour, is `components/WarningPanel`
- **No hardcoded colors** — define once (CSS variables in `src/styles/`) and reference from there
- **No duplicate styled elements** — extract to a reusable component
- Mobile-friendly UI is a core requirement (see spec.md)
- Run `npm run codegen` after backend API changes

## Environment Variables

Defined in `Ordning.Server/EnvironmentVariables.cs` with strong typing via EasyReasy.EnvironmentVariables. All env vars must go through this file. The web host refuses to start unless every one is set and readable; the user commands read only `DATABASE_CONNECTION_STRING`.

| Variable | What it is |
|----------|------------|
| `JWT_SECRET` | The secret access tokens are signed with; at least 32 characters |
| `DATABASE_CONNECTION_STRING` | The PostgreSQL connection string |
| `TRUSTED_PROXY_ADDRESSES` | Comma-separated IP addresses of every proxy hop in front of Kestrel, loopback included. Only they may name the client in `X-Forwarded-For`, whose address the sign-in delay counts by, and so do the rate limits for a caller who is not signed in (`Hosting/TrustedProxies`) |
| `APP_BASE_URL` | The public https origin, named by a domain, or `http://localhost:<port>` in development; every passkey is bound to its host (`Hosting/AppBaseUrl`) |
| `BYTESHELF_URL`, `BYTESHELF_SHELF`, `BYTESHELF_KEY` | The ByteShelf server, the shelf item photos are kept on, and a read-write key for it (`ByteShelf/`); the key is never logged |
| `PHOTO_URL_SIGNING_KEY` | The secret photo URLs are signed with, so a browser can load a photo without a JWT; at least 32 characters |

Local dev config: copy `Ordning.Server/Properties/launchSettings_git.json` → `launchSettings.json`. It sets them all, with `APP_BASE_URL` at the SpaProxy origin `http://localhost:44903` and placeholders for `BYTESHELF_*`. Git ignores the copy, so when the template changes, bring the change into it by hand: an `APP_BASE_URL` other than the origin the page is served at breaks passkeys.

Local development stores photos on its own ByteShelf shelf, `ordning-dev`, with its own key. On the dev machine its `BYTESHELF_*` values are in `~/.config/ordning-dev/byteshelf.env`; never commit the key. The placeholders let the server start, as codegen needs, but photo requests answer 502 until your `launchSettings.json` has the real values.

## Publishing

Cut a release by creating and pushing a tag starting with `v` (e.g. `v1.0.0`) — this triggers `.github/workflows/release.yml`:
```bash
git tag v1.0.0
git push origin v1.0.0
```
Deployment is handled by updaemon on the host: it polls this repo's GitHub releases, installs each new one into a versioned directory and restarts the `ordning` systemd service. `Ordning.Server/updaemon.json` ships inside the release zip and only tells updaemon which executable to start; the host, its updaemon config and the service's environment live on the server, documented in `~/ServerSetup.md` on the dev machine.

The service's environment sets every variable in [Environment Variables](#environment-variables) before a release that needs it reaches the host, since the server will not start without one. Run the [user commands](#user-commands) with the same environment, so they reach the service's database.

Every proxy in front of the server allows a request body as large as the server does, or a photo upload is refused before it reaches the server ([Photos.md](Ordning.Server/Items/Photos/Photos.md#writing)).

## MCP Tools

`.mcp.json` configures these four. Each is a .NET tool that has to be installed on the machine: `dotnet tool install --global <package>`, with the packages `glider`, `FileMoverMcp`, `SearchReplaceMcp` and `NuGetDocsMcp`. Prefer them over alternative methods:

- **`glider`**: Roslyn-powered C# semantic analysis. **Must be loaded at conversation start** via `load` with `filePath` set to `Ordning.slnx` and `workingDirectory` set to repo root. If it stops working, run `dotnet tool update --global glider`.
- **`filemover`** (`fm`): Move files and folders during refactoring.
- **`search-and-replace`** (`sr`): Search-and-replace. Preferred for bulk refactoring and renaming.
- **`nugetdocs`** (`nd`): NuGet package docs, readme files, and member search. Try this first for third-party library questions.
