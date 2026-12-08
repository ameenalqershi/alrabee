#!/usr/bin/env bash
# Encrypt a backup stream for the pinned public recipient; publish only after success.
set -euo pipefail
umask 077
if [[ $# != 3 ]]; then echo "Usage: seal-backup.sh public-key-file primary-fingerprint output.gpg < backup-stream" >&2; exit 2; fi
pub=$1
fingerprint=${2^^}
dest=$3
[[ "$fingerprint" =~ ^[A-F0-9]{40}$ ]] || { echo "Invalid recipient fingerprint" >&2; exit 2; }
[[ ! -e "$dest" && ! -L "$dest" ]] || { echo "Output already exists" >&2; exit 2; }
home=$(mktemp -d)
tmp=$(mktemp -- "$(dirname -- "$dest")/.alrabee-seal.XXXXXXXX")
trap 'rm -f -- "$tmp"; gpgconf --homedir "$home" --kill all >/dev/null 2>&1 || true; rm -rf -- "$home"' EXIT
gpg --no-options --homedir "$home" --batch --no-tty --import "$pub" >/dev/null 2>&1
actual=$(gpg --no-options --homedir "$home" --batch --with-colons --list-keys | awk -F: '$1=="pub"{primary=1;next} primary&&$1=="fpr"{print $10;primary=0}')
[[ "$actual" == "$fingerprint" ]] || { echo "Recipient key mismatch or multiple primary keys" >&2; exit 2; }
gpg --no-options --homedir "$home" --batch --no-tty --yes --trust-model always --recipient "$fingerprint" --compress-algo none --output "$tmp" --encrypt
[[ -s "$tmp" ]]
# Hard link fails if a competing process has already published this destination.
ln -- "$tmp" "$dest"
