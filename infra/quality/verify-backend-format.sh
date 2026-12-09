#!/usr/bin/env bash
set -euo pipefail
root=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)
cd "$root"
# Historical EF migrations and their generated snapshots are immutable evidence;
# migration roundtrip is enforced separately. The formatter never rewrites them.
exclude="backend/src/AlRabee.Infrastructure/Persistence/Migrations"
dotnet format backend/AlRabee.sln whitespace --verify-no-changes --no-restore --exclude "$exclude" --verbosity minimal
# These specialized suites are intentionally not part of the general solution,
# because they require isolated PostgreSQL, SMTP or ClamAV infrastructure.
for suite in AlRabee.PersistenceTests AlRabee.SmtpTests AlRabee.CvScannerTests; do
  project="tests/backend/$suite/$suite.csproj"
  dotnet format "$project" whitespace --verify-no-changes --no-restore --exclude "$exclude" --verbosity minimal
done
