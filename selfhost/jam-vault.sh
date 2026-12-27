#!/usr/bin/env bash
#
# Installs and runs JAM Vault on one Linux server. See README.md in this folder for the full steps.
#
# The images come from JAM's own GitHub and are downloaded by the updater, or are built here with "build". Nothing is
# downloaded from Bitwarden. Layout:
#
#   /opt/jam-vault/jam-vault.sh    this script (the updater keeps it up to date)
#   /opt/jam-vault/bwdata          settings, secrets and vault data (created by install)
#   /opt/jam-vault/backups         what was saved before each update
#   /opt/jam-vault/updates         how the Admin page and the updater talk to each other
#   /opt/jam-vault/server          copy of JAM-Vault-Server (only for "build")
#   /opt/jam-vault/clients         copy of JAM-Vault-Clients (only for "build")

set -euo pipefail

# Not resolved through the link: bwdata must stay outside the source folders, or its secrets would enter image builds.
ROOT=${JAM_VAULT_ROOT:-$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)}
SERVER="$ROOT/server"
CLIENTS="$ROOT/clients"
DATA="$ROOT/bwdata"
VERSIONS="$ROOT/versions.env"
SNAPSHOTS="$ROOT/backups/before-update"
# Exists while the services are stopped for an update
STOPPED="$ROOT/updates/stopped"

REGISTRY=ghcr.io/jamitd
DATABASE_CONTAINER=jam-vault-mssql
SERVICES="mssql attachments api identity admin icons notifications events nginx setup"

usage() {
    cat <<'USAGE'
Usage: ./jam-vault.sh <command>

  build                Build the images from the server and clients folders, instead of using the updater
  install              Create the settings for a new installation
  start                Start JAM Vault, or restart it. Also renews a Let's Encrypt certificate that is due
  stop                 Stop JAM Vault
  status               Show the running containers
  rebuild              Apply changes made to bwdata/config.yml, or a newly added licensing.cer
  update <folder>      Back up, then move to the images made by the last build. Goes back if they do not work
  backup <folder>      Save an encrypted backup of the database, settings and attachments
  restore <file>       Restore a backup on a server that has no bwdata folder

backup and restore ask for a passphrase. To run them unattended, set JAM_VAULT_PASSPHRASE_FILE to a file holding it.
USAGE
}

fail() {
    echo "Error: $*" >&2
    exit 1
}

require_install() {
    [ -f "$DATA/docker/docker-compose.yml" ] || fail "JAM Vault is not installed here. Run './jam-vault.sh install' first."
}

require_versions() {
    [ -f "$VERSIONS" ] || fail "No images yet. Run './jam-vault.sh build' first."
    # shellcheck source=/dev/null
    . "$VERSIONS"
}

compose() {
    local files=(-f "$DATA/docker/docker-compose.yml")
    if [ -f "$DATA/docker/docker-compose.override.yml" ]; then
        files+=(-f "$DATA/docker/docker-compose.override.yml")
    fi
    docker compose --project-name jam-vault "${files[@]}" "$@"
}

run_setup() {
    require_versions
    local terminal=(-i)
    if [ -t 0 ]; then
        terminal+=(-t)
    fi
    docker run --rm "${terminal[@]}" --env-file "$DATA/env/uid.env" -v "$DATA:/bitwarden" \
        "$REGISTRY/jam-vault-setup:$CORE_VERSION" \
        ./Setup "$@" -os lin -corev "$CORE_VERSION" -webv "$WEB_VERSION"
}

certbot() {
    docker run --rm -p 80:80 -v "$DATA/letsencrypt:/etc/letsencrypt" certbot/certbot "$@" \
        --logs-dir /etc/letsencrypt/logs
}

source_version() {
    [ -z "$(git -C "$1" status --porcelain)" ] || fail "$1 has local changes. Commit or remove them, then build again."
    git -C "$1" rev-parse --short=12 HEAD
}

