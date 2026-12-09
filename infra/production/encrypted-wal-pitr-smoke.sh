#!/usr/bin/env bash
# Disposable synthetic recovery drill only; not a live PostgreSQL archive_command installer.
set -euo pipefail
umask 077
export LC_ALL=C
PGBIN=${PGBIN:-$(pg_config --bindir)}
PGSHARE=${PGSHARE:-$(pg_config --sharedir)}
scripts=$(cd "$(dirname "$0")" && pwd)
root=$(mktemp -d /tmp/alrabee-wal-crypto-XXXXXX)
source="$root/source"; restored="$root/restored"; archive="$root/archive"; socket="$root/socket"
recovery="$root/recovery"; public="$root/recipient.gpg"
mkdir -m 700 "$archive" "$socket" "$recovery" "$root/signer" "$root/verified"
cleanup(){
  for data in "$source" "$restored"; do
    if [[ -f "$data/postmaster.pid" ]]; then "$PGBIN/pg_ctl" -D "$data" -m fast -w stop >/dev/null 2>&1 || true; fi
  done
  for home in "$recovery" "$root/signer" "$root/public-only"; do
    gpgconf --homedir "$home" --kill all >/dev/null 2>&1 || true
  done
  rm -rf -- "$root"
}
trap cleanup EXIT
# Deliberately disposable unprotected private key; only the public key is used for archiving.
gpg --no-options --homedir "$recovery" --batch --pinentry-mode loopback --passphrase '' --quick-generate-key 'Synthetic WAL recovery <wal@example.invalid>' rsa2048 encr 1d >/dev/null 2>&1
fingerprint=$(gpg --no-options --homedir "$recovery" --batch --with-colons --list-keys | awk -F: '$1=="fpr"{print $10;exit}')
gpg --no-options --homedir "$recovery" --batch --export "$fingerprint" > "$public"
port=55468
start(){ "$PGBIN/pg_ctl" -D "$1" -l "$root/postgres.log" -o "-h '' -k $socket -p $port" -w start >/dev/null; }
stop(){ "$PGBIN/pg_ctl" -D "$1" -m fast -w stop >/dev/null; }
sql(){
  printf '%s\n' "$1" > "$root/query.sql"
  local result
  result=$("$PGBIN/pgbench" -h "$socket" -p "$port" -U qa_owner -d postgres -n -c 1 -t 1 -f "$root/query.sql") || return 1
  grep -Eq 'number of transactions actually processed: 1/1' <<< "$result" || return 1
  grep -Eq 'number of failed transactions: 0 ' <<< "$result" || return 1
}
"$PGBIN/initdb" -D "$source" -L "$PGSHARE" -U qa_owner --auth=trust --locale=C.UTF-8 --encoding=UTF8 >/dev/null
# The sealed archive publishes ciphertext atomically and refuses overwrite.
cat >> "$source/postgresql.conf" <<CONF
archive_mode = on
archive_command = 'bash "$scripts/seal-backup.sh" "$public" "$fingerprint" "$archive/%f.gpg" < "%p"'
wal_level = replica
CONF
start "$source"
sql 'CREATE TABLE synthetic_wal(id integer PRIMARY KEY); INSERT INTO synthetic_wal VALUES (1);'
stop "$source"
# Capture a stopped disposable cluster directly into a sealed stream. Do not retain a plaintext base copy.
system_id=$("$PGBIN/pg_controldata" "$source" | awk -F': *' '$1=="Database system identifier"{print $2}')
[[ "$system_id" =~ ^[0-9]{1,20}$ ]]
base="$root/base.tar.gpg"
tar -cf - -C "$source" . | bash "$scripts/seal-backup.sh" "$public" "$fingerprint" "$base"
[[ -s "$base" && $(stat -c '%a' "$base") == 600 && ! -e "$restored" ]]
base_bytes=$(stat -c '%s' "$base")
start "$source"
sql "INSERT INTO synthetic_wal VALUES (2); SELECT pg_create_restore_point('alrabee_encrypted_wal_target'); INSERT INTO synthetic_wal VALUES (3); SELECT pg_switch_wal();"
for ((i=0;i<60;i++)); do
  if ! compgen -G "$source/pg_wal/archive_status/*.ready" >/dev/null && compgen -G "$archive/????????????????????????.gpg" >/dev/null; then break; fi
  sleep 1
