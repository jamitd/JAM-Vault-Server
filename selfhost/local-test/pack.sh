#!/usr/bin/env bash
#
# Makes JAM-Vault-Test.zip, the small download that starts the laptop test. Everything else comes from GitHub.
# The updater's address, with its digest, is in the summary of each "JAM Vault build" run on main.

set -euo pipefail

[ $# -eq 2 ] && [[ "$1" =~ ^ghcr\.io/jamitd/jam-vault@sha256:[0-9a-f]{64}$ ]] ||
    { echo "Usage: pack.sh ghcr.io/jamitd/jam-vault@sha256:<updater digest> <output folder>" >&2; exit 1; }
HERE=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
OUTPUT=$(realpath "$2")

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir "$work/JAM-Vault-Test"
cp "$HERE"/windows/*.cmd "$work/JAM-Vault-Test/"
# The exact updater, so that nothing else can be started in its place. It checks everything after that.
sed -i "s#UPDATER_IMAGE#$1#" "$work/JAM-Vault-Test/1-Start.cmd"
rm -f "$OUTPUT/JAM-Vault-Test.zip"
(cd "$work" && zip -q -r "$OUTPUT/JAM-Vault-Test.zip" JAM-Vault-Test)
echo "Created $OUTPUT/JAM-Vault-Test.zip"