build() {
    [ -d "$SERVER/.git" ] || fail "$SERVER is missing. Copy JAM-Vault-Server there with 'git clone'."
    [ -d "$CLIENTS/.git" ] || fail "$CLIENTS is missing. Copy JAM-Vault-Clients there with 'git clone'."

    local core web service dockerfile
    core=$(source_version "$SERVER")
    web=$(source_version "$CLIENTS")

    for service in $SERVICES; do
        case $service in
            mssql) dockerfile=util/MsSql/Dockerfile ;;
            nginx) dockerfile=util/Nginx/Dockerfile ;;
            setup) dockerfile=util/Setup/Dockerfile ;;
            attachments) dockerfile=util/Attachments/Dockerfile ;;
            *) dockerfile="src/${service^}/Dockerfile" ;;
        esac
        echo "Building $service"
        docker build -f "$SERVER/$dockerfile" -t "$REGISTRY/jam-vault-$service:$core" "$SERVER"
    done

    # The web image also needs the server's source, in a folder named server
    echo "Building web"
    local context
    context=$(mktemp -d "$ROOT/web-build.XXXXXX")
    # shellcheck disable=SC2064
    trap "rm -rf '$context'" EXIT
    git clone --quiet "$CLIENTS" "$context/clients"
    git clone --quiet "$SERVER" "$context/clients/server"
    docker build -f "$context/clients/apps/web/Dockerfile" --build-arg NPM_COMMAND=dist:oss:selfhost \
        -t "$REGISTRY/jam-vault-web:$web" "$context/clients"

    printf 'CORE_VERSION=%s\nWEB_VERSION=%s\n' "$core" "$web" > "$VERSIONS"
    echo "Built server $core and web $web"
}

install() {
    [ ! -e "$DATA" ] || fail "$DATA already exists. Installing again would replace its keys and lose the vaults."
    [ "$(id -u)" -ne 0 ] || fail "Run this as a normal user in the docker group, not as root."
    require_versions

    local domain managed email
    read -rp "Address of this server, without https:// (for example vault.jamitd.co.uk): " domain
    [[ "$domain" =~ ^[a-z0-9.-]+\.[a-z]+$ ]] || fail "Enter only the name, in lower case."
    read -rp "Get a free Let's Encrypt certificate? Needs working DNS and port 80 open. (y/n): " managed
    [[ "$managed" =~ ^[yn]$ ]] || fail "Answer y or n."

    umask 077
    mkdir -p "$DATA/env"
    printf 'LOCAL_UID=%s\nLOCAL_GID=%s\n' "$(id -u)" "$(id -g)" > "$DATA/env/uid.env"

    if [ "$managed" = y ]; then
        read -rp "Email address for certificate warnings from Let's Encrypt: " email
        mkdir -p "$DATA/letsencrypt"
        if ! certbot certonly --standalone --noninteractive --agree-tos --email "$email" -d "$domain"; then
            # Nothing of value exists yet. The files belong to root, so a container has to clear them.
            docker run --rm -v "$DATA:/data" --entrypoint sh certbot/certbot -c 'rm -rf /data/letsencrypt /data/env'
            rmdir "$DATA"
            fail "Let's Encrypt refused. Check that $domain points here and that port 80 is open."
        fi
    fi

    run_setup -install 1 -domain "$domain" -letsencrypt "$managed" -dbname vault
    [ -f "$DATA/docker/docker-compose.yml" ] || fail "Setup did not finish. Read the messages above."
}