done
if compgen -G "$source/pg_wal/archive_status/*.ready" >/dev/null; then echo 'Encrypted WAL archiving did not finish' >&2; exit 1; fi
shopt -s nullglob
segments=("$archive/"????????????????????????.gpg)
(( ${#segments[@]} > 0 ))
for file in "$archive/"*; do
  [[ -f "$file" && ! -L "$file" && "${file##*/}" =~ ^[A-F0-9]{24}\.gpg$ ]]
  [[ $(stat -c '%a' "$file") == 600 ]]
done
sql "DO \$\$ BEGIN IF (SELECT array_agg(id ORDER BY id) FROM synthetic_wal) IS DISTINCT FROM ARRAY[1,2,3] THEN RAISE EXCEPTION 'source marker missing'; END IF; END \$\$;"
stop "$source"
# Corruption and absence of private key must not publish any plaintext.
cp "${segments[0]}" "$root/damaged.gpg"
truncate -s -16 "$root/damaged.gpg"
if bash "$scripts/open-backup.sh" "$recovery" "$root/damaged.gpg" "$root/rejected-wal" >/dev/null 2>&1; then echo 'Damaged ciphertext accepted' >&2; exit 1; fi
[[ ! -e "$root/rejected-wal" ]]
mkdir -m 700 "$root/public-only"
gpg --no-options --homedir "$root/public-only" --batch --import "$public" >/dev/null 2>&1
if bash "$scripts/open-backup.sh" "$root/public-only" "${segments[0]}" "$root/no-private-key" >/dev/null 2>&1; then echo 'Missing private key accepted' >&2; exit 1; fi
[[ ! -e "$root/no-private-key" ]]
gpgconf --homedir "$root/public-only" --kill all >/dev/null 2>&1 || true
# Transfer only ciphertexts to the disposable recovery directory (not an offsite service).
# Sign a closed ciphertext inventory with a distinct synthetic signing identity.
# The expected UUID and cluster identifier are retained outside the archive.
mv -- "$base" "$archive/base.tar.gpg"
gpg --no-options --homedir "$root/signer" --batch --pinentry-mode loopback --passphrase '' --quick-generate-key 'Synthetic physical archive signer <archive@example.invalid>' rsa2048 sign 1d >/dev/null 2>&1
signer=$(gpg --no-options --homedir "$root/signer" --batch --with-colons --list-keys | awk -F: '$1=="fpr"{print $10;exit}')
gpg --no-options --homedir "$root/signer" --batch --export "$signer" > "$root/signer.pub"
set_id=$(python3 -c 'import uuid; print(uuid.uuid4())')
python3 "$scripts/backup-set.py" sign "$archive" "$root/signer" "$signer" "$set_id" "$system_id" --physical
mv -- "$archive" "$root/recovery-set"
archive="$root/recovery-set"
verify(){ python3 "$scripts/backup-set.py" verify "$1" "$root/signer.pub" "$signer" "$2" "$3" "$root/verified" --physical; }
deny(){
  local before after
  before=$(find "$root/verified" -mindepth 1 -maxdepth 1 -type d | wc -l)
  if verify "$@" >/dev/null 2>&1; then echo 'Invalid physical set accepted' >&2; exit 1; fi
  after=$(find "$root/verified" -mindepth 1 -maxdepth 1 -type d | wc -l)
  [[ "$before" = "$after" ]]
}
deny "$archive" 00000000-0000-0000-0000-000000000001 "$system_id"
deny "$archive" "$set_id" 1
# Substitution with another well-formed encrypted object must fail the signed digest.
segment_name=${segments[0]##*/}
mv -- "$archive/$segment_name" "$root/segment.original"
cp -- "$archive/base.tar.gpg" "$archive/$segment_name"
deny "$archive" "$set_id" "$system_id"
rm -- "$archive/$segment_name"
deny "$archive" "$set_id" "$system_id"
mv -- "$root/segment.original" "$archive/$segment_name"
# Reject unexpected files, missing signature, and a mismatched public signer.
printf x > "$archive/unexpected.gpg"
deny "$archive" "$set_id" "$system_id"
rm -- "$archive/unexpected.gpg"
mv -- "$archive/manifest.sig" "$root/manifest.sig"
deny "$archive" "$set_id" "$system_id"
mv -- "$root/manifest.sig" "$archive/manifest.sig"
if python3 "$scripts/backup-set.py" verify "$archive" "$public" "$signer" "$set_id" "$system_id" "$root/verified" --physical >/dev/null 2>&1; then exit 1; fi
verified=$(verify "$archive" "$set_id" "$system_id")
# Use only the authenticated copy, even if the original is subsequently altered.
printf x >> "$archive/$segment_name"
archive="$verified"
base="$archive/base.tar.gpg"
# A truncated physical base must fail closed before extraction.
cp "$base" "$root/damaged-base.gpg"
truncate -s -16 "$root/damaged-base.gpg"
if bash "$scripts/open-backup.sh" "$recovery" "$root/damaged-base.gpg" "$root/rejected-base" >/dev/null 2>&1; then
  echo 'Damaged physical base accepted' >&2; exit 1
fi
[[ ! -e "$root/rejected-base" && ! -e "$restored" ]]
SECONDS=0
mkdir -m 700 "$restored"
bash "$scripts/open-backup.sh" "$recovery" "$base" "$root/verified-base.tar"
# This archive is produced solely by this disposable drill, never an arbitrary uploaded tarball.
tar -xf "$root/verified-base.tar" -C "$restored"
rm -- "$root/verified-base.tar"
base_restore_seconds=$SECONDS
[[ -f "$restored/PG_VERSION" && ! -e "$restored/postmaster.pid" ]]
restored_id=$("$PGBIN/pg_controldata" "$restored" | awk -F': *' '$1=="Database system identifier"{print $2}')
[[ "$restored_id" == "$system_id" ]]
# Decrypt into a separate private temporary file; only copy verified output to PostgreSQL's requested path.
cat > "$root/restore-wal.sh" <<'RESTORE'
#!/usr/bin/env bash
set -euo pipefail
umask 077
scripts=$1; recovery=$2; archive=$3; name=$4; target=$5
[[ "$name" =~ ^[A-F0-9]{24}$ ]] || exit 1
[[ -f "$archive/$name.gpg" ]] || exit 1
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
bash "$scripts/open-backup.sh" "$recovery" "$archive/$name.gpg" "$tmp/verified" >/dev/null 2>&1
cp -- "$tmp/verified" "$target"
RESTORE
cat >> "$restored/postgresql.conf" <<CONF
restore_command = 'bash "$root/restore-wal.sh" "$scripts" "$recovery" "$archive" "%f" "%p"'
recovery_target_name = 'alrabee_encrypted_wal_target'
recovery_target_action = 'promote'
archive_mode = off
CONF
touch "$restored/recovery.signal"
SECONDS=0
start "$restored"
for ((i=0;i<60;i++)); do
  if sql "DO \$\$ BEGIN IF pg_is_in_recovery() THEN RAISE EXCEPTION 'recovering'; END IF; END \$\$;" 2>/dev/null; then break; fi
  sleep 1
done
sql "DO \$\$ BEGIN IF pg_is_in_recovery() OR (SELECT array_agg(id ORDER BY id) FROM synthetic_wal) IS DISTINCT FROM ARRAY[1,2] THEN RAISE EXCEPTION 'incorrect encrypted WAL recovery'; END IF; END \$\$;"
# Prove PostgreSQL actually consumed an archived segment, rather than only local pg_wal.
grep -Eq 'restored log file "[A-F0-9]{24}" from archive' "$root/postgres.log"
echo 'QA06_SIGNED_PHYSICAL_SET passed: pinned signer, expected set/cluster identity, exact ciphertext inventory, substitution/missing/extra/signature denial and verified-copy WAL replay.'
echo "QA06_ENCRYPTED_PHYSICAL_BASE passed: baseCiphertextBytes=$base_bytes baseRestoreSeconds=$base_restore_seconds corruptedBaseDenied=true recoveredFromCiphertext=true"
echo "QA06_ENCRYPTED_WAL_PITR passed: encryptedSegments=${#segments[@]} recoverySeconds=$SECONDS corruptedDenied=true missingPrivateKeyDenied=true targetMarkers=1,2 laterMarkerAbsent=true"
