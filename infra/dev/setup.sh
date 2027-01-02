#!/usr/bin/env bash
# Local full-stack development environment for AlRabee (API + PostgreSQL + Mailpit + web).
# Everything generated here (certificates, keys, passwords, the TOTP seed) is local-only and
# written to <repo>/.dev, which is git-ignored. Never reuse these values outside a developer machine.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
DEV="$ROOT/.dev"
mkdir -p "$DEV"/{certs,keys,storage}
chmod 700 "$DEV"
cd "$DEV"

secret() { openssl rand -hex 16; }
[ -f secrets.env ] || cat > secrets.env <<S
PG_PASSWORD=$(secret)
CERT_PASSWORD=$(secret)
DP_PASSWORD=$(secret)
ADMIN_PASSWORD=Dev-$(secret)
ADMIN_SEED=$(openssl rand -hex 20)
S
chmod 600 secrets.env
. ./secrets.env

# 1. Development CA and HTTPS certificate for localhost (API, Next dev server and Mailpit STARTTLS).
if [ ! -f certs/localhost.pfx ]; then
  openssl req -x509 -newkey rsa:2048 -nodes -days 825 -subj "/CN=AlRabee Dev CA" -keyout certs/ca.key -out certs/ca.crt >/dev/null 2>&1
  openssl req -newkey rsa:2048 -nodes -subj "/CN=localhost" -keyout certs/localhost.key -out certs/localhost.csr >/dev/null 2>&1
  printf 'subjectAltName=DNS:localhost,IP:127.0.0.1,DNS:mailpit\nextendedKeyUsage=serverAuth\n' > certs/san.ext
  openssl x509 -req -in certs/localhost.csr -CA certs/ca.crt -CAkey certs/ca.key -CAcreateserial -days 825 -extfile certs/san.ext -out certs/localhost.crt >/dev/null 2>&1
  openssl pkcs12 -export -inkey certs/localhost.key -in certs/localhost.crt -out certs/localhost.pfx -passout "pass:$CERT_PASSWORD"
  # Certificate that encrypts the ASP.NET Data Protection key ring for web sessions.
  openssl req -x509 -newkey rsa:2048 -nodes -days 825 -subj "/CN=AlRabee Dev DataProtection" -keyout certs/dp.key -out certs/dp.crt >/dev/null 2>&1
  openssl pkcs12 -export -inkey certs/dp.key -in certs/dp.crt -out certs/dp.pfx -passout "pass:$DP_PASSWORD"
  echo "Trust $DEV/certs/ca.crt in your OS/browser (or set NODE_EXTRA_CA_CERTS) to avoid certificate warnings."
fi

# 2. PostgreSQL 17 and Mailpit (SMTP with required STARTTLS, web UI on http://localhost:8025).
docker inspect alrabee-dev-db >/dev/null 2>&1 || docker run -d --name alrabee-dev-db -p 127.0.0.1:5433:5432 \
  -e POSTGRES_PASSWORD="$PG_PASSWORD" -e POSTGRES_DB=alrabee postgres:17 >/dev/null
docker inspect alrabee-dev-mail >/dev/null 2>&1 || docker run -d --name alrabee-dev-mail -p 127.0.0.1:1025:1025 -p 127.0.0.1:8025:8025 \
  -v "$DEV/certs:/certs:ro" -e MP_SMTP_TLS_CERT=/certs/localhost.crt -e MP_SMTP_TLS_KEY=/certs/localhost.key \
  -e MP_SMTP_REQUIRE_STARTTLS=1 -e MP_SMTP_AUTH_ACCEPT_ANY=1 axllent/mailpit >/dev/null
until docker exec alrabee-dev-db pg_isready -U postgres -d alrabee >/dev/null 2>&1; do sleep 1; done

