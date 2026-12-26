#!/usr/bin/env bash
# Fails when commercially licensed Bitwarden code is present.
#
# Usage: dev/check_open_source.sh [published-output-directory ...]
#
# Always checks the source tree. Also checks every directory passed in, which can hold loose assemblies, single-file
# executables or an unpacked container image.
set -euo pipefail

# Root namespaces of the projects upstream keeps under bitwarden_license/.
namespaces='Bit\.(Commercial\.(Core|Infrastructure)|Services\.Pam|Scim|Sso)\b'
# Assembly files those projects produce.
assemblies='.*/(Commercial\.Core|Commercial\.Infrastructure\.EntityFramework|Pam|Scim|Sso)(\.(dll|pdb|exe|deps\.json|runtimeconfig\.json))?'

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
failed=0

report() {
    echo "FAIL: $1"
    # Reads all of stdin, so the command feeding it never sees a closed pipe.
    sed -n '1,20s/^/  /p'
    failed=1
}

if [[ -e "$root/bitwarden_license" ]]; then
    report "the commercial source directory exists" <<<"$root/bitwarden_license"
fi

if found=$(grep -rlE 'bitwarden_license[\\/]' "$root" --include='*.csproj' --include='*.props' --include='*.targets' \
    --include='*.proj' --include='*.slnx' --include='Dockerfile'); then
    report "build files reference the commercial projects" <<<"$found"
fi

if found=$(grep -rnE "^\s*(global )?using (static )?$namespaces" "$root" --include='*.cs'); then
    report "source files use the commercial namespaces" <<<"$found"
fi

for output in "$@"; do
    if [[ ! -d "$output" ]]; then
        report "not a directory" <<<"$output"
        continue
    fi

    if [[ -z $(find "$output" -type f -print -quit) ]]; then
        report "nothing to check, the directory is empty" <<<"$output"
        continue
    fi

    found=$(find "$output" -regextype posix-extended -type f -regex "$assemblies")
    if [[ -n "$found" ]]; then
        report "commercial assemblies in $output" <<<"$found"
    fi

    # Type names are stored uncompressed, also inside single-file executables.
    if found=$(LC_ALL=C grep -raoEh "$namespaces[A-Za-z.]*" "$output" | sort -u); then
        report "commercial types in $output" <<<"$found"
    fi
done

if ((failed)); then
    exit 1
fi

echo "OK: no commercial code in the source tree${*:+ or in: $*}"
