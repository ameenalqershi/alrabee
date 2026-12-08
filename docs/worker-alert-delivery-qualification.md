# QA-06 — actual expiration worker alert delivery
The dedicated workflow Isolated worker alert delivery opts into QA06_WORKER_ALERTS=1
on a disposable Docker runner. It reuses the runtime HTTPS/PostgreSQL smoke,
the actual .NET expiration worker, OTLP Collector, and unmodified alerts.yml.
Only test settings enable the expiration worker at a five-second interval.

The pipeline starts a real Prometheus scrape of the Collector, the actual
Alertmanager and a synthetic webhook receiver on the dedicated runtime network.
The receiver and monitoring services have no published host ports. The runtime
network itself is not internal-only (unlike the earlier readiness drill); only
the API and Collector test endpoints have loopback bindings. No external
notification target is configured. Unrelated alert names are discarded by the
test Alertmanager routing. Production monitoring configuration is unchanged.

Before inducing the outage, the drill requires a real successful worker
counter sample in Prometheus and no worker receipt. It stops only its own
disposable PostgreSQL container, checks readiness 503 and liveness 200, and
observes multiple actual failure cycles. The original five-minute increase
range and two-minute hold are unchanged. A matching firing receipt must be
delivered before the database is restarted. After restart it requires
readiness 200, a new success cycle, an exported worker trace, and a resolved
receipt matching the original alert's startsAt. The resolved wait is bounded;
the failure window must naturally expire. All test containers and receipts
are removed at exit. No synthetic insertion of Prometheus counter samples.

Reproduce only on an isolated Docker runner:
`QA06_WORKER_ALERTS=1 bash infra/production/runtime-smoke.sh`.
Evidence requires both QA06_WORKER_ALERT_FIRING and QA06_WORKER_ALERT_RESOLVED
in successful hosted logs. Ordinary runtime smoke does not activate this long
phase. Local fixture HTTP tests prove only receiver behavior; they cannot
establish end-to-end delivery. This is one actual worker and one controlled
outage, not qualification of every worker or a production channel. Real
authenticated OTLP/TLS, provider routing, key/secret custody, monitoring
availability, on-call ownership and independent staging acceptance remain open.