# 3. API environment.
cat > api.env <<E
ASPNETCORE_ENVIRONMENT=Development
ASPNETCORE_URLS=
Kestrel__Endpoints__Https__Url=https://127.0.0.1:8443
Kestrel__Endpoints__Https__Certificate__Path=$DEV/certs/localhost.pfx
Kestrel__Endpoints__Https__Certificate__Password=$CERT_PASSWORD
RuntimeDependencies__Enabled=true
RuntimeDependencies__RequireCurrentSchema=true
RuntimeDependencies__PostgresHost=127.0.0.1
RuntimeDependencies__PostgresPort=5433
RuntimeDependencies__PostgresDatabase=alrabee
RuntimeDependencies__PostgresUsername=postgres
RuntimeDependencies__PostgresPassword=$PG_PASSWORD
RuntimeDependencies__StorageRoot=$DEV/storage
PublicSessions__Enabled=true
WebSessions__Enabled=true
WebSessions__Origin=https://localhost:3000
WebSessions__KeyRingDirectory=$DEV/keys
WebSessions__KeyEncryptionCertificatePath=$DEV/certs/dp.pfx
WebSessions__KeyEncryptionCertificatePassword=$DP_PASSWORD
StaffAuthentication__Enabled=true
StaffAuthentication__WebEnabled=true
StaffAuthentication__WebOrigin=https://localhost:3000
DistributedCredentialLimits__Enabled=true
SessionMaintenance__Enabled=true
VerificationEmail__Enabled=true
VerificationEmail__Host=localhost
VerificationEmail__Port=1025
VerificationEmail__Username=dev
VerificationEmail__Password=dev
VerificationEmail__From=no-reply@alrabee.local
CvScanner__DevelopmentHeuristic=true
NotificationWorker__Enabled=true
E
chmod 600 api.env

# 4. Schema migrations.
cd "$ROOT/backend"
dotnet tool restore >/dev/null
dotnet restore AlRabee.sln -v quiet
ALRABEE_MIGRATION_CONNECTION="Host=127.0.0.1;Port=5433;Database=alrabee;Username=postgres;Password=$PG_PASSWORD" \
  dotnet ef database update --project src/AlRabee.Infrastructure --startup-project src/AlRabee.Infrastructure
dotnet build src/AlRabee.Api -c Debug -v quiet

# 5. First administrator with every permission (offline provisioning; secrets via stdin only).
if [ ! -f "$DEV/e2e-admin.json" ]; then
  CODE=$(python3 - "$ADMIN_SEED" <<'PY'
import hmac,hashlib,struct,time,sys
c=int(time.time()//30); h=hmac.new(bytes.fromhex(sys.argv[1]),struct.pack('>Q',c),hashlib.sha1).digest(); o=h[-1]&15
print('%06d'%((struct.unpack('>I',h[o:o+4])[0]&0x7fffffff)%1000000))
PY
)
  printf '{"email":"admin@alrabee.local","name":"مدير التطوير","password":"%s","seedHex":"%s","enrollmentCode":"%s","permissions":["ReviewStaffing","PrepareJob","PublishJob","EditJob","CloseJob","ManageApplications","ReadCandidateDocuments","CoordinateInterviews","ReviewOrganizations","ManageUsers","ReviewReports","ReadAudit","ManageStaff","ManagePrivacy"]}' \
    "$ADMIN_PASSWORD" "$ADMIN_SEED" "$CODE" | (set -a; . "$DEV/api.env"; set +a; dotnet src/AlRabee.Api/bin/Debug/net10.0/AlRabee.Api.dll --provision-staff)
  printf '{"email":"admin@alrabee.local","password":"%s","seed":"%s"}\n' "$ADMIN_PASSWORD" "$ADMIN_SEED" > "$DEV/e2e-admin.json"
  chmod 600 "$DEV/e2e-admin.json"
fi
echo "Setup complete. Start with: infra/dev/run-api.sh  and  (cd apps/web && npm run dev)"
echo "Admin sign-in details and TOTP seed: $DEV/e2e-admin.json (add the seed to an authenticator app as hex/base32)."
