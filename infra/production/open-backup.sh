#!/usr/bin/env bash
# Decrypt to a private temporary file, exposing it only after GPG integrity verification.
# Operator supplies an isolated recovery keyring, with its agent unlocked when required.
set -euo pipefail
umask 077
if [[ $# != 3 ]]; then echo "Usage: open-backup.sh recovery-keyring input.gpg verified-output" >&2; exit 2; fi
home=$1
input=$2
dest=$3
[[ -d "$home" && ! -e "$dest" && ! -L "$dest" ]] || { echo "Invalid recovery directory or existing output" >&2; exit 2; }
tmp=$(mktemp -- "$(dirname -- "$dest")/.alrabee-open.XXXXXXXX")
trap 'rm -f -- "$tmp"' EXIT
gpg --no-options --homedir "$home" --batch --no-tty --yes --output "$tmp" --decrypt "$input"
[[ -s "$tmp" ]]
ln -- "$tmp" "$dest"
