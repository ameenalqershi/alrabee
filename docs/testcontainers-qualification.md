# QA-02 — PostgreSQL Testcontainers regression
The existing persistence suite can now provision its own disposable PostgreSQL 17 container
through the pinned Testcontainers.PostgreSql 4.17.0 test-only dependency.
Set ALRABEE_TESTCONTAINERS=1 on an isolated Docker-capable runner:
```bash
ALRABEE_TESTCONTAINERS=1 dotnet test tests/backend/AlRabee.PersistenceTests/AlRabee.PersistenceTests.csproj -c Release
```
No external database connection or backup drill may be combined with this mode.
It uses a generated synthetic password, fresh database, UTF-8/C.UTF-8 locale,
automatic container cleanup and a bounded startup timeout. The existing
native/external isolated database mode remains unchanged for local and
backup/soak workflows. No product dependency or migration is added.
The schema CI separately executes the full existing regression suite with
Testcontainers and checks the real TRX receipt QA02_TESTCONTAINERS, retaining
the separate Docker backup and PITR tests. A successful build alone is not
proof of Testcontainers execution; hosted evidence must pass before acceptance.
The Testcontainers database path qualifies persistence/service regressions,
not the complete authenticated HTTP journey (QA-03). Independent review
remains required. Never run against a production database or a shared Docker daemon.
