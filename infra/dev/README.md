# Local full-stack environment

Runs the real API, PostgreSQL 17, Mailpit and the Next.js web app on one machine so every screen and
workflow can be exercised end to end. All generated secrets live in `.dev/` (git-ignored).

```bash
infra/dev/setup.sh          # once: certificates, containers, migrations, first administrator
infra/dev/run-api.sh        # API on https://127.0.0.1:8443
cd apps/web && npm ci && NODE_EXTRA_CA_CERTS=../../.dev/certs/ca.crt npm run dev   # https://localhost:3000
```

| Service | Address |
| --- | --- |
| Web app | https://localhost:3000 (public, `/candidate`, `/employer`, `/admin`) |
| API | https://127.0.0.1:8443 (proxied by the web app under `/api`) |
| Mailpit (verification and recovery codes) | http://localhost:8025 |
| PostgreSQL | 127.0.0.1:5433, database `alrabee` |

The administrator created by `setup.sh` is `admin@alrabee.local` with all 14 permissions. Its password and TOTP
seed are in `.dev/e2e-admin.json`; `infra/dev/totp.py <seed>` prints the current sign-in code. Further staff
accounts are provisioned offline the same way (`AlRabee.Api.dll --provision-staff`, JSON on stdin).

`CvScanner__DevelopmentHeuristic=true` replaces the antivirus with a development scanner (valid `%PDF-` is clean,
the EICAR string or non-PDF content is rejected). It is only honoured when `ASPNETCORE_ENVIRONMENT=Development`.

End-to-end tests: `cd apps/web && E2E_ADMIN_FILE=../../.dev/e2e-admin.json npx playwright test --trace off`.
