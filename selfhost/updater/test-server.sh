# shellcheck shell=bash
# The laptop test: everything in one container, next to a database container. Read by jam-vault-updater.

PROJECT=jam-vault-test
APP=$PROJECT-app-1
DATABASE=$PROJECT-database-1
PORTS="8787 9443 10443 18443 28443 38443 4443"

self_image() {
    self_container '{{.Image}}'
}

compose() {
    local number=$1
    shift
    JAM_VAULT_IMAGE="$REPOSITORY@$(release_field "$number" .images.test)" JAM_VAULT_PORT="${port:-8787}" \
        docker compose --project-name $PROJECT --file "$RELEASES/$number/compose.yml" "$@"
}

server_options() {
    printf '%s\n' -v jam-vault-update-status:/status -v jam-vault-update-requests:/requests
}

server_prepare() {
    :
}

server_address() {
    echo "https://localhost:$(cat "$STATE/port")"
}

server_download() {
    docker pull --quiet "$REPOSITORY@$(release_field "$1" .images.test)" >/dev/null
    compose "$1" pull --quiet database 2>/dev/null
}

server_stop() {
    if [ "$(installed_number)" -gt 0 ]; then
        compose "$(installed_number)" stop
    fi
}

# Runs a command in a container of its own, with the test's volumes
with_volumes() {
    docker run --rm -v ${PROJECT}_data:/volumes/data -v ${PROJECT}_secrets:/volumes/secrets \
        -v jam-vault-updater-state:/state --entrypoint bash "$(self_image)" -euc "$1"
}

run_sql() {
    # The password is read inside the container, so it never appears in a process list outside it
    # shellcheck disable=SC2016
    docker exec -e "QUERY=$1" $DATABASE bash -c \
        '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$(cat /secrets/database-password)" -C -b -h -1 -W -Q "SET NOCOUNT ON; $QUERY"'
}

start_database() {
    compose "$1" up --detach --no-deps database
    for _ in $(seq 60); do
        if run_sql "SELECT 1" >/dev/null 2>&1; then
            return
        fi
        sleep 3
    done
    fail "The database did not start."
}

stop_app() {
    if docker container inspect $APP >/dev/null 2>&1; then
        docker stop $APP >/dev/null
    fi
}

server_backup() {
    local folder=$BACKUPS/${1:?} number file
    # Left over from an earlier try at this same version
    rm -rf "$folder"
    if ! docker volume inspect ${PROJECT}_secrets >/dev/null 2>&1 ||
        ! with_volumes '[ -s /volumes/secrets/database-password ]'; then
        say "Nothing to save yet, because this is a new installation."
        return
    fi
    stop_app
    start_database "$1"
    mkdir -p "$folder"
    if [ "$(run_sql "SELECT COUNT(*) FROM sys.databases WHERE name = 'vault'")" = 1 ]; then
        file=/var/opt/mssql/data/before-update-$1.bak
        run_sql "BACKUP DATABASE [vault] TO DISK = N'$file' WITH INIT, FORMAT, COPY_ONLY, CHECKSUM"
        run_sql "RESTORE VERIFYONLY FROM DISK = N'$file' WITH CHECKSUM"
        echo "$file" > "$folder/database"
    fi
    with_volumes "tar -C /volumes -czf $folder/files.tar.gz data secrets"
    # Written last: a folder without it is not a finished backup
    date -u +%FT%TZ | save "$folder/finished"

    # Keep the newest three
    for number in $(find "$BACKUPS" -mindepth 1 -maxdepth 1 -printf '%f\n' | sort -rn | tail -n +4); do
        rm -rf "${BACKUPS:?}/${number:?}"
        docker exec $DATABASE rm -f "/var/opt/mssql/data/before-update-$number.bak"
    done
}

# Windows sets some ports aside, and which ones can change after a restart. The one that worked last comes first.
start_app() {
    local port known candidates
    known=$(docker inspect --format '{{range .HostConfig.PortBindings}}{{range .}}{{.HostPort}}{{end}}{{end}}' \
        $APP 2>/dev/null || true)
    candidates="$(cat "$STATE/port" 2>/dev/null || true) $known $PORTS"
    for port in $candidates; do
        if compose "$1" up --detach --remove-orphans 2>"$STATE/start-error.log"; then
            echo "$port" | save "$STATE/port"
            return
        fi
        grep -qiE 'port|bind' "$STATE/start-error.log" || break
    done
    cat "$STATE/start-error.log" >&2
    fail "JAM Vault could not be started."
}

# /alive is answered without the services, so it proves nothing on its own
app_works() {
    docker run --rm --network "container:$APP" --entrypoint bash "$(self_image)" -euc '
        fetch() { curl --insecure --silent --show-error --fail --max-time 10 --output /tmp/page "https://127.0.0.1:8443$1"; }
        fetch /
        fetch /api/config && grep -q version /tmp/page
        fetch /identity/.well-known/openid-configuration && grep -q token_endpoint /tmp/page
        fetch /api/alive
        fetch /admin/login'
}

restarts() {
    docker inspect --format '{{.RestartCount}}' $APP
}

wait_for_app() {
    local before
    for _ in $(seq 100); do
        if app_works >/dev/null 2>&1; then
            # It also has to stay up
            before=$(restarts)
            sleep 15
            if app_works && [ "$(restarts)" = "$before" ]; then
                return
            fi
        fi
        if [ "$(restarts)" -ge 3 ]; then
            break
        fi
        sleep 3
    done
    docker logs --tail 40 $APP >&2 || true
    fail "JAM Vault did not become ready."
}

server_start() {
    [ "$1" -gt 0 ] || return 0
    start_app "$1"
    wait_for_app
}

server_install() {
    server_start "$1"
}

server_restore() {
    local folder=$BACKUPS/${1:?} file
    stop_app
    if [ -f "$folder/finished" ]; then
        # The whole backup is unpacked before anything is replaced, so a damaged one changes nothing
        with_volumes "mkdir -p /tmp/restored
            tar -C /tmp/restored -xzpf $folder/files.tar.gz
            [ -s /tmp/restored/secrets/database-password ]
            find /volumes/data /volumes/secrets -mindepth 1 -delete
            cp -a /tmp/restored/data/. /volumes/data/
            cp -a /tmp/restored/secrets/. /volumes/secrets/"
        start_database "$1"
        if [ -f "$folder/database" ]; then
            file=$(cat "$folder/database")
            run_sql "IF DB_ID('vault') IS NOT NULL ALTER DATABASE [vault] SET OFFLINE WITH ROLLBACK IMMEDIATE"
            run_sql "RESTORE DATABASE [vault] FROM DISK = N'$file' WITH REPLACE, CHECKSUM"
        fi
    fi
    if [ "$2" -gt 0 ]; then
        server_start "$2"
    else
        # The version that was here came from an older download, which starts it with its own file
        say "Nothing is running now. Double-click 1-Start in the folder you used before to go back to that version."
    fi
}

# Keeps the version before this one, and removes everything older
server_tidy() {
    local number image
    for number in $(find "$RELEASES" -mindepth 1 -maxdepth 1 -printf '%f\n' | sort -n); do
        if [ "$number" -lt "$1" ] && [ "$number" -ne "$2" ]; then
            for image in $(release_field "$number" '.images.test, .images.updater'); do
                docker image rm "$REPOSITORY@$image" >/dev/null 2>&1 || true
            done
            rm -rf "${RELEASES:?}/${number:?}"
        fi
    done
    # Images from the downloads that came before automatic updates
    for image in $(docker images --quiet jam-vault-local-test); do
        docker image rm "$image" >/dev/null 2>&1 || true
    done
}
