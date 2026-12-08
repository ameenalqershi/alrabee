# QA-05 — sustained mixed service/database regression

The optional sustained phase runs after the original 480-request submission burst, using its 96 synthetic candidates, stored receipts and actual private PDF fixtures on the real PostgreSQL integration database with 5,000 synthetic published ads. Six rotating batches of 16 candidates each perform eight measured operations per actor: broad search, unavailable detail, exact application replay, conflicting application replay, bookmark insert, owned bookmark list, bookmark delete, and owned application list. At most 16 actors run concurrently and each actor completes its operations in order. Each complete wave has 128 expected outcomes; waves are paced to at least one second. No automatic retries or swallowed failures. Every wave asserts its expected content and a provisional p95 below five seconds. A bounded histogram reports rounded-up millisecond p50/p95/p99 (overflow bucket >=30 seconds), worst wave p95, exact maximum and total completed requests. Post-run checks confirm exactly one application, snapshot, history, submission audit and outbox per original candidate, and zero residual bookmarks.

Run only on a disposable database:
`ALRABEE_SYNTHETIC_SOAK_SECONDS=60 bash infra/database-schema-smoke.sh`.
The dedicated workflow runs 60 seconds on relevant pull requests and offers 60/900/3600 seconds via workflow_dispatch after merge. The chosen duration must elapse before success; a bounded deadline allows up to 60 additional seconds. See the TRX artifact for QA05_SOAK. No long-run success is implied merely by adding these options.

This is a paced, service/DB regression, not a peak throughput benchmark or a production SLO. The application uses a fixed fixture clock to isolate database/contention behavior; session expiry, login, CV scanning, new applications beyond the initial burst, real HTTP/TLS, multi-node distribution, background-worker throughput, CPU/memory trends and realistic long-running staging traffic are not covered by this phase. No real user data, UI change or production deployment.

Public HTTPS regression: [https-load-qualification.md](https-load-qualification.md).
