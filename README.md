# RealmPortal

[Implemented scope and remaining work](docs/STATUS.md)
[![Checks](https://github.com/mortoize/wotlk-realm-portal/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/mortoize/wotlk-realm-portal/actions/workflows/ci.yml)
[![Releases](https://img.shields.io/github/v/release/mortoize/wotlk-realm-portal?include_prereleases)](https://github.com/mortoize/wotlk-realm-portal/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

A self-hosted WotLK player and administrator portal by **Mortoize**. Two Linux images: a Blazor Web App and a private Azure Functions host. Both run on your own Docker server; Azure, Service Bus and Azurite are not required.

[Magyar összefoglaló](README.hu.md) · [Documentation](docs/README.md) · [Build your own WotLK environment](docs/INSTALLATION.md) · [Report a bug](https://github.com/mortoize/wotlk-realm-portal/issues)

The portal account **is the WotLK account**. Functions authenticates against the existing AzerothCore account and talks to each realm's SOAP interface. Portal-owned settings, profiles, payments, orders and audit data live in a **separate MySQL database through EF Core**. Only Functions accesses SQL/SOAP; the browser talks to Web.

[Character lifecycle preparation](docs/CHARACTER-LIFECYCLE.md) provides Warmane discovery and retained-deletion search. [Encrypted package intake and GM review](docs/MIGRATION-EVIDENCE.md) adds immutable section previews and globally unique source reservations. Addon development is deferred; native create/restore execution remains gated.

[Account movements](docs/ACCOUNT-MOVEMENTS.md) adds private invitations and independent approval by both WotLK accounts, with explicit Dummy execution. Native character transfer and permanent account retirement remain separately gated.

```mermaid
flowchart LR
    Browser --> Web[RealmPortal Web]
    Web --> Functions[Private Functions API]
    Functions --> PortalDB[(Own portal database)]
    Functions --> GameDB[(Existing WotLK databases)]
    Functions --> SOAP[Existing realm SOAP]
```

## Try the demo

Install Docker Engine/Desktop with Compose v2, clone this repository, then run:

```sh
git clone https://github.com/mortoize/wotlk-realm-portal.git
cd wotlk-realm-portal
docker compose up --build -d --wait
```

| URL | Purpose |
| --- | --- |
| http://localhost:17810/ | Welcome and connection guide |
| http://localhost:17810/login | Player sign-in |
| http://localhost:17810/admin/login | Separate administrator sign-in |
| http://localhost:17810/armory | Public Armory |
| http://localhost:17810/status | Server status |
| http://localhost:17810/health/ready | Web + Functions readiness |

Demo players: `TESTACCOUNT` or `FAMILYTEST`; demo administrator: `SERVERADMIN`. Code: **123456**. Do not enter a real password in demo mode. This is synthetic data, an in-memory wallet and simulated fulfillment; restarting Functions resets it.

The default Web port is loopback-only. Functions is private. Stop the demo with `docker compose stop`; [configuration](docs/CONFIGURATION.md) describes the optional `.env` settings.

## Run with your WotLK server

Follow the [complete Docker/Compose HOWTO](docs/INSTALLATION.md). It covers both a new family/test environment built from existing native images and adding the two portal services to an existing stack. [Self-host example files](examples/selfhost/README.md) include Compose, configuration templates, database bootstrap examples and the URL map.

This repository builds **only the two portal images**. AzerothCore, Playerbots, FastForward and other native modules remain separate products; the HOWTO consumes their already published images. A new environment needs compatible game data and database initialization. An existing environment must keep its own databases, images, network, keys and native configuration.

The protected `/setup` wizard handles missing configuration and the first human global GM. It does not silently create databases or grant itself SQL privileges. See [account security and setup](docs/SECURITY-SETUP.md), [persistence](docs/PORTAL-DATA.md) and [operating/upgrading](docs/OPERATIONS.md).

## Available functionality

| Area | Native mode | Dummy mode |
| --- | --- | --- |
| WotLK identity, registration, GM administration | Existing account, SRP6, realm-scoped GM rights | Explicit sample identities |
| TOTP, recovery, email verification/reset, profiles | Shared game/portal factor, own encrypted persistence; configurable mail providers | Isolated demo/testing flows |
| Armory | Human characters by default; grid search/sort/page, gear, saved Stats, Talents/Specs, Professions and Achievements when source data exists | Synthetic sample characters and items |
| Character administration and Unstuck | Typed, scoped, audited SOAP actions with online/offline checks | Simulated actions |
| Player services | Rename, Customize, Race Change, Faction Change, FastForward Prepare/Apply, realm DM/Playerbots access, API1 profession/recipes | Simulated service catalog |
| Service commerce | Persistent quotes, exact SHARD holds, native receipt reconciliation; owned access hidden; own FF reservations | Simulated orders/receipts |
| Payment adapters | Dummy, PayPal and Stripe; credentials, currency, packages and activation configured by admin | Dummy top-up; no payment details |
| Store | AH categories, configurable source/quality/iLvl rules, reference-iLvl/Heroic pricing, FF/manual item sets, verified native mail purchases; inactive until configured | Synthetic preview |
| Profession/recipes | Fixed450 boost, trainer/all recipes, specialization, next-human-login receipt proof; explicit admin opt-in | Synthetic catalog and receipt simulation |
| [Trade](docs/TRADE.md) | EF/MySQL escrow and shared SHARD holds implemented; native asset movement remains disabled pending its safety gate | Synthetic listing, exact-instance detail, purchase, return and admin policy flow |
| Welcome, languages, appearance | Editable per-language message and realmlist guide; hu/en/de/es/ru; Dalaran/Icecrown/Chronicle | Same UI components |

Daily reward amount, timezone and claim policy are configurable; native automatic world-entry reward processing remains separate from the implemented admin settings. Missing native data or capabilities are shown explicitly. A saved stat sheet is not a live game inspect. Payment adapters are not automatically enabled and automated tests do not prove a live purchase.

[Store](docs/STORE.md) · [Player services](docs/PLAYER-SERVICES.md) · [Profession API1](docs/PROFESSION-EXECUTOR-CONTRACT.md) · [Armory data](docs/ARMORY-DATA.md) · [Payments](docs/PAYMENTS.md) · [Welcome](docs/WELCOME.md) · [Current limitations](docs/OPERATIONS.md#limitations)

## Images

Published repository names:

- `proget.ovinet.hu/eu-ronique-docker/acore/ac-wotlk-portal-web`
- `proget.ovinet.hu/eu-ronique-docker/acore/ac-wotlk-portal-functions`

Use the versioned images/digests in the matching Release image manifest. Both images include documentation at `/usr/share/doc/realmportal`, source/version/license OCI labels and health checks. Runtime users are Web **1654:1654** and Functions **10001:10001**. No game client media or production secrets are included.

```sh
docker run --rm --entrypoint cat "$PORTAL_WEB_IMAGE" /usr/share/doc/realmportal/IMAGE.md
```

[Container contents and configuration](docs/CONTAINER-IMAGES.md) explain ports, volumes, health checks, build arguments and publication verification.

## Development and verification

Use the SDK selected by [global.json](global.json), Node.js22+, Docker Compose v2 and Playwright Chromium.

```sh
npm ci
npm run build:client
dotnet build RealmPortal.slnx -c Release
docker compose -f compose.yaml -f compose.test.yaml up --build -d --wait
BASE_URL=http://127.0.0.1:17810 FUNCTIONS_URL=http://127.0.0.1:17811/api/v1 npm test
BASE_URL=http://127.0.0.1:17810 FUNCTIONS_URL=http://127.0.0.1:17811/api/v1 npm run test:security
```

The separate Functions host is required in development too. For native persistence tests, use [the isolated test MySQL setup](docs/DEVELOPMENT.md); never point a test connection at a game or production database. [Manual Playwright exploration](docs/PLAYWRIGHT-EXPLORATION.md) is available separately.

[Development guide](docs/DEVELOPMENT.md) · [Architecture/API](docs/ARCHITECTURE.md) · [Contributing/translations](CONTRIBUTING.md) · [Security reporting](SECURITY.md) · [Changelog](CHANGELOG.md)

## License and credits

Copyright ©2026 **Mortoize**. RealmPortal-owned code is [MIT licensed](LICENSE). Third-party libraries retain their own licenses and authors; see [third-party notices](THIRD-PARTY-NOTICES.md). AzerothCore and the native modules retain their original upstream/fork credits and licenses. Game client data is provided separately by the operator.

## Recommended addons

Public WotLK addon downloads at `/addons`, separate GM source management at `/admin/addons`, with latest published Stable/RC ZIPs and an in-host Functions refresh worker. See [configuration, installation and upgrade details](docs/ADDONS.md). Native Trade remains deferred pending the separate [native module](docs/plan/NATIVE-TRADE-MODULE.md).
