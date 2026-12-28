#!/usr/bin/env bash
#
# Tries the updater on the laptop test: a first install, updates, broken versions, power cuts and forged versions.
# Usage: run.sh <laptop test image> <updater image> [older laptop test image, started the way its download did]
#
# Needs a computer with no JAM Vault test on it. It uses the same container names, and removes them at the end.

set -euo pipefail

APP_IMAGE=$1
UPDATER_IMAGE=$2
OLD_IMAGE=${3:-}
HERE=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
REPOSITORY=localhost:5000/jam-vault
DATABASE=jam-vault-test-database-1
APP=jam-vault-test-app-1

[ -z "$(docker ps --all --quiet --filter name=jam-vault)" ] && [ -z "$(docker volume ls --quiet --filter name=jam-vault)" ] ||
    { echo "A JAM Vault test is already on this computer. Remove it first." >&2; exit 1; }

work=$(mktemp -d)
clean_up() {
    docker ps --all --quiet --filter name=jam-vault | xargs -r docker rm --force >/dev/null
    docker volume ls --quiet --filter name=jam-vault | xargs -r docker volume rm >/dev/null
    docker network rm jam-vault-test_default >/dev/null 2>&1 || true
    rm -rf "$work"
}
trap clean_up EXIT

pass() {
    echo "PASS  $*  (${SECONDS}s)"
}

fail() {
    echo "FAIL  $*" >&2
    docker logs --tail 60 jam-vault-updater >&2 || true
    status >&2 || true
    exit 1
}

expect() {
    [ "$2" = "$3" ] || fail "$1: expected '$3', got '$2'"
    pass "$1"
}

updater() {
    docker exec jam-vault-updater jam-vault "$@"
}

status() {
    docker exec jam-vault-updater cat /status/status.json
}

field() {
    status | jq -r "$1"
}

sql() {
    # shellcheck disable=SC2016
    docker exec -e "QUERY=$1" $DATABASE bash -c \
        '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$(cat /secrets/database-password)" -C -b -h -1 -W -d vault -Q "SET NOCOUNT ON; $QUERY"'
}

saved_data() {
    echo "$(sql 'SELECT Value FROM UpdateTest') $(docker exec $APP cat /etc/bitwarden/update-test)"
}

wait_until() {
    local description=$1
    shift
    for _ in $(seq 400); do
        if "$@"; then
            return
        fi
        sleep 1
    done
    fail "Waited too long: $description"
}

journal_is() {
    [ "$(docker exec jam-vault-updater jq -r .stage /state/journal.json 2>/dev/null)" = "$1" ]
}

result_is() {
    [ "$(field '.state + " " + .lastUpdate.result' 2>/dev/null)" = "idle $1" ]
}

push() {
    docker push --quiet "$1" >/dev/null
    docker image inspect --format '{{range .RepoDigests}}{{println .}}{{end}}' "$1" | grep -F "$REPOSITORY@" | sed 's/.*@//' | head -n 1
}

# release <number> <app image> <updater image> <signed by>
release() {
    local folder=$work/release-$1 app updater
    mkdir "$folder"
    docker tag "$2" "$REPOSITORY:test-$1"
    docker tag "$3" "$REPOSITORY:updater-$1"
    app=$(push "$REPOSITORY:test-$1")
    updater=$(push "$REPOSITORY:updater-$1")
    jq -n --argjson number "$1" --arg app "$app" --arg updater "$updater" \
        '{format: 1, number: $number, version: "test-\($number)", built: "2026-01-01T00:00:00Z",
          serverCommit: ("a" * 40), clientsCommit: ("b" * 40), images: {test: $app, updater: $updater}}' > "$folder/release.json"
    cp "$HERE/../../local-test/compose.yml" "$HERE/../../jam-vault.sh" "$folder/"
    docker build --quiet --label "signed-by=$4" --tag "$REPOSITORY:nightly" --file "$HERE/../../version/Dockerfile" "$folder" >/dev/null
    docker push --quiet "$REPOSITORY:nightly" >/dev/null
}

variant() {
    printf 'FROM %s\nLABEL variant=%s\n%s\n' "$1" "$2" "${3:-}" |
        docker build --quiet --tag "jam-vault-variant:$2" - >/dev/null
    echo "jam-vault-variant:$2"
}

docker run --detach --name jam-vault-registry --publish 127.0.0.1:5000:5000 registry:3 >/dev/null
cp "$HERE/fake-cosign" "$work/cosign"
printf 'FROM %s\nCOPY --chmod=755 cosign /usr/local/bin/cosign\n' "$UPDATER_IMAGE" > "$work/Dockerfile"
docker build --quiet --tag jam-vault-variant:updater "$work" >/dev/null
updater=jam-vault-variant:updater
updater2=$(variant $updater updater2)
app2=$(variant "$APP_IMAGE" app2)
app3=$(variant "$APP_IMAGE" app3)
broken=$(variant "$APP_IMAGE" broken 'ENTRYPOINT ["false"]')