create_folders() {
    # Docker would create missing folders as root, and the services could not write to them
    local folder
    for folder in ca-certificates core core/attachments web mssql/data mssql/backups \
        logs/admin logs/api logs/events logs/icons logs/identity logs/mssql logs/nginx logs/notifications; do
        mkdir -p "$DATA/$folder"
    done
    if [ "$(id -u)" -eq 0 ]; then
        # The updater runs this as root, but the services do not run as root
        # shellcheck source=/dev/null
        . "$DATA/env/uid.env"
        chown "$LOCAL_UID:$LOCAL_GID" "$DATA"/{ca-certificates,core,core/attachments,web,mssql,mssql/data,mssql/backups,logs} \
            "$DATA"/logs/*
    fi
}

start() {
    require_install
    stop
    if [ -d "$DATA/letsencrypt/live" ]; then
        certbot renew || echo "Warning: the certificate was not renewed. Starting with the current one." >&2
    fi
    create_folders
    compose up -d --remove-orphans --pull never
    rm -f "$STOPPED"
    run_setup -printenv 1
}

stop() {
    require_install
    compose down
}

rebuild() {
    require_install
    stop
    run_setup -update 1
}

update() {
    require_install
    [ $# -eq 1 ] || fail "Name a folder for the backup that is made first: ./jam-vault.sh update <folder>"
    require_versions
    local core=$CORE_VERSION web=$WEB_VERSION name
    name=$(date +%Y%m%d%H%M%S)
    backup "$1"
    snapshot "$name"
    # As its own process, because bash ignores errors inside a function that is called from an "if"
    if ! JAM_VAULT_ROOT=$ROOT bash "${BASH_SOURCE[0]}" switch "$core" "$web"; then
        echo "The new version does not work. Going back." >&2
        go_back "$name"
        fail "The update was undone. The earlier version is running again."
    fi
    echo "JAM Vault is updated."
}

# Saves what an update can change, so that it can be undone. It stays on this server, so it is not a real backup.
snapshot() {
    require_install
    [[ "${1:-}" =~ ^[0-9]+$ ]] || fail "Give the snapshot a number."
    local folder="$SNAPSHOTS/$1" core web before file
    core=$(docker inspect --format '{{.Config.Image}}' jam-vault-api)
    web=$(docker inspect --format '{{.Config.Image}}' jam-vault-web)
    [ "$(docker inspect --format '{{.State.Health.Status}}' "$DATABASE_CONTAINER")" = healthy ] ||
        fail "The database is not running, so nothing can be saved."

    # Nothing may change between saving and updating, or going back would lose it
    mkdir -p "$ROOT/updates"
    touch "$STOPPED"
    trap 'echo "Starting the services again."; compose up -d --pull never && rm -f "$STOPPED"' EXIT
    compose ps --services | grep -vx mssql | xargs -r docker compose --project-name jam-vault stop

    umask 077
    rm -rf "${SNAPSHOTS:?}/${1:?}"
    mkdir -p "$folder"
    before=$(ls "$DATA/mssql/backups")
    docker exec "$DATABASE_CONTAINER" /backup-db.sh
    file=$(comm -13 <(echo "$before") <(ls "$DATA/mssql/backups"))
    [[ "$file" =~ ^[^[:space:]]+\.BAK$ ]] || fail "The database backup failed. See 'docker logs $DATABASE_CONTAINER'."
    run_sql "RESTORE VERIFYONLY FROM DISK = N'/etc/bitwarden/mssql/backups/$file'" || fail "The database backup is damaged."
    # Attachments are left out, because no update changes them
    tar -C "$DATA" --exclude=./letsencrypt --exclude=./logs --exclude=./mssql --exclude=./core/attachments \
        -czf "$folder/settings.tar.gz" .
    echo "$file" > "$folder/database"
    printf 'CORE_VERSION=%s\nWEB_VERSION=%s\n' "${core##*:}" "${web##*:}" > "$folder/versions.env"
    trap - EXIT
    echo "Saved the settings and database in $folder"
}

switch() {
    require_install
    [ $# -eq 2 ] || fail "Name the server version and the web version."
    printf 'CORE_VERSION=%s\nWEB_VERSION=%s\n' "$1" "$2" > "$VERSIONS"
    rebuild
    start
    wait_for_services
}

go_back() {
    require_install
    [[ "${1:-}" =~ ^[0-9]+$ ]] || fail "Name the snapshot to go back to."
    local folder="$SNAPSHOTS/$1" file
    [ -s "$folder/versions.env" ] || fail "$folder is not a finished snapshot."
    file=$(cat "$folder/database")
    touch "$STOPPED"
    stop
    tar -C "$DATA" -xzpf "$folder/settings.tar.gz"
    cp "$folder/versions.env" "$VERSIONS"
    compose up -d --pull never mssql
    wait_for_database
    run_sql "IF DB_ID('vault') IS NOT NULL ALTER DATABASE [vault] SET OFFLINE WITH ROLLBACK IMMEDIATE"
    run_sql "RESTORE DATABASE [vault] FROM DISK = N'/etc/bitwarden/mssql/backups/$file' WITH REPLACE" ||
        fail "The database could not be restored."
    start
    wait_for_services
    echo "The earlier version is running again."
}

wait_for_services() {
    local container problem
    for _ in $(seq 120); do
        problem=
        for container in $(compose ps --all --quiet); do
            # A container without a health check only has to be running
            case $(docker inspect --format '{{.State.Status}} {{if .State.Health}}{{.State.Health.Status}}{{end}}' "$container") in
                "running healthy" | "running ") ;;
                *) problem=$(docker inspect --format '{{.Name}}' "$container") ;;
            esac
            [ "$(docker inspect --format '{{.RestartCount}}' "$container")" -lt 10 ] ||
                fail "$(docker inspect --format '{{.Name}}' "$container") keeps stopping."
        done
        if [ -z "$problem" ]; then
            # The path that a browser takes, through to the services and the database
            problem="the web address"
            if page_works /api/config && page_works /identity/.well-known/openid-configuration && page_works /; then
                return
            fi
        fi
        sleep 5
    done
    fail "Not working after ten minutes: $problem"
}

page_works() {
    docker exec jam-vault-nginx sh -c "wget -Y off -q -T 10 --no-check-certificate -O /dev/null https://localhost:8443$1 ||
        wget -Y off -q -T 10 -O /dev/null http://localhost:8080$1" 2>/dev/null
}

wait_for_database() {
    local _
    for _ in $(seq 60); do
        if [ "$(docker inspect -f '{{.State.Health.Status}}' "$DATABASE_CONTAINER" 2>/dev/null)" = healthy ]; then
            return
        fi
        sleep 5
    done
    fail "The database did not start. See 'docker logs $DATABASE_CONTAINER'."
}

run_sql() {
    # The password is read inside the container, so it never appears in this server's process list
    # shellcheck disable=SC2016
    docker exec -e "QUERY=$1" "$DATABASE_CONTAINER" sh -c \
        '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA_PASSWORD" -C -b -Q "$QUERY"'
}

encrypt_options() {
    if [ -n "${JAM_VAULT_PASSPHRASE_FILE:-}" ]; then
        [ -s "$JAM_VAULT_PASSPHRASE_FILE" ] || fail "$JAM_VAULT_PASSPHRASE_FILE is missing or empty."
        GPG_OPTIONS=(--batch --pinentry-mode loopback --passphrase-file "$JAM_VAULT_PASSPHRASE_FILE")
    else
        GPG_OPTIONS=()
    fi
}

backup() {
    require_install
    [ $# -eq 1 ] || fail "Name the folder to save to: ./jam-vault.sh backup <folder>"
    [ -d "$1" ] || fail "$1 is not a folder."
    encrypt_options

    local before after folders file
    before=$(ls "$DATA/mssql/backups")
    docker exec "$DATABASE_CONTAINER" /backup-db.sh
    after=$(ls "$DATA/mssql/backups")
    # Exactly one new file proves that this run made a database backup
    file=$(comm -13 <(echo "$before") <(echo "$after"))
    [[ "$file" =~ ^[^[:space:]]+\.BAK$ ]] || fail "The database backup failed. See 'docker logs $DATABASE_CONTAINER'."
    run_sql "RESTORE VERIFYONLY FROM DISK = N'/etc/bitwarden/mssql/backups/$file'" ||
        fail "The database backup is damaged. Check for free disk space."

    folders=(config.yml env identity core "mssql/backups/$file")
    if [ -d "$DATA/ssl" ]; then
        folders+=(ssl)
    fi

    local target
    target="$1/jam-vault-$(date +%Y%m%d-%H%M%S).tar.gz.gpg"
    (
        umask 077
        tar -C "$DATA" -cz "${folders[@]}" |
            gpg --symmetric --cipher-algo AES256 "${GPG_OPTIONS[@]}" --output "$target.partial"
    ) || {
        rm -f "$target.partial"
        fail "The backup could not be written."
    }
    mv "$target.partial" "$target"
    echo "Saved $target"
}

restore() {
    [ $# -eq 1 ] && [ -f "$1" ] || fail "Name the backup file: ./jam-vault.sh restore <file>"
    [ ! -e "$DATA" ] || fail "$DATA already exists. Restore on a separate server, or move that folder away first."
    require_versions
    encrypt_options

    local unpacked file
    umask 077
    unpacked=$(mktemp -d "$ROOT/restore.XXXXXX")
    gpg --decrypt "${GPG_OPTIONS[@]}" "$1" | tar -C "$unpacked" -xz || {
        rm -rf "$unpacked"
        fail "The backup could not be opened."
    }
    mv "$unpacked" "$DATA"
    printf 'LOCAL_UID=%s\nLOCAL_GID=%s\n' "$(id -u)" "$(id -g)" > "$DATA/env/uid.env"

    run_setup -update 1
    create_folders
    file=$(basename "$DATA"/mssql/backups/*.BAK)
    compose up -d --pull never mssql
    wait_for_database
    run_sql "RESTORE DATABASE [vault] FROM DISK = N'/etc/bitwarden/mssql/backups/$file' WITH REPLACE" ||
        fail "The database could not be restored."
    compose down
    echo "Restored. Check the certificate settings in bwdata/config.yml, then run './jam-vault.sh start'."
}

command=${1:-}
[ $# -eq 0 ] || shift
case $command in
    build | install | start | stop | rebuild | update | backup | restore) "$command" "$@" ;;
    # The updater uses these
    snapshot | switch) "$command" "$@" ;;
    go-back) go_back "$@" ;;
    status) require_install && compose ps ;;
    *)
        usage
        exit 1
        ;;
esac
