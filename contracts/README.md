# Versioned API handoff — ALRABEE v1

The canonical implemented transport contract is [openapi/v1.json](openapi/v1.json): 174 paths, 202 method/path operations, 111 component schemas after the public company directory and staff account directory additions. Live development OpenAPI is served at /openapi/v1.json. CI compares the method, path and operation ID, and tests authentication metadata against the published security schemes. This is a transport contract, not proof of visual acceptance or all business journeys.

## Client generation
Run `bash contracts/generate-clients.sh` on a Docker-capable host. The API contract generation workflow validates OpenAPI and builds TypeScript Fetch and Dart bindings, publishing artifacts. Use the exact revision of the API contract deployed to the target environment. The UI owners integrate the generated clients; the backend agent does not change UI code. Do not manually invent routes or DTO properties.

## Integration rules
- JSON camelCase, UUID identifiers, ISO 8601 date-time; explicit DTOs, not persistence entities. Display Arabic date/time appropriately; interview input carries its actual local offset and IANA zone, e.g. Asia/Aden.
- Four distinct security schemes: publicBearer, webCookie, staffBearer, staffCookie. Public bearer identities do not acquire staff rights. Staff MFA and current permission checks apply independently of UI visibility.
- Browser clients use their own cookie-session endpoints, credentials included, exact configured HTTPS Origin, and X-CSRF-TOKEN for mutations. Obtain a new antiforgery token after an identity change. Never copy bearer credentials into localStorage as a substitute.
- Pagination is endpoint-specific: public jobs use beforePublishedAt and beforeId; other bounded keyset lists have their own cursors. Preserve filters and cursor fields. Do not implement offset/totalCount pagination unless the specific endpoint advertises it.
- Idempotency is endpoint-specific: staffing submission requires Idempotency-Key; application submission replays identical consent/CV/letter; messages and interview invitations use client-generated IDs. Preserve original inputs on retry. Revision conflicts require refetching state, not silently forcing a write.
- Errors use ProblemDetails; use status and documented extensions. 401 requires authentication, 403 indicates denied access, 404 may intentionally conceal inaccessible resources, 409 requires reconciliation, 429 indicates throttling, 503 unavailable dependency. Never display internal exception details.
- CV upload uses raw application/pdf, X-File-Name and size limits, not multipart unless the contract says so. Do not treat quarantined files as ready. Private ticket redemption is POST; never place tickets in query strings or log them. Consent is explicit and not preselected.
- Account registration and session features require deployment configuration; workers and external integrations are opt-in. No production endpoint is implied.
- Fixture files under fixtures/v1 are synthetic; legacy paged-jobs.example.json illustrates a historic envelope, not the current jobs response.
- Add compatible route/schema changes in backend feature PRs; breaking changes require version/review. See [UI integration guide](../docs/ui-api-integration.md) and the [product decision](../docs/centralized-recruitment.md).

## Centralized recruitment
Employer: own organization and staffing requests, clarification/cancellation, messages, dashboard limited to staffing. No employer publishing, candidate list, CV, evaluation, interview administration or employment decision.
Candidate: public jobs, own profile/CVs/saved jobs, application submission, own paginated application list, application and history by ID, own interview response and notifications.
Staff: /api/v1/staff/ for bearer and /api/v1/staff/web/ for cookie-based operations; access depends on current grants. No /api/v1/admin alias.

BE-REMOTE combined search and generated SDK array parameters: [handoff](../docs/work-mode-search.md).
