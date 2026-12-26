#!/usr/bin/env bash
#
# Sets up a real server from scratch with made-up settings, then tries updating it, a version that nobody approved, and a
# broken version. Usage: run-live.sh, with the images already loaded as built:<service>.
#
# Needs a computer with no JAM Vault on it, and ports 80 and 443 free. It removes what it made at the end.

set -euo pipefail

HERE=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
REPOSITORY=localhost:5000/jam-vault
SERVICES="mssql web attachments api identity admin icons notifications events nginx setup"
DATABASE=jam-vault-mssql

[ -z "$(docker ps --all --quiet --filter name=jam-vault)" ] && [ -z "$(docker volume ls --quiet --filter name=jam-vault)" ] ||
    { echo "JAM Vault is already on this computer." >&2; exit 1; }

work=$(mktemp -d)
root=$work/server
mkdir "$root"
clean_up() {
    docker ps --all --quiet --filter name=jam-vault | xargs -r docker rm --force >/dev/null
    docker volume ls --quiet --filter name=jam-vault | xargs -r docker volume rm >/dev/null
    # Some files belong to other users, so a container removes them
    docker run --rm -v "$work:/work" --entrypoint find built:updater /work -mindepth 1 -delete || true
    rmdir "$work" || true
}
trap clean_up EXIT

pass() {
    echo "PASS  $*  (${SECONDS}s)"
}

fail() {
    echo "FAIL  $*" >&2
    docker ps --all >&2
    docker logs --tail 60 jam-vault-updater >&2 || true
    for service in admin identity api nginx; do
        docker logs --tail 25 "jam-vault-$service" >&2 || true
    done
    exit 1
}
trap 'fail "line $LINENO"' ERR

expect() {
    [ "$2" = "$3" ] || fail "$1: expected '$3', got '$2'"
    pass "$1"
}

updater() {
    docker exec jam-vault-updater jam-vault "$@"
}

field() {
    docker exec jam-vault-updater cat /status/status.json | jq -r "$1"
}

sql() {
    # shellcheck disable=SC2016
    docker exec -e "QUERY=$1" $DATABASE bash -c \
        '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA_PASSWORD" -C -b -h -1 -W -d vault -Q "SET NOCOUNT ON; $QUERY"'
}

wait_until() {
    local description=$1
    shift
    for _ in $(seq 600); do
        if "$@"; then
            return
        fi
        sleep 1
    done
    fail "Waited too long: $description"
}

web_vault_works() {
    curl -ksf --resolve vault.example.test:443:127.0.0.1 -o /dev/null https://vault.example.test/ &&
        curl -ksf --resolve vault.example.test:443:127.0.0.1 -o /dev/null https://vault.example.test/api/config
}

push() {
    docker push --quiet "$1" >/dev/null
    docker image inspect --format '{{range .RepoDigests}}{{println .}}{{end}}' "$1" | grep -F "$REPOSITORY@" | sed 's/.*@//' | head -n 1
}

# release <number> <signed by> [service that is replaced by a program that stops at once]
release() {
    local folder=$work/release-$1 service images='{}'
    mkdir "$folder"
    for service in $SERVICES updater; do
        # Every image differs from the one before, as in a real new version
        printf 'FROM built:%s\nLABEL number=%s\n%s\n' "$service" "$1" "$([ "${3:-}" != "$service" ] || echo 'ENTRYPOINT ["false"]')" \
            > "$folder/Dockerfile"
        if [ "$service" = updater ]; then
            cp "$HERE/fake-cosign" "$folder/cosign"
            printf 'FROM built:updater\nCOPY --chmod=755 cosign /usr/local/bin/cosign\n' > "$folder/Dockerfile"
        fi
        docker build --quiet --tag "$REPOSITORY:$service-$1" "$folder" >/dev/null
        images=$(jq --arg name "$service" --arg digest "$(push "$REPOSITORY:$service-$1")" '.[$name] = $digest' <<<"$images")
    done
    jq --argjson number "$1" '{format: 1, number: $number, version: "test-\($number)", built: "2026-01-01T00:00:00Z",
        serverCommit: ("a" * 40), clientsCommit: ("b" * 40), images: .}' <<<"$images" > "$folder/release.json"
    cp "$HERE/../../local-test/compose.yml" "$HERE/../../jam-vault.sh" "$folder/"
    docker build --quiet --label "signed-by=$2" --tag "$REPOSITORY:live" --file "$HERE/../../version/Dockerfile" "$folder" >/dev/null
    docker push --quiet "$REPOSITORY:live" >/dev/null
}

