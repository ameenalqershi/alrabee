# REL-01 — exact-revision automated backend evidence

The read-only `infra/quality/release_evidence.py` gate checks GitHub Actions evidence
for a full commit SHA that is still the current main of ameenalqershi/alrabee.
It queries all eleven required backend workflows, accepts only main push or
manual dispatch runs from this repository, and rejects missing, failed, skipped,
cancelled or pending required jobs. It uses the latest eligible run and the exact
job list for its current attempt, not the status of a PR or older commit.

The sustained load workflow additionally requires a fresh initial run and its
actual persistence TRX artifact, one passing PostgreSQL integration test and
exactly one QA05_SOAK receipt with 3600–3660 seconds, sixteen concurrent actors,
128 operations per wave and zero unexpected outcomes, duplicate applications
or residual bookmarks. A one-minute or fifteen-minute success does not qualify
the one-hour gate. The script never launches workflows or changes the repository.

## Operator procedure
After the candidate is merged, freeze the intended main revision while obtaining
qualification. In a trusted checkout of that revision, authenticate GitHub CLI
with read access to repository Actions and artifacts. Run:
```bash
sha=$(gh api repos/ameenalqershi/alrabee/git/ref/heads/main --jq .object.sha)
python3 infra/quality/release_evidence.py --sha "$sha"
```
The output lists each workflow's result, run ID/attempt when available, and the
verified soak metrics. Exit 0 means all eleven automated evidence checks passed
and main still matches at the final read. Exit 1 means blocked. The field
productionApproval is always false. Keep the report with the chosen revision.

Path-filtered workflows may not run for every merge. An authorized operator can
dispatch the missing workflows manually on main (verify the resulting head SHA).
The eight previous path-filtered workflows now support workflow_dispatch; foundation
also supports dispatch. Existing automatic path filters stay unchanged.
For the soak, use:
```bash
gh workflow run backend-soak.yml -R ameenalqershi/alrabee --ref main -f duration=3600
```
For other missing workflows use the named workflow file with gh workflow run
and --ref main. Do not rerun the old hour run: use a fresh dispatch to avoid
mixing run-scoped artifacts across attempts. If main advances, collect new
evidence against the chosen current main. Do not force merge or block UI work
without the owner's coordination.

## Verified historical evidence and initial gate result
- PR #45: 11/11 CI, merged 4a129df923f90c47fa6c3d5f9ae0baea609b7858.
  [Actual worker alert delivery](https://github.com/ameenalqershi/alrabee/actions/runs/48168881106)
  confirmed firing, database recovery, new success and matching resolved receipt.
- [One-hour soak](https://github.com/ameenalqershi/alrabee/actions/runs/48159377499)
  on 87723b371a150430837dea4ca8e27449544431e3: 3600.91s, 3603 waves,
  461184 operations, 16 concurrent actors, 128.07 operations/s, zero unexpected,
  p50<=8ms, p95<=44ms, p99<=176ms, max875.87ms, no duplicate applications
  or residual bookmarks. The actual downloaded TRX passed the new parser.
  This historical service/database test preceded BE-REMOTE.
- Initial read-only gate against main 4a129df: four of eleven passed
  (foundation, quality, schema, compose), six lacked an exact revision run,
  and the worker-alert main run was still pending. Exit 1 as expected.
  Passing older PRs and the earlier hour result did not satisfy the gate.

## Boundaries
This verifies reported GitHub workflow and job conclusions and the specified soak
receipt, not independent code review, correctness of the entire CI definition,
image signature/digest provenance, artifact authenticity outside GitHub, staging
deployment, real providers, external backup/restore, production SLO, UI acceptance,
or the full authenticated QA-03 journey. The repository and GitHub runner must be
trusted; the check is a point-in-time observation and does not lock main.
The production decision remains explicitly separate; no deployment credentials
or workflow deployment steps are introduced.

Local regression tests:
`python3 -m unittest discover -s infra/quality -p test_release_evidence.py -v`.

## FND-06 — backend CI trigger deduplication
Backend push-triggered qualification runs only on main; pull_request retains
the same path filters, and workflow_dispatch remains available. Feature branch
commits with no open PR are not automatically qualified by these backend
workflows: open a draft PR early or dispatch explicitly. This removes duplicate
push/PR job executions without changing any backend test job, security check,
coverage threshold, timeout, or the main qualification path. Worker alerts
already used main-only push; the one-hour soak remains explicitly dispatched.
Repository foundation checks keep their existing all-branch triggers because
the foundation is shared with UI agents. Do not assume this halves wall-clock
latency: runners already execute in parallel and the nine-minute worker alert
drill retains its real timing. Branch protection and independent approval remain
separate administrative requirements.

Regression guard: `python3 -m unittest discover -s infra/quality -p test_workflow_triggers.py -v`.
