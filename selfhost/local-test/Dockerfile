# Every JAM Vault service in one image, for trying it out on a single computer. Never use it for real data.
# build.sh prepares the files that this copies.
FROM mcr.microsoft.com/dotnet/aspnet:10.0

RUN apt-get update \
    && apt-get install -y --no-install-recommends nginx-light openssl \
    && rm -rf /var/lib/apt/lists/* /etc/nginx/sites-enabled/default

# Mailpit (MIT licence) catches every email that the server sends and shows it in the browser. Nothing is delivered.
COPY --from=axllent/mailpit:v1.35.1@sha256:1f1a10999bb1ff72519f4d2693b1e08d878dd90f3beeb6abb5ecf1889f960721 /mailpit /usr/local/bin/mailpit
COPY services /opt/jam-vault
COPY web /opt/jam-vault/web
COPY nginx/mime.types nginx/proxy.conf nginx/security-headers.conf nginx/nginx.conf /etc/nginx/
COPY entrypoint.sh /entrypoint.sh
RUN chmod +x /entrypoint.sh

EXPOSE 8443
VOLUME ["/etc/bitwarden", "/secrets"]
ENTRYPOINT ["/entrypoint.sh"]