if [ -n "$OLD_IMAGE" ]; then
    git -C "$HERE" show 5617e49fd4cefe0930995b8556b79a42c61f2e5e:selfhost/local-test/compose.yml |
        sed "s/jam-vault-local-test:latest/$OLD_IMAGE/" > "$work/old.yml"
    JAM_VAULT_PORT=28443 docker compose --file "$work/old.yml" up --detach --quiet-pull 2>/dev/null
    wait_until "the older version starts" curl -ksf -o /dev/null https://localhost:28443/api/config
    pass "The older download runs"
fi

release 10 "$APP_IMAGE" $updater jam-build.yml
docker run --rm -v /var/run/docker.sock:/var/run/docker.sock -v jam-vault-updater-state:/state \
    -e JAM_VAULT_REPOSITORY=$REPOSITORY $updater bootstrap
if [ -n "$OLD_IMAGE" ]; then
    sql "CREATE TABLE UpdateTest (Value varchar(20)); INSERT INTO UpdateTest VALUES ('first')"
    docker exec $APP sh -c 'echo file > /etc/bitwarden/update-test'
fi
updater start
expect "First version is installed" "$(field .installed.version)" test-10
if [ -n "$OLD_IMAGE" ]; then
    expect "The older download's data is kept" "$(saved_data)" "first file"
    expect "The older download's address is kept" "$(updater address)" https://localhost:28443
else
    sql "CREATE TABLE UpdateTest (Value varchar(20)); INSERT INTO UpdateTest VALUES ('first')"
    docker exec $APP sh -c 'echo file > /etc/bitwarden/update-test'
fi

updater check
expect "Nothing newer is offered" "$(field .available)" null

release 11 "$app2" $updater jam-build.yml
docker exec $APP sh -c 'echo check > /update-requests/request'
wait_until "the check from the Admin page" eval '[ "$(field .available.version)" = test-11 ]'
pass "The app can ask for a check"
docker exec $APP sh -c 'echo "install test-1; reboot" > /update-requests/request'
sleep 6
expect "An odd request does nothing" "$(field .installed.version)" test-10
if docker exec $APP sh -c 'echo x > /update-status/status.json' 2>/dev/null; then
    fail "The app can change the status"
fi
pass "The app cannot change the status"
docker exec $APP sh -c 'echo install > /update-requests/request'
wait_until "the update from the Admin page" eval '[ "$(field .installed.version)" = test-11 ]'
pass "The app can ask for the update"
expect "Data is kept" "$(saved_data)" "first file"

release 12 "$app3" $updater something-else.yml
! updater update || fail "A version that GitHub did not sign was accepted"
expect "A version that GitHub did not sign is refused" "$(field .installed.version)" test-11

release 13 "$broken" $updater jam-build.yml
docker exec -d jam-vault-updater jam-vault update nightly
wait_until "the broken version is being installed" journal_is installing
sql "UPDATE UpdateTest SET Value = 'spoiled'"
docker run --rm -v jam-vault-test_data:/data --entrypoint sh "$APP_IMAGE" -c 'echo spoiled > /data/update-test'
wait_until "going back" result_is rolled-back
expect "A broken version is undone" "$(field .installed.version) $(saved_data)" "test-11 first file"
updater update nightly
expect "The broken version is not tried again at night" "$(docker inspect --format '{{.Config.Image}}' $APP)" \
    "$REPOSITORY@$(docker exec jam-vault-updater jq -r .images.test /state/releases/11/release.json)"

release 14 "$app3" "$updater2" jam-build.yml
docker exec -d jam-vault-updater jam-vault update nightly
wait_until "the update that gets interrupted" journal_is installing
docker kill jam-vault-updater >/dev/null
# The update may have stopped or removed the app by now, and the power cut still has to reach the database
docker kill $APP $DATABASE >/dev/null || true
docker start jam-vault-updater >/dev/null
wait_until "recovering from the power cut" result_is interrupted
expect "A power cut during an update loses nothing" "$(field .installed.version) $(saved_data)" "test-11 first file"

# As if last night was missed because the laptop was asleep
docker exec jam-vault-updater sh -c 'echo 0 > /state/last-nightly'
wait_until "the missed nightly update" eval '[ "$(field .installed.version)" = test-14 ]'
expect "A missed night is caught up" "$(saved_data)" "first file"
wait_until "the updater replaces itself" eval \
    '[ "$(docker inspect --format "{{.Image}}" jam-vault-updater 2>/dev/null)" = "$(docker inspect --format "{{.Id}}" jam-vault-variant:updater2)" ]'
sleep 5
expect "The updater can replace itself" "$(docker ps --quiet --filter name=jam-vault-updater | wc -l)" 1

release 9 "$app2" $updater jam-build.yml
updater update
expect "An older version is never installed" "$(field .installed.version)" test-14

updater stop
expect "Stop works" "$(docker inspect --format '{{.State.Running}}' $APP)" false
updater start
expect "Start works" "$(saved_data)" "first file"
echo "All passed in ${SECONDS} seconds"
