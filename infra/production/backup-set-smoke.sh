#!/usr/bin/env bash
# Synthetic disposable keys and ciphertext only.
set -euo pipefail
umask 077
cd "$(dirname "$0")"
root=$(mktemp -d)
cleanup() {
  for h in recovery signer other; do gpgconf --homedir "$root/$h" --kill all >/dev/null 2>&1 || true; done
  rm -rf -- "$root"
}
trap cleanup EXIT
mkdir -m 700 "$root"/{recovery,signer,other,set,staging}
make_key() {
  gpg --no-options --homedir "$root/$1" --batch --pinentry-mode loopback --passphrase '' --quick-generate-key "Synthetic $1 <test@example.invalid>" rsa2048 "$2" 1d >/dev/null 2>&1
  gpg --no-options --homedir "$root/$1" --batch --with-colons --list-keys | awk -F: '$1=="fpr"{print $10;exit}'
}
recipient=$(make_key recovery encr)
signer=$(make_key signer sign)
other=$(make_key other sign)
gpg --homedir "$root/recovery" --batch --export "$recipient" > "$root/recovery.pub"
gpg --homedir "$root/signer" --batch --export "$signer" > "$root/signer.pub"
gpg --homedir "$root/other" --batch --export "$other" > "$root/other.pub"
printf 'synthetic database' > "$root/database"
printf 'synthetic storage' > "$root/storage"
for name in database storage; do
  bash seal-backup.sh "$root/recovery.pub" "$recipient" "$root/set/$name.gpg" < "$root/$name"
done
setid=7ddac34b-f551-4cdf-bda9-899731506000
python3 backup-set.py sign "$root/set" "$root/signer" "$signer" "$setid" 24
verify() {
  python3 backup-set.py verify "$1" "$2" "$3" "$4" "$5" "$root/staging"
}
verified=$(verify "$root/set" "$root/signer.pub" "$signer" "$setid" 24)
for name in database storage; do
  bash open-backup.sh "$root/recovery" "$verified/$name.gpg" "$root/$name.restored"
  cmp "$root/$name" "$root/$name.restored"
done
deny() {
  local before after
  before=$(find "$root/staging" -mindepth 1 -maxdepth 1 -type d | wc -l)
  if verify "$@" >/dev/null 2>&1; then echo 'Unexpected backup set acceptance' >&2; exit 1; fi
  after=$(find "$root/staging" -mindepth 1 -maxdepth 1 -type d | wc -l)
  test "$before" = "$after"
}
deny "$root/set" "$root/signer.pub" "$signer" 7ddac34b-f551-4cdf-bda9-899731506001 24
deny "$root/set" "$root/signer.pub" "$signer" "$setid" 23
deny "$root/set" "$root/other.pub" "$signer" "$setid" 24
for scenario in altered swapped unsigned link wrong-signer manifest extra; do
  cp -a "$root/set" "$root/$scenario"
  case "$scenario" in
    altered) printf x >> "$root/$scenario/database.gpg" ;;
    swapped) mv "$root/$scenario/database.gpg" "$root/$scenario/tmp"; mv "$root/$scenario/storage.gpg" "$root/$scenario/database.gpg"; mv "$root/$scenario/tmp" "$root/$scenario/storage.gpg" ;;
    unsigned) rm "$root/$scenario/manifest.sig" ;;
    link) rm "$root/$scenario/database.gpg"; ln -s "$root/set/database.gpg" "$root/$scenario/database.gpg" ;;
    wrong-signer) rm "$root/$scenario/manifest.sig"; gpg --homedir "$root/other" --batch --local-user "$other" --output "$root/$scenario/manifest.sig" --detach-sign "$root/$scenario/manifest.json" ;;
    manifest) printf ' ' >> "$root/$scenario/manifest.json" ;;
    extra) printf x > "$root/$scenario/extra" ;;
  esac
  deny "$root/$scenario" "$root/signer.pub" "$signer" "$setid" 24
done
# Even a cryptographically valid signature cannot make malformed metadata acceptable.
for scenario in duplicate-key wrong-name bad-size bad-time; do
  cp -a "$root/set" "$root/$scenario"
  python3 - "$root/$scenario/manifest.json" "$scenario" <<'PYMETA'
import json, sys
from pathlib import Path
p = Path(sys.argv[1])
data = json.loads(p.read_text())
case = sys.argv[2]
if case == "duplicate-key":
    p.write_text('{"format":"duplicate",' + p.read_text()[1:])
