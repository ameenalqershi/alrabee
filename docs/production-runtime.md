# QA-06 — production runtime template and TLS qualification
Baseline 8633479. Deployment template only; no live deployment. Use an approved immutable image digest, a dedicated external network and an independently provisioned PostgreSQL server. Do not reuse the development compose or its database owner credentials.

## Configuration
The API loads an explicitly configured absolute ALRABEE_SECRETS_DIRECTORY using the .NET KeyPerFile provider, no reload. Missing or relative directories fail startup. Files use double underscores for nested configuration; provision them without trailing newlines. The directory is trusted administrator-controlled configuration: do not mount arbitrary files. It has precedence over other application configuration, so review all keys and avoid duplicate setting sources. The production template mounts it read-only and requires dedicated paths. Runtime UID/GID 1654 needs read access to secrets and certificates and write access to storage and key-ring only. Keep files private (0700 directories / 0400 or 0600 files) on an encrypted volume. Do not put credentials in compose variables, source, logs or image layers.
Required secret files: RuntimeDependencies__PostgresPassword, Kestrel__Certificates__Default__Password and WebSessions__KeyEncryptionCertificatePassword. For approved SMTP activation, provide VerificationEmail__Password. Mount api.pfx (server certificate with private key and chain), postgres-ca.pem (trusted issuing CA), and data-protection.pfx (dedicated key-ring encryption certificate with private key) in the TLS directory. Use separate real passwords and certificates; test credentials are disposable. Configure ALRABEE_ALLOWED_HOSTS, ALRABEE_DB_HOST (must match certificate SAN), ALRABEE_DB_NAME, ALRABEE_DB_USER (non-owner), ALRABEE_NETWORK and the four absolute host mount paths. Configure ALRABEE_IMAGE with an approved digest. The template defaults to loopback 8443, no HTTP listener, read-only root filesystem, dropped capabilities, no new privileges, bounded process count. Use a reviewed ingress with TLS passthrough or explicitly trusted TLS re-encryption. No broad host exposure or public DNS is provisioned here.

The operator applies migrations with a separate migration identity and applies runtime-grants.sql in the intended dedicated database. Provision a LOGIN that inherits only alrabee_runtime; validate the effective privileges and enforce TLS in server pg_hba.conf as well. The API uses Npgsql VerifyFull, current-schema readiness and private storage probes. No startup migration. Enable authentication, scanner, email, retention and workers only with approved complete settings; default feature switches are off. A secret manager must provision and rotate files, and restart the host for new values. Do not remove old key-encryption certificates until dependent keys are safely migrated or expired; certificate rotation still needs qualification.

## Reproduction
`bash infra/production/runtime-smoke.sh` on an isolated Linux CI runner with Docker, sudo, .NET SDK, curl and openssl. Creates a temporary CA, certificates, passwords, network, PostgreSQL 17 database and container image. Migrations applied using synthetic postgres admin; runtime connects using real restricted LOGIN, not SET ROLE. TLS client validates CA and DNS name; wrong PostgreSQL DNS alias must fail readiness while liveness remains healthy; restoring correct settings and restarting DB must recover. Checks the public job read via HTTP+real DB, HSTS, unknown CA/plaintext refusal, non-root/read-only mounts, TLS connection via pg_stat_ssl and rejection of TRUNCATE. All resources are synthetic and cleaned up. No production endpoint, full authenticated business journey, or external alert delivery tested. Hosted results must be checked before claiming success.

## Point-in-time recovery
The synthetic physical recovery drill creates a new isolated cluster, enables WAL archiving, takes a cold consistent base copy, inserts a second marker, records a named recovery point, inserts a third marker, archives WAL and recovers into another directory. It verifies that only the first two committed markers are present after promotion. Run using `docker run --rm --user postgres --entrypoint bash -v "$PWD/infra/production/pitr-smoke.sh:/pitr-smoke.sh:ro" postgres:17 /pitr-smoke.sh`. Native testing can provide PGBIN and PGSHARE for an installed server. Requires a non-root user. This proves basic physical WAL replay and precise restore-point selection, not production continuous backup, encryption of physical archives, offsite redundancy, live base backup, or RPO/RTO. The synthetic archive is temporary and deleted; never copy an active database directory.


## Offline preflight (REL-01)
For the documented loopback single-host Compose profile, an operator on the authorized
deployment host exports the intended nonsecret ALRABEE_* Compose variables into the
environment and runs `python3 infra/production/preflight.py` before any deployment.
The tool checks an immutable sha256 image reference (syntax only, not signature,
registry availability or owner approval), explicit hostnames, loopback IPv4 bind,
valid ports, required flags and authentication dependencies, and exact HTTPS web
origins on the allowed hostname list. Separate UI-origin hostnames must be approved
and accounted for explicitly in a reviewed alternative profile; this checker is
intentionally conservative rather than a general topology validator.

It checks mount paths and file metadata only: canonical absolute directories, no
overlap or symlinks, private owner-only permissions, UID 1654, writable storage/key
directories and required nonempty regular secret/certificate files with a single
hard link. Mount ancestors must be directories owned by root or runtime UID 1654,
without group/other write permission unless the sticky bit is set (for example,
a root-owned /tmp). Provision a dedicated trusted parent rather than using a
shared writable project directory. This rejects unsafe path metadata at check
time; it is not an atomic bind-mount operation or a guarantee against later
changes by a trusted administrator. Recheck immediately before deployment.
For this profile, the secret directory may contain only the three documented password
files plus VerificationEmail__Password when email is enabled. Other settings
must be reviewed explicitly instead of silently overriding security configuration
through KeyPerFile. No contents, file paths, host values or secret values are
printed in the result. Run as an authorized operator with access to inspect the
metadata; never weaken permissions to make the check pass.

This script is not invoked automatically by Compose and does not pull, start,
modify or deploy anything. A successful preflight is not evidence of actual
certificate validity or encryption at rest, database grants, TLS trust,
key restoration, effective process environment, image provenance, directory
contents outside the required files, network topology or staging acceptance.
Review the effective Compose configuration privately, verify the runtime user
and live dependencies in the approved isolated staging environment, then
obtain owner and independent reviewer approval. No live service is created here.
Synthetic unit tests: `python3 -m unittest discover -s infra/production -p test_preflight.py -v`.

Optional Data Protection certificate transition: see [QA-04 certificate transition](qa04-certificate-transition.md). Set the dedicated optional path only with its protected password file and certificate; preflight checks the pair.
