# Final backend qualification — QA-01 to QA-06
Historical baseline: merged BE-01–19, main 7bd604375a0b5c458b923324c3996798a12dda17.
This is backend-only engineering qualification, not a declaration of OWASP ASVS compliance, an independent penetration test, UI acceptance or approval to deploy.

## Threat model and regression gates
| Trust boundary / risk | Control and verification | Residual risk |
|---|---|---|
| Public client -> API, transport downgrade | Central non-development HTTPS rejection before auth/body parsing, HSTS on HTTPS, no-store, nosniff, frame/referrer restrictions; production-mode HTTP tests | Deployment must terminate TLS correctly, validate host, and use explicitly trusted proxy configuration if applicable. No blind trust of X-Forwarded-Proto. |
| Unknown route / forgotten authorization | Inventory compares live and checked-in HTTP method + route + operationId (trailing slash normalized); explicit 18-operation public allowlist; every other operation challenged anonymously | Role/resource authorization is covered by targeted scenarios, not every Cartesian combination. New operations must update the reviewed inventory. |
| Employer -> candidate/administration | Real PostgreSQL membership, role/grant, ownership and central job publication tests; HTTP denial tests; no candidate aggregates in employer dashboard | Independently review role-grant changes and manual correspondence (shared free text can contain sensitive data). |
| Browser -> cookie-auth mutation | Existing exact-origin + antiforgery tests, session rotation/revocation, cookie flags, separate MFA staff boundary | Browser rendering/XSS, CSP for UI and visual/accessibility acceptance remain UI-owner tasks. |
| Untrusted data -> SQL / HTML | EF parameterized queries, Arabic search and literal wildcard regression; additional injection-looking search input returns no result; public detail JSON escapes HTML-sensitive chars | Not exhaustive fuzzing or DAST; frontend must render free text as text, not HTML. |
| File upload -> private storage | PDF bounds, name validation, scan quarantine, ownership, consent snapshot, digest verification, temporary ticket binding, private retention tests | Scanner availability and encrypted volume, storage topology, malware detection quality and backup retention need staging evidence. |
| API -> PostgreSQL / data protection | Non-development runtime requires hostname-verified TLS (VerifyFull), current-schema readiness, encrypted persistent key-ring for public ticket issuance; actual configuration guard test | No deployed certificate, production key rotation/restore, replica failover or CA validation drill in this PR. |
| Concurrent mutation / background workers | Existing PostgreSQL races for submissions, approval, invitation, leases, audit, retries and rollback; bounded mixed read load | No production traffic simulation or distributed multi-node soak. |
| Audit / backup | Append-only trigger, logical dump/restore and synthetic private-file hash drill in disposable CI database | No backup of real data; PITR, encrypted offsite storage, restore of Data Protection keys, role separation and operational RPO/RTO require staging approval. |
| Supply chain / secrets | Existing NuGet transitive vulnerability audit, redacted Gitleaks, Linux/Windows build/test, generated client and scanner/SMTP qualification | CI is not a guarantee of absence of unknown vulnerabilities. |

## Reproduce
- Unit, architecture, HTTP: `cd backend && dotnet test AlRabee.sln -c Release`.
- PostgreSQL migrations, business scenarios and mixed load: `bash infra/database-schema-smoke.sh` (creates its own disposable Docker container).
- Logical backup/restore and private-file drill: `bash infra/database-schema-smoke.sh --backup-drill`.
- Coverage: `python3 infra/quality/coverage_gate.py test-results --minimum 85 --output test-results/coverage-summary.json`.
- Load: 240 service-level read requests against the real PostgreSQL fixture with 5,000 synthetic ads, concurrency 8, warmup excluded; rare Arabic query, broad page, visible detail, hidden detail. Each request asserts content/visibility; reports p50/p95/p99/max and wall-clock throughput. Proposed conservative CI regression gate p95 < 2 seconds; not an agreed production SLO. Does not include HTTP network, TLS, proxy, login, upload or write load.
- API security inventory: 164 versioned paths / 192 method+path operations; 18 explicit public operations; 174 protected operations challenged without authentication. This is one integration test with 174 real TestServer requests, not 174 separate test cases.

## Evidence and remaining acceptance
Use current-revision CI links, TRX and coverage artifact; evidence is not inferred from the old BE merge. Record failed tests and corrective commits. Existing business lifecycle is exercised through service/DB scenarios and separate HTTP authorization tests. A single complete HTTP-to-DB journey, externally reachable staging, sustained concurrent mixed writes, external collector, real TLS and key/backup restore, independent review, and UI/API end-to-end acceptance are separate open gates. Do not mark these complete based on the above. No production publication, schema migration against live data, or UI changes are authorized by this qualification.

## Production preflight (operator/owner approval)
1. Provision a staging domain, TLS certificate and restricted network. TLS must reach Kestrel or an explicitly configured trusted reverse proxy that establishes Request.IsHttps before the security boundary; do not forward credentials over plaintext outside the trusted transport boundary.
2. Provision separate migration owner and non-owner runtime database role. Runtime needs SELECT/INSERT/UPDATE/DELETE only on required operational tables, never schema ownership, DDL, TRUNCATE, trigger disablement or UPDATE/DELETE on audit. Read migration history without mutating it. Verify all grants and startup/readiness in staging.
3. Enable RuntimeDependencies, RequireCurrentSchema and VerifyPostgresTls; provision PostgresRootCertificate when a private CA is used. Configure a dedicated absolute private storage path, encrypted shared volume, protected persistent Data Protection key directory and certificate. Store secret values in the deployment secret store only. Apply all migrations for the candidate revision (26 at the current revision) with the migration identity after approved backup, not automatic startup migration.
4. Configure verified SMTP, ClamAV, distributed credential protection, session maintenance, web origins and MFA provisioning. Ensure readiness fails for unavailable database/storage or pending schema, liveness remains process-only. Enable notification/expiry/retention workers only after policy and staging checks; retention remains opt-in.
5. Restore DB, matching private files and keys into isolated staging; verify migration count, referential constraints, CV digest, key decryptability, audit guard, worker recovery and explicit RPO/RTO. Monitor errors, latency, queue backlog and failed deliveries using approved OTLP collector.
6. Run complete authenticated HTTP workflow, UI/contract acceptance, DAST, production-like load/soak and independent reviewer sign-off. Document approved retention, employer shared-text policy, data subject support and consent. Owner approves launch; no release without verified gates.

Additional QA-05 mixed-write regression: [submission-load-qualification.md](submission-load-qualification.md).

Additional QA-06 controls: [production-operations-qualification.md](production-operations-qualification.md).

BE-20 extends the baseline inventory to 166 paths, 194 operations, 176 protected operations and 23 migrations (38 tables). See [candidate-application-list.md](candidate-application-list.md).

For current evidence and updated remaining gates see [backend-handoff-ar.md](backend-handoff-ar.md). Earlier observations above describe the initial qualification baseline, not the status after subsequent PRs.
