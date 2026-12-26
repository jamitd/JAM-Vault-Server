#!/usr/bin/env bash
#
# Starts every JAM Vault service in this one container. The secrets are made on the first start and kept in volumes.

set -euo pipefail

SECRETS=/secrets
DATA=/etc/bitwarden

random() {
    openssl rand -hex 32
}

if [ ! -s "$SECRETS/settings.env" ]; then
    mkdir -p "$DATA/identity" "$DATA/core"
    certificate_password=$(random)
    openssl req -x509 -newkey rsa:4096 -sha256 -nodes -days 3650 -subj "/CN=JAM Vault local test" \
        -keyout /tmp/identity.key -out /tmp/identity.crt 2>/dev/null
    openssl pkcs12 -export -inkey /tmp/identity.key -in /tmp/identity.crt \
        -out "$DATA/identity/identity.pfx" -passout "pass:$certificate_password"
    rm /tmp/identity.key /tmp/identity.crt

    # The web vault refuses to run without https. Browsers warn about this certificate because nobody has vouched for it.
    mkdir -p "$DATA/tls"
    openssl req -x509 -newkey rsa:2048 -sha256 -nodes -days 3650 -subj "/CN=localhost" \
        -addext "subjectAltName=DNS:localhost" \
        -keyout "$DATA/tls/localhost.key" -out "$DATA/tls/localhost.crt" 2>/dev/null

    database_password="Aa1-$(random)"
    cat > "$SECRETS/settings.env" <<SETTINGS
export globalSettings__sqlServer__connectionString='Data Source=tcp:database,1433;Initial Catalog=vault;User ID=sa;Password=$database_password;Encrypt=True;TrustServerCertificate=True;Connect Timeout=30'
export globalSettings__identityServer__certificatePassword=$certificate_password
export globalSettings__internalIdentityKey=$(random)
export globalSettings__oidcIdentityClientKey=$(random)
export globalSettings__duo__aKey=$(random)
export globalSettings__installation__id=$(cat /proc/sys/kernel/random/uuid)
export globalSettings__installation__key=$(random)
SETTINGS
    # The database container waits for this file, so it is written last
    printf '%s' "$database_password" > "$SECRETS/database-password.new"
    chmod 644 "$SECRETS/database-password.new"
    mv "$SECRETS/database-password.new" "$SECRETS/database-password"
fi

. "$SECRETS/settings.env"
mkdir -p "$DATA/core/attachments/send" "$DATA/core/aspnet-dataprotection" "$DATA/logs"

export ASPNETCORE_ENVIRONMENT=Production
export globalSettings__selfHosted=true
export globalSettings__baseServiceUri__vault="${JAM_VAULT_URL:?}"
export globalSettings__baseServiceUri__internalApi=http://127.0.0.1:5001
export globalSettings__baseServiceUri__internalIdentity=http://127.0.0.1:5002
export globalSettings__baseServiceUri__internalNotifications=http://127.0.0.1:5004
export globalSettings__baseServiceUri__internalAdmin=http://127.0.0.1:5006
export globalSettings__baseServiceUri__internalVault=https://127.0.0.1:8443
export globalSettings__identityServer__certificateLocation="$DATA/identity/identity.pfx"
export globalSettings__knownProxies=127.0.0.1
export globalSettings__pushRelayBaseUri=REPLACE
export globalSettings__mail__replyToEmail=no-reply@localhost
export globalSettings__mail__smtp__host=127.0.0.1
export globalSettings__mail__smtp__port=1025
export adminSettings__admins=admin@example.com
unset ASPNETCORE_HTTP_PORTS

run() {
    cd "/opt/jam-vault/$1"
    ASPNETCORE_URLS="http://127.0.0.1:$2" exec dotnet "$1.dll"
}

wait_for() {
    # One hundred tries of three seconds. The first start has to create the database.
    for _ in $(seq 100); do
        if (exec 3<> "/dev/tcp/127.0.0.1/$1") 2>/dev/null; then
            return
        fi
        kill -0 "$2" 2>/dev/null || break
        sleep 3
    done
    echo "A service did not start. The messages above say why." >&2
    exit 1
}

# The test inbox. It keeps emails until the container is replaced, and never sends them on.
MP_WEBROOT=/inbox MP_UI_BIND_ADDR=127.0.0.1:5007 MP_SMTP_BIND_ADDR=127.0.0.1:1025 MP_DISABLE_VERSION_CHECK=true \
    mailpit --quiet &

echo "Preparing the database"
run Admin 5006 &
wait_for 5006 $!

echo "Starting the services"
run Identity 5002 &
wait_for 5002 $!
run Api 5001 &
wait_for 5001 $!
run Icons 5003 &
run Notifications 5004 &
wait_for 5004 $!
run Events 5005 &

nginx -g 'daemon off;' &
echo "JAM Vault is ready at $JAM_VAULT_URL"

# If one service stops, stop the container so that Docker starts everything again
wait -n
exit 1
