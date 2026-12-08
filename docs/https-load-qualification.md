# QA-05 — public HTTPS load regression

The existing isolated production runtime smoke seeds 5,000 synthetic published ads
and corresponding approved staffing origins after verifying the restricted runtime
LOGIN can read the jobs endpoint. Fixture creation uses only the disposable CI
database and its synthetic migration administrator; no live deployment or
authentication bypass is involved. Fixture actor IDs supply foreign-key
provenance, not authenticatable accounts or an authenticated recruitment journey.

The bounded client makes 240 measured GETs with 8 concurrent clients and a separate
warmup of 8 requests. Each measured operation opens a new HTTPS connection,
validates the synthetic CA and localhost hostname, reads and decodes the actual
response and checks status, no-store and response content. Eight equally represented
cases: rare Arabic search with one expected result, broad Aden search with a
20-item page and next cursor, visible job detail with confidential organization,
a missing job returning 404, combined multi-value WorkMode/city/category/employment/experience filters, an empty remote-city intersection, invalid work mode and incomplete cursor returning 400. Each case has 30 measured requests. Public job summaries have an exact field allowlist; remote detail must retain Confidential and represent remote location correctly. No retries, ignored TLS errors or production
traffic. The request timeout is eight seconds; an unexpected response fails the
workflow. Reports throughput, nearest-rank p50/p95/p99 and maximum elapsed
milliseconds, including connection establishment and TLS handshake; proposed
regression gate p95 below two seconds, not an agreed production SLO.

Reproduce through bash infra/production/runtime-smoke.sh on an isolated Docker
runner; inspect QA05_HTTPS in actual hosted logs. This complements the existing
service/DB sustained test, does not replace it. No authenticated writes, reverse
proxy, remote WAN, connection reuse, multi-node soak or real-world capacity
qualification. No UI or product behavior changes.

The initial CI run failed strict TLS validation because the synthetic CA lacked
an explicit keyUsage extension. The corrected fixture generates a CA with critical
CA constraints and certificate-signing usage, plus leaf constraints, key usage,
subject/authority key identifiers and SAN. Strict OpenSSL verification checks
both hosts and rejects the mismatched hostname before the runtime starts.
Python retains its default verified TLS context; no validation flags are disabled.
