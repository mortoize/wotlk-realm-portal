# Documentation

[Project overview](../README.md) · [Magyar összefoglaló](../README.hu.md)

## Install and operate

| Guide | What it covers |
| --- | --- |
| [Installation HOWTO](INSTALLATION.md) | New WotLK environment, existing-stack integration, first admin, URLs and client connection |
| [Self-host example](../examples/selfhost/README.md) | Compose, SQL/bootstrap and configuration templates |
| [Configuration](CONFIGURATION.md) | Web/Functions options, secrets, persistence, network and session defaults |
| [Container images](CONTAINER-IMAGES.md) | Included docs, OCI metadata, ports, users, volumes, health and image publication |
| [Operations](OPERATIONS.md) | Backup, migration, update, rollback, diagnostics and current limitations |
| [Security/setup](SECURITY-SETUP.md) | Shared TOTP, recovery export, first-admin wizard, mail/O365/Gmail/SMTP, verification/reset |
| [Portal data](PORTAL-DATA.md) | Separate MySQL database, EF entities/migrations and SQL privileges |

## Feature reference

[Current implemented scope and remaining gates](STATUS.md)

[Warmane encrypted intake and GM review](MIGRATION-EVIDENCE.md) · [Deferred Exporter Addon handoff](plan/TRANSFER-ADDON-HANDOFF.md)

| Guide | What it covers |
| --- | --- |
| [Architecture/API](ARCHITECTURE.md) | Boundaries, authentication and endpoint families |
| [Native foundations](NATIVE-FOUNDATIONS.md) | WotLK credentials, registration, sessions and public projection boundaries |
| [Native administration](NATIVE-ADMINISTRATION.md) | GM scope, autocomplete, online state and audited SOAP actions |
| [Player services](PLAYER-SERVICES.md) | Automatic pricing, SHARD holds, fulfillment, FF reservations and reconciliation |
| [Store](STORE.md) | Source-based Pre-ICC catalog, admin review/prices and verified one-item delivery |
| [Trade](TRADE.md) | Portal EF escrow/settlement, typed Functions API, player/admin Dummy flow and explicit native activation gate |
| [Account movements](ACCOUNT-MOVEMENTS.md) | Private invitations, two independent WotLK approvals, own EF persistence, Dummy completion and native retirement handoff |
| [Trade Functions escrow plan](plan/TRADE-FUNCTIONS-ESCROW.md) | Functions-owned custody/settlement, existing SOAP/SQL candidates and native session/cache acceptance gates; planning only |
| [Optional Trade executor](TRADE-EXECUTOR-CONTRACT.md) | Pinned native capability assessment and an optional extension contract if existing interfaces cannot meet the escrow guarantees |
| [Payments](PAYMENTS.md) | Dummy/PayPal/Stripe, packages, currency and webhook/provider state |
| [Armory data](ARMORY-DATA.md) | Saved Stats, Talents/Specs, Professions, Achievements and filters |
| [Armory/localization/media](ARMORY-LOCALIZATION.md) | Five JSON locales, English WoW names and optional local 3D assets |
| [Operation log](OPERATION-LOG.md) | Persistent events, filters, pagination and GM visibility |
| [Welcome](WELCOME.md) | Editable localized greetings and connection instructions |
| [Recommended addons](ADDONS.md) | Public own/fork Stable/RC ZIP downloads, GM catalog and persistent refresh |
| [Character lifecycle preparation](CHARACTER-LIFECYCLE.md) | Implemented Warmane discovery, durable requests/policies and retained-deletion previews; native execution remains gated |
| [Profession API1 contract](PROFESSION-EXECUTOR-CONTRACT.md) | Implemented portal adapter for the existing native profession/recipe module; explicit activation and native constraints |

## Planned modules

These are analysis/handoff documents, not implemented or enabled services.

| Plan | Scope and activation gate |
| --- | --- |
| [Verified Warmane migration](plan/WARMANE-MIGRATION.md) | Automatic admission after successful source-character verification, admin policies, new target characters only; source identity and native creation proofs required |
| [Full Warmane transfer completion](plan/WARMANE-FULL-TRANSFER.md) | Selected player-side export addon, quests/achievements/pets/mounts/inventory, GM review of publicly unverifiable packages, source claims and native import receipts; planning only |
| [Deleted-character recovery](plan/DELETED-CHARACTER-RECOVERY.md) | Realm-scoped GM listing/preview/restore of retained soft deletions; retention and native completion/concurrency acceptance required |
| [Native Trade module](plan/NATIVE-TRADE-MODULE.md) | Separate server-session handoff for admission, asset custody and durable receipts; server code is outside this portal task |

## Contribute and verify

[Development](DEVELOPMENT.md) · [Contributing/translations](../CONTRIBUTING.md) · [Security reporting](../SECURITY.md) · [Store verification](STORE-VERIFICATION.md) · [Manual Playwright exploration](PLAYWRIGHT-EXPLORATION.md) · [Changelog](../CHANGELOG.md) · [Third-party notices](../THIRD-PARTY-NOTICES.md)

The accepted feature source e8f1d3d passed 792 .NET/MySQL, 121 HTTP/UI and 9 security/browser tests. The integrated RC receives its own exact-commit CI and image/package verification in the Release assets. Automated fixtures do not certify every live game/payment/mail transaction.

## Historical and operator-specific material

`docs/plan/`, the root `surface-brief.md` and the prototype-era design descriptions retain the design history. Current runnable behavior is described by the guides above and the source. `VERIFICATION.md`, `SECURITY-SETUP-VERIFICATION.md` and `SECURITY-FEEDBACK-VERIFICATION.md` are dated evidence for their respective earlier packages; their old counts are not current totals.

[Monster deployment](../deploy/monster/README.md) is a site-specific overlay. Its IPs and paths are examples of that existing installation, not defaults for a new server. The public HOWTO uses neutral hostnames and isolated example paths.

- [Profession API1 contract and activation](PROFESSION-EXECUTOR-CONTRACT.md)
- [Profession candidate verification](PROFESSION-VERIFICATION.md)

- [Store/journal fix verification](STORE-JOURNAL-VERIFICATION.md)

- [Reference iLvl/Heroic pricing verification](STORE-REFERENCE-PRICING-VERIFICATION.md) — arithmetic, source context, preview and rollout scope.

- [Trade candidate Monster deployment and CI evidence](TRADE-DEPLOYMENT.md)
