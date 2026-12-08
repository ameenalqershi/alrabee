# QA-06 — application OTLP pipeline qualification

The isolated production runtime smoke now also starts a real OpenTelemetry Collector
(contrib 0.128.0) and enables the actual expiration hosted worker on a disposable
PostgreSQL database. The application sends OTLP metrics and traces to the collector,
which exports the counter to a loopback-only Prometheus scrape endpoint and writes
synthetic traces to its test log. The test asserts the exact metric name and labels
used by the existing alert rules, a successful cycle, a failure during database
outage and another successful cycle after recovery. It also asserts presence of
the actual worker span. The worker interval and OTLP export delay are test-only
overrides; production defaults are unchanged.

Reproduce with `bash infra/production/runtime-smoke.sh` on a Docker-capable
isolated Linux runner. Inspect the hosted logs for QA06_OTLP_SUCCESS,
QA06_OTLP_FAILURE and QA06_OTLP_RECOVERY. The previous runtime and TLS tests are
preserved. A separate isolated Alertmanager workflow verifies readiness alert
delivery and resolution. These are distinct qualification tests; they do not
establish delivery of a worker alert through a production channel.

The test uses synthetic records and certificates, no real recruitment data, and
no external destination. The internal OTLP connection is intentionally plaintext
only in this disposable test. A real deployment must configure authenticated TLS,
least-privilege network rules, approved immutable collector image, bounded
retention, access controls, and the chosen production alert recipient. Do not
deploy this test override or debug exporter in production. Actual staging,
external notification delivery and independent acceptance remain open.

Dedicated extended worker notification qualification: [worker-alert-delivery-qualification.md](worker-alert-delivery-qualification.md).
