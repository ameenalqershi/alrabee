# Versioned API handoff — FND-05

The canonical currently implemented public API is `openapi/v1.json`. The live development OpenAPI is served at `/openapi/v1.json`; CI compares public service route/operation and response shape with the published contract. Implemented operations: GET /api/v1/service and POST /api/v1/accounts/{register,confirm-email,resend-verification}. Account routes are disabled until SMTP is explicitly configured. Health routes remain operational endpoints; job/application APIs remain future work.

- DTOs are explicit; no EF persistence records are serialized.
- JSON properties use camelCase, IDs UUID strings, timestamps ISO 8601 UTC. No secrets in responses or fixtures.
- Errors use RFC 9457 ProblemDetails and stable code + traceId extensions. Do not display internal exception text.
- Pagination: page starts at 1, default 20, maximum page size 100, maximum page 100000, response items/page/pageSize/totalCount/totalPages/hasNextPage. Future list queries must use a deterministic sort with unique tie-breaker; database counting/filtering belongs to feature tasks.
- Optional text filter trims whitespace, supports Arabic, max 200 characters and rejects controls. Parameterized database queries required; no dynamic SQL concatenation.
- Idempotency key syntax is 1–128 ASCII letters/digits/dot/underscore/hyphen/tilde; preserve case. Future mutation handlers must scope by authenticated actor and operation, persist key and request fingerprint atomically, replay identical requests and reject conflicting reuse. This task validates syntax only; no persisted replay yet.
- Fixtures under fixtures/v1 are synthetic. paged-jobs.example.json illustrates the envelope, not an advertised route.
- Client generation: run `bash contracts/generate-clients.sh` on a Docker-capable host. CI validates the schema and generates TypeScript Fetch and Dart clients as artifacts; no code is written in apps/ or design/. These are transport bindings only, not UI implementations. Generated clients must be integrated and compiled by the owning agent when real feature routes are added.
- Add routes and compatible schema updates in the relevant backend feature PR; breaking changes require a new API version and review.


## Centralized recruitment rule
Future employer routes concern own staffing requests only. Admin mutation routes and applicant/CV routes must enforce explicit platform staff permissions. The proposed route groups and negative authorization acceptance cases are in `../docs/centralized-recruitment.md`. The account endpoints do not grant platform staff roles.
