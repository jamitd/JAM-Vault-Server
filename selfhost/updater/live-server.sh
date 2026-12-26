# shellcheck shell=bash
# A real server, with one container for each service. Read by jam-vault-updater. The work is done by the jam-vault.sh
# that belongs to each version.

ROOT=${JAM_VAULT_ROOT:-/opt/jam-vault}
SERVICES="mssql web attachments api identity admin icons notifications events nginx setup"

# Runs the script of a version: script <number> <command>
script() {
    local number=$1
    shift
    JAM_VAULT_ROOT=$ROOT bash "$RELEASES/$number/jam-vault.sh" "$@"
}

is_set_up() {
    [ -f "$ROOT/bwdata/docker/docker-compose.yml" ]
}

server_options() {
    # The same path inside and outside, because Docker looks for the folders on the server itself
    printf '%s\n' -v "$ROOT:$ROOT" -v "$ROOT/updates/status:/status" -v "$ROOT/updates/requests:/requests"
}

server_prepare() {
    [ -d "$ROOT" ] || fail "Start this with -v $ROOT:$ROOT so that it can reach the JAM Vault folder."
    mkdir -p "$ROOT/updates/status" "$ROOT/updates/requests" "$ROOT/backups"
    # jam-vault.sh uses these too, when the server's own user runs it
    chown "$(stat -c %u:%g "$ROOT")" "$ROOT/updates" "$ROOT/backups"
}

server_address() {
    sed -n 's/^url: *//p' "$ROOT/bwdata/config.yml"
}

server_download() {
    local service version
    version=$(release_field "$1" .version)
    for service in $SERVICES; do
        docker pull --quiet "$REPOSITORY@$(release_field "$1" ".images.$service")" >/dev/null
        # The name that the settings of a real server use
        docker tag "$REPOSITORY@$(release_field "$1" ".images.$service")" "ghcr.io/jamitd/jam-vault-$service:$version"
    done
}

server_stop() {
    fail "Use ./jam-vault.sh stop instead."
}

server_backup() {
    if is_set_up; then
        script "$1" snapshot "$1"
    fi
}

install_script() {
    cp --remove-destination "$RELEASES/$1/jam-vault.sh" "$ROOT/jam-vault.sh"
    chmod 755 "$ROOT/jam-vault.sh"
}

server_install() {
    local version
    version=$(release_field "$1" .version)
    if is_set_up; then
        script "$1" switch "$version" "$version"
        install_script "$1"
    else
        printf 'CORE_VERSION=%s\nWEB_VERSION=%s\n' "$version" "$version" > "$ROOT/versions.env"
        install_script "$1"
        say "JAM Vault is downloaded. Now run ./jam-vault.sh install"
    fi
}

server_restore() {
    if is_set_up; then
        script "$1" go-back "$1"
        if [ "$2" -gt 0 ]; then
            install_script "$2"
        fi
    fi
}

# Docker keeps the services running. This only starts them again after an update that stopped before changing anything,
# so that a server someone stopped on purpose stays stopped.
server_start() {
    if [ "$1" -gt 0 ] && [ -f "$ROOT/updates/stopped" ]; then
        script "$1" start
    fi
}

server_tidy() {
    local number service version folder
    for number in $(find "$RELEASES" -mindepth 1 -maxdepth 1 -printf '%f\n' | sort -n); do
        if [ "$number" -lt "$1" ] && [ "$number" -ne "$2" ]; then
            version=$(release_field "$number" .version)
            for service in $SERVICES; do
                docker image rm "ghcr.io/jamitd/jam-vault-$service:$version" \
                    "$REPOSITORY@$(release_field "$number" ".images.$service")" >/dev/null 2>&1 || true
            done
            rm -rf "${RELEASES:?}/${number:?}"
        fi
    done
    # Keep the newest three
    if [ -d "$ROOT/backups/before-update" ]; then
        find "$ROOT/backups/before-update" -mindepth 1 -maxdepth 1 -printf '%f\n' | sort -rn | tail -n +4 |
            while read -r folder; do
                rm -rf "${ROOT:?}/backups/before-update/${folder:?}"
            done
    fi
}
