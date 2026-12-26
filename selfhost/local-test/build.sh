#!/usr/bin/env bash
#
# Builds the laptop test download: one zip that holds the image and the Windows start and stop files.
# Needs Docker, the .NET SDK, zip, and a web vault already built with "npm run build:oss:selfhost:prod".

set -euo pipefail

[ $# -eq 2 ] || { echo "Usage: build.sh <clients folder>/apps/web/build <output folder>" >&2; exit 1; }
WEB=$(realpath "$1")
OUTPUT=$(realpath "$2")
HERE=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
ROOT=$(cd "$HERE/../.." && pwd)
[ -f "$WEB/index.html" ] || { echo "$WEB is not a built web vault." >&2; exit 1; }

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

# A copy of the committed source, so that the image matches a known commit and this folder stays unchanged
git clone --quiet "$ROOT" "$work/source"

for service in Admin Api Events Icons Identity Notifications; do
    dotnet publish "$work/source/src/$service" -c Release -r linux-x64 --self-contained false -o "$work/context/services/$service"
done
cp -R "$WEB" "$work/context/web"
# Debugging maps are larger than the web vault itself, and nobody needs them to try it out
find "$work/context/web" -name '*.map' -delete
mkdir "$work/context/nginx"
cp "$ROOT"/util/Nginx/{mime.types,proxy.conf,security-headers.conf} "$HERE/nginx.conf" "$work/context/nginx/"
cp "$HERE"/{Dockerfile,entrypoint.sh} "$work/context/"

docker build --platform linux/amd64 ${DOCKER_BUILD_OPTIONS:-} -t jam-vault-local-test:latest \
    --label "org.opencontainers.image.revision=$(git -C "$ROOT" rev-parse HEAD)" "$work/context"

mkdir "$work/JAM-Vault-Test"
docker save jam-vault-local-test:latest | gzip > "$work/JAM-Vault-Test/jam-vault-image.tar.gz"
cp "$HERE/compose.yml" "$HERE"/windows/*.cmd "$work/JAM-Vault-Test/"
rm -f "$OUTPUT/JAM-Vault-Test.zip"
(cd "$work" && zip -q -r "$OUTPUT/JAM-Vault-Test.zip" JAM-Vault-Test)
echo "Created $OUTPUT/JAM-Vault-Test.zip"
