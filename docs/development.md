# Development environment

| Area | Technology | Environment |
|---|---|---|
| Backend | C# / .NET 10 LTS / ASP.NET Core / EF Core | .NET SDK; VS Code or Visual Studio; Linux/Windows/macOS |
| Database | PostgreSQL | Docker Compose; optional Redis |
| Web & Admin | Next.js, TypeScript, CSS Modules/Tailwind, TanStack Query | Node.js supported LTS, VS Code; versions pinned by UI owner |
| Mobile | Flutter, Dart, Riverpod | Flutter SDK, Android Studio/Android SDK; macOS + Xcode for iOS |
| Contracts | OpenAPI | Versioned schema, generated clients, synthetic fixtures |
| Quality | xUnit, Testcontainers, Playwright, Flutter Golden Tests | GitHub Actions and local tooling |
| Observability | OpenTelemetry, health checks | Docker, structured logs, synthetic load testing |

## Planned setup gates
1. FND-02 creates the solution and layered projects. Install .NET 10 SDK and pin exact available version in global.json when implemented. Run restore/build/test.
2. FND-03 creates Docker Compose and local dependencies. No production secrets in .env.example.
3. FND-04 creates initial EF Core migration and PostgreSQL integration tests.
4. FND-05 publishes OpenAPI schema and client generation instructions.
5. WEB-00, MOB-00 and ADM-01 independently scaffold UI tooling; do not implement them in backend PRs.
6. FND-06 introduces build CI once actual projects exist; current CI validates the repository skeleton only.

Do not claim runnable application before these gates. Verify exact package/SDK compatibility and pin lockfiles during implementation.
