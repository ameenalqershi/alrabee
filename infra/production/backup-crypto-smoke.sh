#!/usr/bin/env bash
# Synthetic key and payload only, never accesses actual application data.
set -euo pipefail
umask 077
cd "$(dirname "$0")"
root=$(mktemp -d)
trap 'gpgconf --homedir "$root/recovery" --kill all >/dev/null 2>&1 || true; gpgconf --homedir "$root/empty" --kill all >/dev/null 2>&1 || true; rm -rf -- "$root"' EXIT
mkdir -m 700 "$root/recovery" "$root/empty"
gpg --no-options --homedir "$root/recovery" --batch --pinentry-mode loopback --passphrase '' --quick-generate-key 'Synthetic QA only <backup@example.invalid>' rsa2048 encr 1d
fingerprint=$(gpg --no-options --homedir "$root/recovery" --batch --with-colons --list-keys | awk -F: '$1=="fpr"{print $10;exit}')
gpg --no-options --homedir "$root/recovery" --batch --export "$fingerprint" > "$root/public.gpg"
printf '%s' 'synthetic backup payload' > "$root/original"
bash seal-backup.sh "$root/public.gpg" "$fingerprint" "$root/backup.gpg" < "$root/original"
bash open-backup.sh "$root/recovery" "$root/backup.gpg" "$root/restored"
cmp "$root/original" "$root/restored"
# Missing private key and damaged ciphertext must leave no published plaintext.
if bash open-backup.sh "$root/empty" "$root/backup.gpg" "$root/wrong-key" >/dev/null 2>&1; then exit 1; fi
test ! -e "$root/wrong-key"
head -c -8 "$root/backup.gpg" > "$root/damaged.gpg"
if bash open-backup.sh "$root/recovery" "$root/damaged.gpg" "$root/damaged" >/dev/null 2>&1; then exit 1; fi
test ! -e "$root/damaged"
if bash seal-backup.sh "$root/public.gpg" "$(printf '%040d' 0)" "$root/wrong-recipient.gpg" < "$root/original" >/dev/null 2>&1; then exit 1; fi
test ! -e "$root/wrong-recipient.gpg"
if bash seal-backup.sh "$root/public.gpg" "$fingerprint" "$root/backup.gpg" < "$root/original" >/dev/null 2>&1; then exit 1; fi
if bash open-backup.sh "$root/recovery" "$root/backup.gpg" "$root/restored" >/dev/null 2>&1; then exit 1; fi
cmp "$root/original" "$root/restored"
echo 'QA06_BACKUP_CRYPTO passed: encrypted roundtrip, wrong key, damaged ciphertext, fingerprint mismatch, no overwrite.'
