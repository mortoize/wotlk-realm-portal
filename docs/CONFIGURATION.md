# Configuration reference

Start with [installation](INSTALLATION.md). Configuration is split between startup/operator values and validated settings editable in the admin UI. Secrets are never frontend configuration.

## Sources and precedence

Functions optionally loads the private JSON file named by `PortalConfigPath`; Web uses `PortalWebConfigPath`. Environment variables are applied afterward and override JSON. Nested keys use `__`, for example `Native__AuthDatabase`. Changing startup values requires recreating the affected portal container. Keep private files out of the repository and readable only by the container's owner (Functions UID 10001, Web UID 1654).

The setup wizard can save encrypted installation configuration when those values have not been supplied by the operator. Explicit environment/private-JSON values remain authoritative; editing a wizard field cannot override them. The portal's runtime MySQL settings, realm definitions, prices and policies are separate from that encrypted installation state.

## Web

| Key | Purpose/default |
| --- | --- |
| `Backend:Mode` | Must be `Http`, including Dummy development |
| `Backend:BaseUrl` | Private Functions origin ending in `/api/`, e.g. `http://functions:8080/api/` |
| `Backend:ServiceKey` | Same private value as Functions `BackendServiceKey` |
| `Portal:Native` | `true` for the native UI/runtime mode |
| `Security:SecureCookies` | `true` behind production HTTPS; local loopback HTTP needs `false` |
| `Security:ReverseProxy` | One literal trusted proxy IP; omit when unused, never set to an empty string |
| `DataProtectionPath` | Persistent cookie-encryption keys; image default `/home/app/keys` |
| `Media:Root` | Read-only optional Armory appearance pack; example `/app/media/client` |
| `ASPNETCORE_HTTP_PORTS` | Image listens on `8080` |

Forwarded protocol/client headers are accepted only from trusted proxies. The public proxy must support WebSockets. The backend base URL and service key are server-side values and are never given to the browser.

## Functions

| Key | Purpose/default |
| --- | --- |
| `Portal:Mode` | Explicit `Dummy` or `Native`; default `Dummy` |
| `BackendServiceKey` | Required shared private API credential |
| `Security:StatePath` | Persistent installation key/token/config; image example `/home/site/portal-security` |
| `Security:TechnicalAccounts` | List of SOAP/bot service accounts excluded from human-first-admin detection |
| `Payments:PublicBaseUrl` | Canonical external origin for provider return/webhook URLs |
| `PortalData:Provider` | `MySql` for current native security/persistence |
| `PortalData:ConnectionString` | Separate portal database/runtime user; never the auth or world schema |
| `PortalData:ServerVersion` | Explicit MySQL version, e.g. `8.4.13` |
| `PortalData:ApplyMigrations` | `false` by default; use a reviewed one-off migration with DDL identity |
| `PortalData:LegacyJsonPath` | Optional one-time import into an empty portal store |
| `Native:ConnectionString` | Limited native SQL account; separate from portal persistence |
| `Native:AuthDatabase`, `Native:AuthDomainId` | Auth schema and stable account-domain identity |
| `Native:PortalTitle` | Initial title; admin appearance settings hold the configurable display title |
| `Native:EnableAdminActions` | Enables the explicitly implemented native action surface |
| `Native:SecretsKey` | Exactly 64 hex characters; encryption key for stored portal integration secrets |
| `Native:TotpMasterSecret` | Must match the existing core key exactly; blank only when the core has none |
| `Native:MinimumGmLevel` | 1–3, default 1; does not grant any GM rights |
| `Native:RegistrationEnabled` | Default `true` |
| `Native:DbcRoot` | Read-only matching DBC directory for Talents/Spells/Achievements |
| `Native:AllowedSoapHosts` | Explicit allowlist for realm SOAP destinations |
| `Native:ExcludedArmoryAccounts` | Additional operator exclusions independent of the admin bot toggle |

