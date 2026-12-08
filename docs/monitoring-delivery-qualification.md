# QA-06 — isolated readiness alert delivery
The dedicated CI workflow starts a synthetic readiness HTTP endpoint and webhook receiver, actual Blackbox Exporter, Prometheus and Alertmanager on a disposable internal-only Docker network. No published host ports, external destinations or real users. Images are version-tagged test dependencies; production requires approved immutable digests.

The original readiness rule and its two-minute hold are unchanged. The endpoint initially returns 503, the exporter produces probe_success=0, Prometheus evaluates the actual rules, and Alertmanager must deliver a firing webhook with the exact readiness alert name, severity, instance and job. The fixture changes the endpoint to 200 and requires a subsequent resolved webhook. Both conditions have bounded waits. Test receiver stores only synthetic status and timestamps; container cleanup removes all receipts and data. Existing promtool tests still qualify worker and missing-readiness rules. This test is not a production receiver implementation.

Reproduce with bash infra/production/alert-delivery-smoke.sh on an isolated Docker runner. Review actual workflow output for QA06_ALERT_FIRING and QA06_ALERT_RESOLVED. Shell syntax and fixture compilation alone do not demonstrate delivery.

Remaining: configure an approved production collector and verify actual application OTel metric mapping, real TLS/authentication, routing to the agreed notification provider, alert acknowledgements and on-call ownership. No production notification sent or external endpoint configured.

For the actual expiration worker pipeline, see [worker-alert-delivery-qualification.md](worker-alert-delivery-qualification.md).
