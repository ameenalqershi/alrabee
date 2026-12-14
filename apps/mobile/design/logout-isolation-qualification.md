# MOB-09 — immediate local logout (implementation checkpoint)

## Recovered baseline
- Server and PR #102 head: bf2ec8db36000505c1da42e91fe9b142ff16ece6; clean original worktree.
- Explicitly fetched main: 3a8a4411adab26341e3bcd5778e8546763fd5ab6; ancestor of baseline (0 behind / 24 ahead).
- OpenAPI SHA-256 on main and mobile: 09909986128e1c6d96d72fb83e7fd35792a827fdd03464b2c72e240f0431b5ec.
- PR #102 has two successful foundation checks, no review submissions/comments at inspection; this is not mobile qualification.
- Read AGENTS.md, mobile design qualification documents, development/design/API handoffs and session/authorization/product policies. Trello MOB-09 reserved in Active; no tasks closed.
- Independent worktree /root/alrabee-mobile-mob09; branch feature/MOB-09-logout-isolation retains the existing stack, based on #102. No history rewrite or merge.

## Change
Previously local logout waited for the network response, retaining access and private navigation during that wait. Logout now clears credentials, permissions and session epoch before network I/O. Revocation captures only the old token, prohibits redirects, never refreshes, and cannot clear a subsequent account. Existing epoch checks reject old private responses. The root messenger reports unconfirmed server revocation even after private home disposal, unless a new account has signed in.

## Evidence and limits
Offline dependency resolution succeeded with existing lockfile. Targeted Dart analysis of api.dart, live_app.dart and logout_isolation_test.dart: No issues found.
Six synthetic tests authored: all three roles lose local access before revocation completes; delayed 204/401/503 cannot affect a subsequent login or invoke refresh. NOT EXECUTED per owner instruction to defer tests until implementation is complete. Prior 21 deferred tests also remain unexecuted; no previous pass count applies to this revision.
No Flutter suite, native compilation, devices, real backend, visual regression, signing or release builds executed for this change. No backend/web/Nuqla edits. Server free disk at recovery: 7.6 GiB; available memory approximately 1.2 GiB.

## Open session risks
Credentials remain memory-only and are lost on process restart. Previous qualification records say the persistent-storage attempt was rejected by the remote tool; the exact rejection reason has not been recovered, and the rejected implementation was not retried or bypassed. Safe persistence is not claimed.
Local logout cannot guarantee remote revocation when the network fails, the access token expires or a concurrent refresh rotates credentials. This change deliberately does not replay a single-use refresh token. Actual backend races, device background/resume, expiry, and independent security review remain gates.

## Next restore point
Continue from this branch after review; retain all upstream PR dependencies. Complete the session audit and API traceability review, document missing legal/support/staff-management contracts, then execute the deferred and full MOB-14 gates on the final implementation. Production readiness remains unproven.

## Session expiry and refresh identity follow-up
The client previously ignored the session's expiresAt field. It now validates session/user UUIDs and UTC expiry, validates public Bearer type and access expiry, rejects refresh responses that change user/session identity, and schedules local invalidation at absolute expiry. Public access-token expiry remains refreshable within the session lifetime; staff sessions have no refresh. Resume and pre-request checks handle a paused event loop. Clearing/closing cancels the timer. Existing synthetic login fixtures now include mandatory contract fields.
Eight further tests authored (NOT EXECUTED): candidate/staff expiry on resume, four malformed/expired session cases, concurrent single refresh, and changed-account refresh rejection. New tests total 14; with the inherited 21, 35 cases are deferred. Targeted Dart analysis of both implementation files and all three affected test files passed. No test acceptance or native/runtime claim.

Owner follow-up: Android is the current target; Apple builds/qualification are excluded for now. No approved legal/privacy text, support channel or production signing resources supplied. The owner authorizes using the existing VPS as the test environment and reports no synthetic dataset. An isolated synthetic backend still needs provisioning: dotnet/docker/psql were not found in PATH; /opt/nuqla-android-sdk/platform-tools/adb exists, but the SDK emulator binary and /dev/kvm do not. No installation, database creation, backend service startup, credential retrieval or mutation was performed by this checkpoint. Existing backend smoke instructions were inspected only; they must never target an existing database.