Each `Native:Realms` entry supplies `Id` (native realmlist ID), `CharacterDatabase`, `WorldDatabase`, optional `PlayerbotsDatabase`, status `Host`/`Port`, `SoapHost`/`SoapPort`/`SoapUsername`/`SoapPassword` and `Enabled`. Database names are validated SQL identifiers; credentials remain private. Container DNS names must resolve on the existing game network. A realm's SOAP credential is a dedicated game account with only the permissions needed by the supported commands.

The legacy `Json` portal document provider is a compatibility tool, not a supported substitute for current native security/payment/profile MySQL persistence. Missing SQL/migrations do not switch to dummy state.

## Session duration

Both services must use matching `Sessions` values:

| Key | Default minutes |
| --- | ---: |
| `AdminIdleMinutes` | 480 |
| `PlayerIdleMinutes` | 1440 |
| `AbsoluteMinutes` | 10080 |

Idle activity renews a session within its absolute limit. Logout, credential/factor changes and revoked GM rights can end it earlier. Web key persistence does not preserve Functions' in-memory authenticated-session tokens across a Functions restart; signing in again after that restart is expected. Do not confuse long-lived cookies with unlimited backend sessions.

## Admin-editable values

Authorized admins manage realms/capabilities, service availability, tiered FastForward prices, individual action prices, provider activation/credentials, SHARD packages and currency, daily reward quantity/mode/timezone, bot visibility, server title, templates/branding, welcome messages and realmlist host. Edits are validated, revision-checked and audited in the portal database. Existing DM/Playerbots access is checked from the selected realm before offering another purchase.

Mail has a separate settings screen and delivery log. Templates are editable per language with protected placeholders. TOTP defaults to required for admins and optional for players, using the same game/portal factor. See [security/mail and profiles](SECURITY-SETUP.md), [payments](PAYMENTS.md) and [welcome](WELCOME.md).

## Files and keys to retain

Retain the portal MySQL database, Web Data Protection volume, Functions security directory, `Native:SecretsKey` and the existing native TOTP master key together. SQL backups alone cannot recover encrypted integration credentials or installation state. Keep client media separate and read-only; it can be restored from its own verified pack. See [operations](OPERATIONS.md).


## Profession API1 and source freshness (0.4.0-RC1 candidate)

The existing two portal services support the deployed profession module without native code/image/schema changes. [Native contract, activation and limits](PROFESSION-EXECUTOR-CONTRACT.md). Player boost targets450/450, trainer/all and native specializations; recipes-all requires existing450/450. Online requests apply on next human login. Explicit admin profession policy opt-in is required; upgrades preserve prices and do not silently enable sales. Admin character operations are uncharged.

Apply reviewed portal-only migrations `20261216085231_NativeProfessionServices` and `20261216090642_StoreSourceFreshness` after backing up the own database/keys. They add policy/receipt context, cancellation/worker lease and source-fingerprint fields; no native tables. Normal runtime keeps `PortalData:ApplyMigrations=false`. Existing own-DB CRUD and native world SELECT grants suffice (including `world.updates`); no profession fulfillment SQL writes.

Two bounded workers live inside Functions: native receipt reconciliation (never redispatch) and Store source refresh. Store source fingerprints cover sorted world update names/hashes, Spell/ItemExtendedCost/AreaTable/Map DBC bytes and importer version. After a native data change, an existing indexed catalog becomes nonpurchasable while rebuilt; activation, rules, overrides and set definitions survive. Item and set dispatch recheck source freshness. Initial catalog creation still uses the admin refresh. Missing source access fails closed. Keep matching read-only DBC media mounted; never mount the Docker socket.

Upgrade only the Web and Functions images on the existing stack/network; no third service, Service Bus or worldserver restart is required. Keep database/key volumes and native image locks. Unknown receipts retain holds; no_changes releases without debit; only committed completion debits. Dummy mode remains synthetic.
