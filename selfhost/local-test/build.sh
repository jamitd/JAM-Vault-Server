#!/usr/bin/env bash
#
# Builds the laptop test download: one zip that holds the image and the Windows start and stop files.
# Needs Docker, the .NET SDK, Node.js, zip, and a web vault already built with "npm run build:oss:selfhost:prod".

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

# The Admin page's styles and scripts have to exist before it is published
(cd "$work/source/src/Admin" && npm ci && npm run build)

for service in Admin Api Events Icons Identity Notifications; do
    dotnet publish "$work/source/src/$service" -c Release -r linux-x64 --self-contained false -o "$work/context/services/$service"
done
cp -R "$WEB" "$work/context/web"
# Debugging maps are larger than the web vault itself, and nobody needs them to try it out
find "$work/context/web" -name '*.map' -delete
mkdir "$work/context/nginx"
cp "$ROOT"/util/Nginx/{mime.types,proxy.conf,security-headers.conf} "$HERE/nginx.conf" "$work/context/nginx/"
cp "$HERE"/{Dockerfile,entrypoint.sh} "$work/context/"

# Each download has its own image name, so that 1-Start loads the new image when an older one is already there
IMAGE="jam-vault-local-test:$(git -C "$ROOT" rev-parse --short=10 HEAD)"
docker build --platform linux/amd64 ${DOCKER_BUILD_OPTIONS:-} -t "$IMAGE" \
    --label "org.opencontainers.image.revision=$(git -C "$ROOT" rev-parse HEAD)" "$work/context"

mkdir "$work/JAM-Vault-Test"
docker save "$IMAGE" | gzip > "$work/JAM-Vault-Test/jam-vault-image.tar.gz"
cp "$HERE/compose.yml" "$HERE"/windows/*.cmd "$work/JAM-Vault-Test/"
sed -i "s/jam-vault-local-test:latest/$IMAGE/" "$work"/JAM-Vault-Test/{compose.yml,1-Start.cmd}
rm -f "$OUTPUT/JAM-Vault-Test.zip"
(cd "$work" && zip -q -r "$OUTPUT/JAM-Vault-Test.zip" JAM-Vault-Test)
echo "Created $OUTPUT/JAM-Vault-Test.zip"
