#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
mode=${1:-}
case "$mode" in ""|--backup-drill|--backup-export|--backup-import|--migration-inventory-self-test) ;; *) echo "Unknown synthetic schema drill mode" >&2; exit 2;; esac
# Derive the expected schema version from the checked-out migration inventory,
# not from the signed backup or the restored database.
shopt -s nullglob
migration_files=(backend/src/AlRabee.Infrastructure/Persistence/Migrations/[0-9]*.Designer.cs)
migration_count=${#migration_files[@]}
(( migration_count > 0 ))
shopt -u nullglob
# Compare exact migration identifiers, not only the number of rows.
migration_ids=()
for migration_file in "${migration_files[@]}"; do
  migration_id=${migration_file##*/}
  migration_ids+=("${migration_id%.Designer.cs}")
done
expected_migration_ids=$(printf '%s\n' "${migration_ids[@]}" | LC_ALL=C sort)
migration_inventory_matches() {
  local observed
  observed=$(printf '%s\n' "$1" | LC_ALL=C sort) || return 1
  [[ "$observed" == "$expected_migration_ids" ]]
}
migration_inventory_self_test() {
  local replaced missing extra duplicate first invalid
  replaced=$(printf '%s\n' "$expected_migration_ids" | sed '1s/.*/20000101000000_UnexpectedSyntheticMigration/')
  missing=$(printf '%s\n' "$expected_migration_ids" | sed '1d')
  first=$(printf '%s\n' "$expected_migration_ids" | sed -n '1p')
  extra="$expected_migration_ids"$'\n'"20000101000000_UnexpectedSyntheticMigration"
  duplicate="$expected_migration_ids"$'\n'"$first"
  migration_inventory_matches "$expected_migration_ids" || return 1
  migration_inventory_matches "$(printf '%s\n' "$expected_migration_ids" | tac)" || return 1
  # The original count-only gate would accept the substituted migration.
  [[ "$(printf '%s\n' "$replaced" | wc -l)" == "$migration_count" ]] || return 1
  for invalid in "$replaced" "$missing" "$extra" "$duplicate" ""; do
    if migration_inventory_matches "$invalid"; then
      echo "Unexpected migration inventory acceptance" >&2
      return 1
    fi
  done
  echo "QA06_MIGRATION_INVENTORY passed: exact and reordered accepted; same-count substitution, missing, extra, duplicate and empty denied."
}
if [[ "$mode" == --migration-inventory-self-test ]]; then
  migration_inventory_self_test
  exit 0
fi
if [[ "$mode" == --backup-drill || "$mode" == --backup-export || "$mode" == --backup-import ]]; then
  migration_inventory_self_test
fi
if [[ "$mode" == --backup-export || "$mode" == --backup-import ]]; then
  : "${RUNNER_TEMP:?Isolated CI runner required}"
  : "${ALRABEE_BACKUP_DRILL_STATE:?Private synthetic state required}"
  [[ "$ALRABEE_BACKUP_DRILL_STATE" == "$RUNNER_TEMP"/alrabee-offsite-* ]]
  [[ -d "$ALRABEE_BACKUP_DRILL_STATE" && ! -L "$ALRABEE_BACKUP_DRILL_STATE" ]]
  [[ "$(stat -c '%a' "$ALRABEE_BACKUP_DRILL_STATE")" == 700 ]]
  [[ "$(stat -c '%u' "$ALRABEE_BACKUP_DRILL_STATE")" == "$(id -u)" ]]
  [[ "$(realpath -e "$ALRABEE_BACKUP_DRILL_STATE")" == "$ALRABEE_BACKUP_DRILL_STATE" ]]
  if [[ "$mode" == --backup-export ]]; then
    [[ -z "$(ls -A "$ALRABEE_BACKUP_DRILL_STATE")" ]]
  fi
fi
container="alrabee-schema-$$"
password="$(openssl rand -hex 24)"
docker run -d --name "$container" -e POSTGRES_PASSWORD="$password" -e POSTGRES_DB=alrabee_test -e POSTGRES_INITDB_ARGS="--locale=C.UTF-8 --encoding=UTF8" -p 127.0.0.1::5432 postgres:17 >/dev/null
backup_root=""
cleanup() {
  docker rm -f "$container" >/dev/null 2>&1 || true
  if [[ -n "$backup_root" ]]; then
    gpgconf --homedir "$backup_root/recovery" --kill all >/dev/null 2>&1 || true
    gpgconf --homedir "$backup_root/signer" --kill all >/dev/null 2>&1 || true
    rm -rf -- "$backup_root"
  fi
}
trap cleanup EXIT
ready=false
# Do not mistake the socket-only initdb server for the final TCP server.
for ((i=0; i<60; i++)); do
  if docker exec "$container" pg_isready -h 127.0.0.1 -p 5432 -U postgres -d alrabee_test >/dev/null 2>&1; then ready=true; break; fi
  sleep 1
done
if [[ "$ready" != true ]]; then
  echo "PostgreSQL final TCP listener did not become ready" >&2
  exit 1
fi
verify_migration_history() {
  local database=$1 observed
  observed=$(docker exec "$container" psql -XAt -v ON_ERROR_STOP=1 -U postgres -d "$database" -c 'SELECT "MigrationId" FROM public."__EFMigrationsHistory"') || return 1
  if ! migration_inventory_matches "$observed"; then
    echo "Database migration history differs from checked-out migration inventory" >&2
    return 1
  fi
  echo "QA06_MIGRATION_HISTORY passed: all $migration_count migration identifiers match."
}
restore_backup() {
  local input_set=$1
  verified=$(python3 ../infra/production/backup-set.py verify "$input_set" "$backup_root/signer.pub" "$signer" "$setid" "$migration_count" "$backup_root/staging")
  bash ../infra/production/open-backup.sh "$backup_root/recovery" "$verified/database.gpg" "$backup_root/database.dump"
  docker cp "$backup_root/database.dump" "$container:/tmp/alrabee-synthetic.dump"
  rm -f -- "$backup_root/database.dump"
  docker exec "$container" createdb -U postgres alrabee_restore
  docker exec "$container" pg_restore -U postgres -d alrabee_restore --exit-on-error --no-owner --no-privileges /tmp/alrabee-synthetic.dump
  verify_migration_history alrabee_restore
  restored="$(docker exec -i "$container" psql -XAt -v ON_ERROR_STOP=1 -v expected_migrations="$migration_count" -U postgres -d alrabee_restore <<'SQL'
SELECT (SELECT count(*) FROM public."__EFMigrationsHistory") = :expected_migrations
 AND (SELECT count(*) FROM information_schema.tables WHERE table_schema='recruitment' AND table_type='BASE TABLE') = 38
 AND EXISTS (SELECT 1 FROM recruitment."Users" WHERE "Id"='7b16cf14-3b01-4da4-8201-4b00f82d1910' AND "NormalizedEmail"='BACKUP-DRILL@EXAMPLE.INVALID')
 AND EXISTS (SELECT 1 FROM recruitment."AuditEvents" WHERE "Action"='Synthetic.Backup')
 AND EXISTS (SELECT 1 FROM pg_trigger WHERE tgname='audit_events_append_only' AND tgenabled='O');
SQL
)"
  test "$restored" = "t"
  docker exec -i "$container" psql -X -v ON_ERROR_STOP=1 -U postgres -d alrabee_restore <<'SQL'
DO $$ BEGIN
  BEGIN
    DELETE FROM recruitment."AuditEvents" WHERE "Action"='Synthetic.Backup';
    RAISE EXCEPTION 'Restored append-only guard did not reject mutation';
  EXCEPTION WHEN raise_exception THEN
    IF SQLERRM <> 'Audit events are append only' THEN RAISE; END IF;
  END;
END $$;
SQL
  docker exec "$container" mkdir -m 700 /tmp/restored-storage
  # Synthetic private file backup/restore; compare bytes against restored metadata, never real CVs.
  bash ../infra/production/open-backup.sh "$backup_root/recovery" "$verified/storage.gpg" "$backup_root/storage.tar"
  docker cp "$backup_root/storage.tar" "$container:/tmp/synthetic-storage.tar"
  rm -f -- "$backup_root/storage.tar"
  docker exec "$container" tar -xf /tmp/synthetic-storage.tar -C /tmp/restored-storage
  expected="$(docker exec -i "$container" psql -XAt -v ON_ERROR_STOP=1 -U postgres -d alrabee_restore <<'SQL'
SELECT "Digest" FROM recruitment."DocumentSecurity" WHERE "DocumentId"='4fb4166b-98d5-43c1-9787-27c1aed5d779' AND "Status"='Clean';
SQL
)"
  actual="$(docker exec "$container" sha256sum /tmp/restored-storage/cv-4fb4166b98d543c1978727c1aed5d779.pdf | cut -d' ' -f1 | tr '[:lower:]' '[:upper:]')"
  test "$expected" = "$actual"
  echo "QA06_SIGNED_RESTORE passed: pinned manifest verified before decryption and restore."
  echo "Synthetic encrypted database/file backup/restore passed: $migration_count migrations, 38 tables, marker, audit guard, CV digest."
}
if [[ "$mode" == --backup-import ]]; then
  umask 077
  backup_root=$ALRABEE_BACKUP_DRILL_STATE
  [[ ! -e "$backup_root/upload" && ! -e "$backup_root/set" ]]
  signer=$(cat "$backup_root/signer-fingerprint")
  setid=$(cat "$backup_root/set-id")
  download="$backup_root/download"
  [[ -d "$download" && ! -L "$download" ]]
  chmod 700 "$download"
  for name in database.gpg storage.gpg manifest.json manifest.sig; do
    [[ -f "$download/$name" && ! -L "$download/$name" ]]
    chmod 600 "$download/$name"
  done
  cd backend
  restore_backup "$download"
  echo "QA06_OFFSITE_RESTORE passed: downloaded encrypted artifact, fresh PostgreSQL container, schema and CV digest verified."
  exit 0
