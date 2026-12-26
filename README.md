<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/email/v1/logo-landscape-white-line.png" />
    <img src="assets/email/v1/logo-landscape-black-line.png" alt="JAM IT &amp; Design" width="150" />
  </picture>
</p>

# JAM Vault Server

JAM Vault is a password manager from [JAM IT & Design](https://jamitd.co.uk). This repository contains the APIs, database, and other core infrastructure used by the JAM Vault apps.

The server is written in C# using .NET with ASP.NET Core. The database is written in T-SQL/SQL Server. The codebase can be developed, built, run, and deployed on Windows, macOS, and Linux.

## Based on Bitwarden open source software

JAM Vault was developed using [Bitwarden® open source software](https://github.com/bitwarden/server), Copyright © Bitwarden Inc. JAM Vault is a separate product. It is not made, supported, or endorsed by Bitwarden. Bitwarden is a trademark of Bitwarden Inc.

See [`LICENSE.txt`](LICENSE.txt) and [`LICENSE_AGPL.txt`](LICENSE_AGPL.txt) for the licence terms. The complete source code of the JAM Vault server is in this repository.

## Developer documentation

The code still follows the upstream project closely, so its [Server Setup Guide](https://contributing.bitwarden.com/getting-started/server/guide) and [Contributing Documentation](https://contributing.bitwarden.com/) remain the reference for build instructions, tooling, and code style.

Requirements for running the server:

- [Docker](https://www.docker.com/community-edition#/download)
- [Docker Compose](https://docs.docker.com/compose/install/) (already included with some Docker installations)

## Branding

- Email images are in [`assets/email/v1`](assets/email/v1). See the [assets README](assets/README.md) for how they are hosted.
- Internal names, such as the `Bit.*` namespaces, `Bitwarden-*` request headers, and `/etc/bitwarden` paths, are kept on purpose. The apps, stored data, and upstream updates depend on them.

## Contribute

Please open pull requests against the `main` branch. Security reports are covered in [`SECURITY.md`](SECURITY.md).

Consider installing the git pre-commit hook for automatic formatting:

```bash
git config --local core.hooksPath .git-hooks
```