docker run --detach --name jam-vault-registry --publish 127.0.0.1:5000:5000 registry:3 >/dev/null
release 10 "jam-build.yml jam-approve.yml"
docker run --rm -v /var/run/docker.sock:/var/run/docker.sock -v jam-vault-updater-state:/state -v "$root:$root" \
    -e JAM_VAULT_MODE=live -e "JAM_VAULT_ROOT=$root" -e JAM_VAULT_REPOSITORY=$REPOSITORY "$REPOSITORY:updater-10" bootstrap
updater start
sudo chown "$(id -u):$(id -g)" "$root"
# The address, no Let's Encrypt, no certificate of our own, and yes to a self-signed one
printf 'vault.example.test\nn\nn\ny\n' | "$root/jam-vault.sh" install
"$root/jam-vault.sh" start
wait_until "the first start" web_vault_works
pass "A new server starts"
wait_until "the database" eval '[ "$(sql "SELECT COUNT(*) FROM sys.tables WHERE name = '"'User'"'" 2>/dev/null)" = 1 ]'
sql "CREATE TABLE UpdateTest (Value varchar(20)); INSERT INTO UpdateTest VALUES ('first')"

wait_until "the Admin page service" eval '[ "$(docker inspect --format "{{.State.Health.Status}}" jam-vault-admin)" = healthy ]'
docker exec jam-vault-admin gosu bitwarden sh -c 'echo check > /etc/bitwarden/update-requests/request'
wait_until "the check from the Admin page" eval '[ "$(field .lastCheck.result)" = ok ] && [ ! -e "$root/updates/requests/request" ]'
docker exec jam-vault-admin gosu bitwarden cat /update-status/status.json >/dev/null
if docker exec jam-vault-admin sh -c 'echo x > /update-status/status.json' 2>/dev/null; then
    fail "The Admin page can change the status"
fi
pass "The Admin page can ask for a check and read the result"

release 11 jam-build.yml
! updater update || fail "A version that nobody approved was accepted"
expect "A version that nobody approved is refused" "$(field .installed.version)" test-10

release 12 "jam-build.yml jam-approve.yml"
updater update
expect "An approved version is installed" "$(field .installed.version) $(docker inspect --format '{{.Config.Image}}' jam-vault-api)" \
    "test-12 ghcr.io/jamitd/jam-vault-api:test-12"
web_vault_works
expect "Data is kept" "$(sql 'SELECT Value FROM UpdateTest')" first

release 13 "jam-build.yml jam-approve.yml" identity
docker exec -d jam-vault-updater jam-vault update
wait_until "the broken version" eval '[ "$(docker inspect --format "{{.Config.Image}}" jam-vault-identity 2>/dev/null)" = ghcr.io/jamitd/jam-vault-identity:test-13 ]'
wait_until "the database" sql "UPDATE UpdateTest SET Value = 'spoiled'" 2>/dev/null
wait_until "going back" eval '[ "$(field ".state + .lastUpdate.result")" = idlerolled-back ]'
expect "A broken version is undone" "$(field .installed.version) $(docker inspect --format '{{.Config.Image}}' jam-vault-identity)" \
    "test-12 ghcr.io/jamitd/jam-vault-identity:test-12"
web_vault_works
expect "The database is as it was" "$(sql 'SELECT Value FROM UpdateTest')" first
echo "All passed in ${SECONDS} seconds"
