# Licensing

The code in this repository is licensed under the [GNU Affero General Public License v3.0](LICENSE_AGPL.txt).

## Where does this code come from?

It is a modified version of the [Bitwarden server](https://github.com/bitwarden/server). Existing copyright notices stay in place.

## What was removed?

Bitwarden offers part of its server under a separate commercial license, the Bitwarden License. Everything under that license has been removed, so this server has no:

- single sign-on (SSO) service
- SCIM directory provisioning service
- Secrets Manager
- provider portal for managing many customer organizations
- privileged access management (PAM)

## How is that kept true?

`dev/check_open_source.sh` fails if commercial code is in the source tree or in a published build. The image build in `.github/workflows/jam-build.yml` runs it on the source and on every image.

When merging changes from the Bitwarden repository, leave out `bitwarden_license/` and any project reference to it. The `OSS` constant in `Directory.Build.props` keeps `#if !OSS` code out of the build.
