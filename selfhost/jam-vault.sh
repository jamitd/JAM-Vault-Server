#!/usr/bin/env bash
#
# Installs and runs JAM Vault on one Linux server. See README.md in this folder for the full steps.
#
# Everything is built on this server from the source code beside this script, so nothing is downloaded from Bitwarden.
# Expected layout, with this script linked into the top folder:
#
#   /opt/jam-vault/jam-vault.sh -> server/selfhost/jam-vault.sh
#   /opt/jam-vault/server          copy of JAM-Vault-Server
#   /opt/jam-vault/clients         copy of JAM-Vault-Clients
#   /opt/jam-vault/bwdata          settings, secrets and vault data (created by install)

set -euo pipefail

# Not resolved through the link: bwdata must stay outside the source folders, or its secrets would enter image builds.
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
SERVER="$ROOT/server"
CLIENTS="$ROOT/clients"
DATA="$ROOT/bwdata"
VERSIONS="$ROOT/versions.env"

REGISTRY=ghcr.io/jamitd
DATABASE_CONTAINER=jam-vault-mssql
SERVICES="mssql attachments api identity admin icons notifications events nginx setup"

usage() {
    cat <<'USAGE'
Usage: ./jam-vault.sh <command>

  build                Build the images from the server and clients folders
  install              Create the settings for a new installation
  start                Start JAM Vault, or restart it. Also renews a Let's Encrypt certificate that is due
  stop                 Stop JAM Vault
  status               Show the running containers
  rebuild              Apply changes made to bwdata/config.yml, or a newly added licensing.cer
  update               Back up, then move to the images made by the last build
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
}

start() {
    require_install
    stop
    if [ -d "$DATA/letsencrypt/live" ]; then
        certbot renew || echo "Warning: the certificate was not renewed. Starting with the current one." >&2
    fi
    create_folders
    compose up -d --remove-orphans --pull never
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
    backup "$1"
    rebuild
    start
    echo "The admin service now updates the database. Allow a few minutes before signing in."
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
    status) require_install && compose ps ;;
    *)
        usage
        exit 1
        ;;
esac
