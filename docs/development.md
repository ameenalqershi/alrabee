# Development environment

| Area | Technology | Environment |
|---|---|---|
| Backend | C# / .NET 10 LTS / ASP.NET Core / EF Core | .NET SDK; VS Code or Visual Studio; Linux/Windows/macOS |
| Database | PostgreSQL | Docker Compose; optional Redis |
| Web & Admin | Next.js, TypeScript, CSS Modules/Tailwind, TanStack Query | Node.js supported LTS, VS Code; versions pinned by UI owner |
| Mobile | Flutter, Dart, Riverpod | Flutter SDK, Android Studio/Android SDK; macOS + Xcode for iOS |
| Contracts | OpenAPI | Versioned schema, generated clients, synthetic fixtures |
| Quality | xUnit, disposable PostgreSQL, Playwright / Flutter Golden Tests (UI plan) | GitHub Actions and local tooling |
| Observability | OpenTelemetry, health checks | Docker, structured logs, synthetic load testing |

## Implemented backend setup
1. Install the .NET 10 SDK compatible with backend/global.json. From backend run dotnet restore AlRabee.sln, dotnet build AlRabee.sln -c Release and dotnet test AlRabee.sln -c Release.
2. Local Compose is development-only: see [infra README](../infra/README.md). Use isolated PostgreSQL and private storage. Apply migrations explicitly with a separate migration identity; design-time connection is supplied securely through ALRABEE_MIGRATION_CONNECTION. No live migration.
3. Run real PostgreSQL scenarios via bash infra/database-schema-smoke.sh and production-template smoke via bash infra/production/runtime-smoke.sh on an isolated Docker runner. The persistence suite requires an actual database; ordinary solution tests alone do not prove it.
4. The versioned [API contract](../contracts/README.md) generates TypeScript and Dart clients. UI agents own scaffolding and acceptance independently.
5. For exact evidence and current open gates see [backend handoff](backend-handoff-ar.md).

Backend uses actual xUnit and disposable Docker/native PostgreSQL scenarios, not an implemented Testcontainers library. UI testing tools in the table are planned independently. Do not claim production readiness from development setup.
