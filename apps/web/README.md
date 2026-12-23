# apps/web — AlRabee web application

Next.js 16 (App Router, React 19, TypeScript) implementation of the approved Figma web screens, in Arabic/RTL
with the Tajawal font and the design tokens from the design file. It talks only to the AlRabee API contract
(`contracts/openapi/v1.json`, typed with `openapi-typescript` + `openapi-fetch`).

## Areas

| Area | Routes | Designs |
| --- | --- | --- |
| Public | `/`, `/jobs`, `/jobs/[id]` (+ `apply`, `applied`, `report`), `/companies`, `/companies/[id]`, `/about`, `/terms`, `/help` | 1:15–1:310, C14, C15, C25 |
| Accounts | `/login`, `/register`, `/confirm-email`, `/forgot-password`, `/reset-password`, `/session-expired`, `/account/*` | S01–S13, C23, C24 |
| Candidate | `/candidate` (dashboard, applications, interviews, saved, profile, CVs, notifications) | C16–C26 |
| Employer | `/employer` (dashboard, requests, new request, clarify, cancel, messages, organization, notifications) | R01–R10 |
| Administration | `/admin/login` (password + TOTP), `/admin/*` (staffing, jobs, candidates, interviews, messages, users, organizations, verifications, reports, staff, audit, stats, privacy, settings, health) | A01–A39 |

Product rule (docs/centralized-recruitment.md): employers submit and follow staffing requests only; job ads,
applicants and CVs are handled by authorized AlRabee staff. Public ads never show the employer. Menus follow each
staff member's permissions and the API re-checks every call.

## Security model in the browser

* Same-origin only: `/api/*` is rewritten to the API, so the `__Host-` session cookies, Origin checks and CSRF
  tokens work unchanged. `lib/api/client.ts` adds `X-CSRF-TOKEN` to every mutating call (public or staff realm).
* Public sessions refresh once on 401; staff sessions are 15 minutes without refresh and return to `/admin/login`.
* CV upload is raw PDF (≤ 5 MiB) with a URI-encoded `X-File-Name`. CVs are opened as blobs, never cached.
* Consent to share a CV is an unchecked checkbox (`cv-sharing-v1`). Idempotency keys / client ids are generated
  once per form so retries cannot duplicate requests, messages, reports or interviews.

## Development

```bash
npm ci
npm run api:types      # regenerate lib/api/schema.d.ts from the contract
npm run dev            # https://localhost:3000 (needs the local stack, see infra/dev/README.md)
npm run typecheck
npm run build
E2E_ADMIN_FILE=../../.dev/e2e-admin.json npx playwright test --trace off
```

`e2e/journey.spec.ts` runs the whole recruitment journey across the three roles against the live stack
(registration with e-mail codes from Mailpit, organization, staffing request, staff 2FA sign-in, verification,
approval, publication, candidate profile/CV/application, report, interview, acceptance) and visits every screen,
failing on console errors or 5xx responses. `e2e/screens.spec.ts` captures review screenshots (`E2E_SHOTS=dir`).