fi
port="$(docker port "$container" 5432/tcp | head -n1 | cut -d: -f2)"
export ALRABEE_SCHEMA_TEST_CONNECTION="Host=127.0.0.1;Port=$port;Database=alrabee_test;Username=postgres;Password=$password"
if [[ "$mode" == --backup-drill || "$mode" == --backup-export ]]; then export ALRABEE_SYNTHETIC_BACKUP_DRILL=1; else unset ALRABEE_SYNTHETIC_BACKUP_DRILL; fi
cd backend
dotnet test ../tests/backend/AlRabee.PersistenceTests/AlRabee.PersistenceTests.csproj -c Release --logger 'trx;LogFileName=persistence.trx' --results-directory ../test-results/schema --collect "XPlat Code Coverage"
grep -q 'QA03_HTTP_DB_JOURNEY passed:' ../test-results/schema/persistence.trx
grep -q 'QA04_PROTECTED_KEY_RESTORE passed:' ../test-results/schema/persistence.trx
grep -q 'QA04_CERTIFICATE_DB_TRANSITION passed:' ../test-results/schema/persistence.trx


if [[ "$mode" == --backup-drill || "$mode" == --backup-export ]]; then
  # Only this script's newly created disposable container is addressed.
  umask 077
  if [[ "$mode" == --backup-export ]]; then
    backup_root=$ALRABEE_BACKUP_DRILL_STATE
  else
    backup_root=$(mktemp -d)
  fi
  mkdir -m 700 "$backup_root"/{recovery,signer,set,staging}
  # Ephemeral, unprotected private key is ONLY for this disposable synthetic drill.
  gpg --no-options --homedir "$backup_root/recovery" --batch --pinentry-mode loopback --passphrase '' --quick-generate-key 'Synthetic QA only <backup@example.invalid>' rsa2048 encr 1d
  fingerprint=$(gpg --no-options --homedir "$backup_root/recovery" --batch --with-colons --list-keys | awk -F: '$1=="fpr"{print $10;exit}')
  gpg --no-options --homedir "$backup_root/recovery" --batch --export "$fingerprint" > "$backup_root/public.gpg"
  # Separate signing identity: only synthetic test key, not the decryption recipient.
  gpg --no-options --homedir "$backup_root/signer" --batch --pinentry-mode loopback --passphrase '' --quick-generate-key 'Synthetic backup signer <signer@example.invalid>' rsa2048 sign 1d
  signer=$(gpg --no-options --homedir "$backup_root/signer" --batch --with-colons --list-keys | awk -F: '$1=="fpr"{print $10;exit}')
  gpg --no-options --homedir "$backup_root/signer" --batch --export "$signer" > "$backup_root/signer.pub"
  setid=$(python3 -c 'import uuid; print(uuid.uuid4())')
  verify_migration_history alrabee_test
  # Seal both objects before signing the closed set. The synthetic fixture is quiescent.
  docker exec "$container" pg_dump -U postgres -d alrabee_test -Fc --no-owner --no-privileges |
    bash ../infra/production/seal-backup.sh "$backup_root/public.gpg" "$fingerprint" "$backup_root/set/database.gpg"
  docker exec "$container" sh -ceu 'mkdir -m 700 /tmp/synthetic-storage; printf "%s" "%PDF-1.7 synthetic backup marker" > /tmp/synthetic-storage/cv-4fb4166b98d543c1978727c1aed5d779.pdf'
  docker exec "$container" tar -cf - -C /tmp/synthetic-storage . |
    bash ../infra/production/seal-backup.sh "$backup_root/public.gpg" "$fingerprint" "$backup_root/set/storage.gpg"
  python3 ../infra/production/backup-set.py sign "$backup_root/set" "$backup_root/signer" "$signer" "$setid" "$migration_count"
  if [[ "$mode" == --backup-export ]]; then
    printf '%s\n' "$setid" > "$backup_root/set-id"
    printf '%s\n' "$signer" > "$backup_root/signer-fingerprint"
    # Only the four encrypted/signed files are exported. The private keys and
    # expected identity remain on this runner, outside the upload directory.
    mv "$backup_root/set" "$backup_root/upload"
    # Fail closed if the source container cannot be destroyed before upload.
    docker rm -f "$container" >/dev/null
    backup_root=""
    echo "QA06_OFFSITE_EXPORT passed: source container removed."
  else
    restore_backup "$backup_root/set"
  fi
fi
