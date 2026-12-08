# Backend quality gates (FND-06)

- Cross-platform build/test with warnings treated as errors; NuGet audits direct and transitive dependencies (including disposable PostgreSQL test project).
- Redacted Gitleaks history scan, whitespace diff check. No secrets are printed by the scan. These are automated checks, not a comprehensive security audit.
- Linux coverage union by normalized application source path and executable line, covering unit, architecture, HTTP and real PostgreSQL suites. Initial floor: 85% of handwritten executable lines across the four production assemblies. EF migrations and generated source are excluded from the line metric, but migrations are exercised by real PostgreSQL tests. The gate fails if any assembly or the PostgreSQL report is absent. Threshold is an engineering baseline, not 100% coverage or proof of correct authorization.
- The generated TypeScript client must build; the Dart client must compile a smoke entry point. These are transport clients, not UI implementation.
- No modification of apps/, design/ or tests/visual/.
- GitHub branch protection/ruleset must be verified separately with repository administration access; CI success alone does not enforce protection. Required review rules and deployment approval remain the owner's responsibility.


Final backend qualification and remaining launch gates: [backend-final-qualification.md](backend-final-qualification.md).

### Staff authorization fencing (BE-05/06/11)
Organization review, staff advertisement management and staff application lifecycle now lock the staff account and current session in the operation transaction before authorization; organization/job mutations recheck expiry after resource locks. PostgreSQL regressions use isolated synthetic sessions with uncommitted revocation, observe the blocked operation using pg_blocking_pids, commit revocation and assert denied reads/mutations and unchanged audit counts. Operations that acquire authorization locks first may complete before logout commits. No API, migration or UI change.
