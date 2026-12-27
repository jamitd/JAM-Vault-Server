# Keeps one JAM Vault server up to date. It is the only container that may control Docker.
# Built from the selfhost folder.
FROM docker:29-cli@sha256:cc8dfc3346c62e18fef4a763004e6a4a09edbe23c2796b5a531bc416fea27439 AS docker

FROM ghcr.io/sigstore/cosign/cosign:v3.0.4@sha256:0b015a3557a64a751712da8a6395534160018eaaa2d969882a85a336de9adb70 AS cosign

FROM ubuntu:24.04

RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates curl gnupg jq tzdata \
    && rm -rf /var/lib/apt/lists/*

COPY --from=docker /usr/local/bin/docker /usr/local/bin/docker
COPY --from=docker /usr/local/libexec/docker/cli-plugins/docker-compose /usr/local/libexec/docker/cli-plugins/docker-compose
COPY --from=cosign /ko-app/cosign /usr/local/bin/cosign
COPY updater/jam-vault-updater updater/test-server.sh updater/live-server.sh /opt/updater/
RUN chmod +x /opt/updater/jam-vault-updater && ln -s /opt/updater/jam-vault-updater /usr/local/bin/jam-vault

ENV TZ=Europe/London
HEALTHCHECK --interval=60s --start-period=60s CMD test -n "$(find /state/heartbeat-$(hostname) -mmin -3)"
ENTRYPOINT ["jam-vault"]
CMD ["watch"]