else:
    if case == "wrong-name":
        data["objects"]["../unexpected.gpg"] = data["objects"].pop("storage.gpg")
    elif case == "bad-size":
        data["objects"]["database.gpg"]["size"] = True
    else:
        data["createdAt"] = "2026-02-31T00:00:00Z"
    p.write_text(json.dumps(data))
PYMETA
  rm "$root/$scenario/manifest.sig"
  gpg --no-options --homedir "$root/signer" --batch --local-user "$signer!" --output "$root/$scenario/manifest.sig" --detach-sign "$root/$scenario/manifest.json"
  deny "$root/$scenario" "$root/signer.pub" "$signer" "$setid" 24
done
if python3 backup-set.py sign "$root/set" "$root/signer" "$signer" "$setid" 24 >/dev/null 2>&1; then exit 1; fi
# Mutation of the source after verification does not change the verified copy.
printf x >> "$root/set/database.gpg"
cmp "$root/database" "$root/database.restored"
bash open-backup.sh "$root/recovery" "$verified/database.gpg" "$root/verified-again"
cmp "$root/database" "$root/verified-again"
echo 'QA06_BACKUP_MANIFEST passed: signed encrypted set, pinned signer, expected identity/schema, tampering/substitution/missing/symlink/extra denial, independent verified copy, no overwrite.'

# The physical profile is explicitly single-timeline. Real ciphertexts and
# signatures are used here; this is not a PostgreSQL replay/continuity test.
physical="$root/physical"
mkdir -m 700 "$physical"
cp "$root/set/storage.gpg" "$physical/base.tar.gpg"
wal1=000000010000000000000001.gpg
wal2=000000010000000000000002.gpg
mixed=000000020000000000000002.gpg
zero=000000000000000000000002.gpg
cp "$root/set/storage.gpg" "$physical/$wal1"
cp "$root/set/storage.gpg" "$physical/$wal2"
physical_verify() {
  python3 backup-set.py verify "$1" "$root/signer.pub" "$signer" "$setid" 123456 "$root/staging" --physical
}
physical_sign() {
  python3 backup-set.py sign "$1" "$root/signer" "$signer" "$setid" 123456 --physical
}
physical_sign "$physical"
physical_verify "$physical" >/dev/null
for scenario in mixed zero; do
  invalid="$root/physical-$scenario"
  cp -a "$physical" "$invalid"
  replacement=$mixed
  if [[ "$scenario" == zero ]]; then replacement=$zero; fi
  mv "$invalid/$wal2" "$invalid/$replacement"
  if [[ "$scenario" == zero ]]; then
    mv "$invalid/$wal1" "$invalid/000000000000000000000001.gpg"
  fi
  # Independently construct and sign malformed inventory to test verification.
  python3 - "$invalid" "$wal1" "$wal2" "$replacement" "$scenario" <<'PYTIMELINE'
import json, sys
from pathlib import Path
folder, first, second, replacement, scenario = sys.argv[1:]
path = Path(folder) / "manifest.json"
manifest = json.loads(path.read_text())
manifest["objects"][replacement] = manifest["objects"].pop(second)
if scenario == "zero":
    manifest["objects"]["000000000000000000000001.gpg"] = manifest["objects"].pop(first)
path.write_text(json.dumps(manifest))
PYTIMELINE
  rm "$invalid/manifest.sig"
  gpg --no-options --homedir "$root/signer" --batch --local-user "$signer!" --output "$invalid/manifest.sig" --detach-sign "$invalid/manifest.json"
  before=$(find "$root/staging" -mindepth 1 -maxdepth 1 -type d | wc -l)
  if physical_verify "$invalid" >/dev/null 2>&1; then
    echo "Unexpected physical timeline acceptance: $scenario" >&2; exit 1
  fi
  [[ "$before" = "$(find "$root/staging" -mindepth 1 -maxdepth 1 -type d | wc -l)" ]]
  rm "$invalid/manifest.json" "$invalid/manifest.sig"
  if physical_sign "$invalid" >/dev/null 2>&1; then
    echo "Unexpected physical timeline signing: $scenario" >&2; exit 1
  fi
  [[ ! -e "$invalid/manifest.json" && ! -e "$invalid/manifest.sig" ]]
done
echo 'QA06_PHYSICAL_TIMELINE passed: single nonzero timeline, mixed/zero signed inventories denied, no verified copy or signature on rejection.'
