# QA-05 — Mixed submission/read concurrency qualification

Baseline main: 0a9811f17a8b5e4c5b9640a3bf443f6e95129402. No product behavior, UI, schema or deployment changes.

The disposable PostgreSQL integration suite exercises 96 synthetic candidates with distinct sessions and clean, digest-verified PDF fixtures. Three rounds of 32 candidates contend on the same centrally published job. In each round, up to 16 parallel service requests race two identical submissions per candidate, one hidden-job attempt and one visible detail read. A separate concurrent wave changes the original cover letter and must receive a conflict. Total: 480 requests, including 384 submit attempts and 96 detail reads.

Correctness gates:
- Exactly 96 created applications, 96 identical receipts on replay, 96 expected conflicts and 96 hidden-job denials. 96 detail reads succeed. Expected business rejections are not infrastructure errors.
- Verify actual database counts, original cover letter and application status, matching CV digest and consent, exactly one history row, audit event and pending outbox event per application.
- No retries of transient failures by the harness; unexpected exceptions and outcomes fail the suite.
- Real EF Core services, real transactions and PostgreSQL; no simulated persistence or synthetic latency. Fixture setup is excluded from the timed region. Percentiles report all completed operations and each outcome class separately.
- Conservative proposed regression threshold: aggregate p95 below 5 seconds; total bounded by a three-minute deadline. This is a test budget, not an approved SLO or capacity promise.

Reproduce: `bash infra/database-schema-smoke.sh`, inspect TRX lines beginning SUBMISSION_LOAD and SUBMISSION_LOAD_KIND. The original 5,000-ad read workload remains in the same suite.

Limitations: a bounded burst in three waves, not hours-long soak, external HTTP/TLS load, distributed multi-replica traffic, login/password hashing, malicious PDF scanning, large attachments, or continuous worker delivery. The test verifies durable pending outbox events, not external delivery. Production SLO/RPO/RTO and realistic staging workload remain to be agreed and measured. No real personal data.

Sustained optional phase: [sustained-load-qualification.md](sustained-load-qualification.md).
