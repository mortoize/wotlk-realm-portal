<div align="center">

# Mortoize's RealmPortal

[![Release](https://img.shields.io/github/v/release/mortoize/wotlk-realm-portal?include_prereleases&style=flat&color=d7b56d)](https://github.com/mortoize/wotlk-realm-portal/releases) [![WoW 3.3.5a](https://img.shields.io/badge/WoW-3.3.5a%20%2F%2012340-76b8e7?style=flat)](docs/COMPATIBILITY.md) [![Docker](https://img.shields.io/badge/Docker-two%20images-76b8e7?style=flat)](docs/CONTAINER-IMAGES.md) [![License](https://img.shields.io/badge/license-MIT-d7b56d?style=flat)](LICENSE)

[![Checks](https://github.com/mortoize/wotlk-realm-portal/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/mortoize/wotlk-realm-portal/actions/workflows/ci.yml) [![Issues](https://img.shields.io/badge/issues-report%20a%20bug-76b8e7?style=flat)](https://github.com/mortoize/wotlk-realm-portal/issues) [![Buy Me a Coffee](https://img.shields.io/badge/Buy_Me_a_Coffee-support-ffdd00?style=flat&logo=buymeacoffee&logoColor=000)](https://buymeacoffee.com/mortoize)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/branding/logo-dark.png">
  <source media="(prefers-color-scheme: light)" srcset="docs/branding/logo-light.png">
  <img src="docs/branding/logo-light.png" alt="Mortoize's RealmPortal: an open gold gateway with a blue portal" width="720">
</picture>

**Your WotLK realm, characters and player services, together in a self-hosted portal.**

[Quick start](#quick-start) · [Installation](docs/INSTALLATION.md) · [Documentation](docs/README.md) · [Support](SUPPORT.md)

[Features](#features) · [Compatibility](#compatibility-and-status) · [Downloads](#downloads) · [Magyar](README.hu.md)

</div>

## Features

- **One WotLK identity.** Existing game accounts, realm-scoped GM access, editable profiles, TOTP/recovery and configurable email.
- **Public Armory and realm status.** Search, ranking, equipment, saved Stats, Talents/Specs, Professions and Achievements when source data is available. Human characters are shown by default.
- **Player and admin services.** Unstuck, character changes, FastForward Prepare/Apply, profession/recipe services and realm access, with current native requirements and audited results.
- **A configurable Store.** AH categories, source/quality/iLvl rules, reference-iLvl/Heroic pricing, item sets and verified native mail delivery. Providers, prices and activation belong to the administrator.
- **Player workflows.** Trade, account merge/character transfer and Warmane intake have persistent portal preparation and explicit native execution gates; see [current scope](docs/STATUS.md).
- **Recommended addons.** Public downloads of the latest published Stable/RC packages from maintained own and fork repositories.
- **Your server's presentation.** Five UI languages, Dalaran/Icecrown/Chronicle templates and an editable welcome/realmlist guide. WoW names stay English.

The portal has **two Docker images**: Blazor Web and a private Functions API. Both run on your own server. Azure, Service Bus and Azurite are not required. Portal-owned settings, wallets, orders and audit use a separate MySQL database through EF Core; only Functions accesses SQL/SOAP.

## Quick start

Install Docker Engine/Desktop with Compose v2, then start the explicit Dummy demo:

```sh
git clone https://github.com/mortoize/wotlk-realm-portal.git
cd wotlk-realm-portal
docker compose up --build -d --wait
```

| Open | Purpose |
|---|---|
| [localhost:17810](http://localhost:17810/) | Welcome and connection guide |
| [/login](http://localhost:17810/login) | Player sign-in |
| [/admin/login](http://localhost:17810/admin/login) | Separate administrator sign-in |
| [/armory](http://localhost:17810/armory) | Public Armory |
| [/status](http://localhost:17810/status) | Realm status |

Demo players: `TESTACCOUNT` or `FAMILYTEST`; administrator: `SERVERADMIN`; code: **123456**. The demo uses synthetic data, simulated fulfillment and an in-memory wallet. Do not enter real credentials. Restarting Functions resets its sample state. Stop it with `docker compose stop`.

## Installation

Follow the [Docker/Compose HOWTO](docs/INSTALLATION.md) for a new family/test environment or the two-service overlay for an existing WotLK stack. [Example files](examples/selfhost/README.md) cover configuration, SQL bootstrap and URLs.

Use the existing compatible AzerothCore/module images. This repository builds only the two portal images. Existing installations retain their own game databases, stack/network, keys and native configuration. The protected `/setup` wizard guides missing configuration and first-admin setup; database privileges remain an operator step.

## Compatibility and status

The [compatibility matrix](docs/COMPATIBILITY.md) separates portal support, native capabilities and live acceptance. [Implemented scope](docs/STATUS.md) is the current feature reference; [testing](docs/TESTING.md) links exact release and CI evidence.

Native Trade fulfillment and account movement remain gated. Account merge additionally needs permanent native source-account retirement; Warmane intake does not create a character, and retained-deletion previews do not restore one. Native daily world-entry reward processing is also pending. Configured payment/mail adapters and automated tests do not establish live provider acceptance.

## Downloads

[Releases](https://github.com/mortoize/wotlk-realm-portal/releases) provide versioned source, verification and immutable image references. Choose both images from the same release manifest:

```text
proget.ovinet.hu/eu-ronique-docker/acore/ac-wotlk-portal-web
proget.ovinet.hu/eu-ronique-docker/acore/ac-wotlk-portal-functions
```

Each image includes its operational documentation at `/usr/share/doc/realmportal`. See [container contents and configuration](docs/CONTAINER-IMAGES.md). RC releases do not update stable `latest` aliases. Publishing and deployment are separate actions.

## Documentation

[Install](docs/INSTALLATION.md) · [Configure](docs/CONFIGURATION.md) · [Operate](docs/OPERATIONS.md) · [Integrate](docs/COMPATIBILITY.md) · [Feature guides](docs/README.md#feature-reference)

<details>
<summary>For developers: source layout and validation</summary>

| Path | Purpose |
|---|---|
| `src/RealmPortal.Web` | Shared player/admin UI; typed HTTP client only |
| `src/RealmPortal.Functions` | Private API and in-host workers |
| `src/RealmPortal.Native` | Scoped SQL/SOAP adapters and own EF/MySQL persistence |
| `src/RealmPortal.Dummy` | Explicit synthetic demonstration |
| `tests/` | .NET, isolated MySQL, HTTP/browser and maintainer-tool checks |
| `docs/`, `examples/`, `docker/` | Guides, self-host examples and image contracts |

Use the SDK in [global.json](global.json), Node.js22+, Python3.11+, Docker Compose v2 and Playwright Chromium. See [Development](docs/DEVELOPMENT.md), [Testing](docs/TESTING.md), [Releases](docs/RELEASING.md) and [Contributing/translations](CONTRIBUTING.md). The separate Functions host is required in development too. Game media, credentials and local test artifacts stay outside source packages.

</details>

## Help and support

[Report a reproducible issue](https://github.com/mortoize/wotlk-realm-portal/issues) with the portal version, mode and sanitized reproduction. Read [Support](SUPPORT.md) and [Security reports](SECURITY.md) before sharing sensitive details.

If these tools help you, [Buy Me a Coffee](https://buymeacoffee.com/mortoize) supports their development. Donations are optional.

## Credits and license

Developed and maintained by **Mortoize**. RealmPortal-owned code and new repository artwork use [MIT](LICENSE). Third-party libraries, AzerothCore and native modules retain their authors and terms; see [third-party notices](THIRD-PARTY-NOTICES.md). [Visual identity](docs/branding/README.md) records the original artwork and light/dark exports. Game client data is provided separately by the operator.
