# AlRabee backend

.NET 10 modular monolith foundation; no production recruiting functionality is implemented at this stage.

- Domain: pure business primitives, no external dependency.
- Application: use cases and ports, references Domain only.
- Infrastructure: implementations and dependency registration, references Application.
- API: HTTP composition, configuration, safe ProblemDetails, health and OpenAPI.
- tests/backend: unit, architecture and HTTP integration projects.

From repository root:
```sh
cd backend
dotnet restore AlRabee.sln
dotnet build AlRabee.sln --no-restore -c Release
dotnet test AlRabee.sln --no-build -c Release --collect:"XPlat Code Coverage"
dotnet run --project src/AlRabee.Api
```

Routes: GET /api/v1/service, /health/live, /health/ready, development-only /openapi/v1.json.
Readiness is process-only by default; FND-03 enables real PostgreSQL/private-storage probes through RuntimeDependencies configuration in Docker Compose. See ../infra/README.md. Database schema/migrations belong to FND-04. FND-05 expands and versions business API contracts. Package baselines are pinned and must be upgraded/audited as part of dependency governance. No UI files are changed.


