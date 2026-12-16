# Architecture and API boundaries

RealmPortal contains two independently runnable .NET 10 applications. The browser uses the Blazor Web App; Web calls the Functions HTTP API. Functions selects an explicit Dummy or Native backend. There is no in-process Web dummy fallback, Azure dependency, Service Bus or third portal worker container.

```mermaid
flowchart LR
  Browser -->|HTTPS / Blazor| Web
  Web -->|private HTTP + service key| Functions
  Functions -->|EF Core| PortalSQL[(Own portal MySQL DB)]
  Functions -->|limited SQL| GameSQL[(Existing auth / world / characters)]
  Functions -->|typed commands| SOAP[Per-realm SOAP]
  Functions -->|configured adapters| Providers[Mail / payment providers]
  Media[Read-only operator media] --> Web
```

## Source map

| Project/path | Responsibility |
| --- | --- |
| `src/RealmPortal.Contracts` | Typed requests/projections, account/realm references and backend interfaces |
| `src/RealmPortal.Web` | Public/player/admin routes and layouts, cookie authentication, localization, HTTP client, local media serving |
| `src/RealmPortal.Functions` | Versioned HTTP routes, private API boundary, installation/maintenance CLI and mail dispatcher |
| `src/RealmPortal.Dummy` | Explicit in-memory synthetic backend for UI development |
| `src/RealmPortal.Native` | Native SQL/SOAP adapters, EF persistence, security, payment adapters and durable player-service fulfillment |
| `client`, `scripts/build-client.mjs` | Locally bundled appearance viewer and browser code; no separate Node server |
| `tests` | Isolated .NET/MySQL tests, API/browser fixtures and manual exploration |
| `docs/plan`, `ui` | Historical/accepted design specifications and early clickable prototypes |

The API is rooted at `/api/v1` inside Functions. Web's typed `HttpPortalBackend` uses a base URL ending in `/api/`. No Functions endpoint needs a public host port. Payment webhooks enter through Web's narrowly defined routes and are relayed for provider signature validation. The provider verifies its own event; an arbitrary browser callback does not credit SHARD.

## Identity and authorization

The portal account is the game account (`AuthDomainId` + native account ID). Profile/wallet/security metadata supplement it; no independent portal password or parent identity exists. Registration writes the native SRP6 fields and realm-character rows transactionally. Password/TOTP changes affect the same game account. Public Armory projections exclude account identifiers, inventory, bank, gold and credentials.

Player and admin cookies/routes/layouts are separate. Functions rechecks account bans, security state and current GM/realm scope instead of trusting browser roles or posted account IDs. A protected first-run wizard can create the first human global GM using an explicit temporary bootstrap connection; the normal runtime identity cannot grant GM rights. An unavailable database is never treated as proof that no admin exists.

## Persistence and fulfillment

Portal-owned data is in its own MySQL database through EF Core. Settings, realms, tariffs, secrets, immutable receipts, audit, payment ledger, profiles and service quotes/orders have distinct entities. The security aggregate is encrypted at rest; provider secrets use a separate retained key. Native game data remains in its existing schemas and the Web opens no SQL/SOAP connection. [Persistence details](PORTAL-DATA.md).

Player service selection produces a short-lived quote automatically. Its immutable configuration and account/realm/character state are checked again at confirmation. SHARD holds and durable orders prevent an unverified SOAP result from becoming a duplicate debit or invented success. The native receipt/status path reconciles uncertain delivery; history records the actual state. Owned module access is omitted and native FastForward reservations can be listed even when not created by this portal. [Service behavior and limits](PLAYER-SERVICES.md).

The mail dispatcher runs inside Functions against the persisted outbox. Payment adapters are pluggable and individually activated; no real checkout is enabled just because an adapter exists. Native Store uses a separate indexed catalog and verified one-item SOAP mail delivery ([Store](STORE.md)); Trade and profession/recipe executor fulfillment remain outside the current native implementation. [Current limits](OPERATIONS.md#limitations).

## UI and media

The three templates share typed content/components but can arrange it differently. UI strings come from JSON catalogs; English WoW data names remain canonical. Public pages use the signed-in shell when appropriate. Character equipment, saved Stats and detail tabs share the same character-sheet components in Armory and private character views.

M2/BLP/DBC appearance media is an optional read-only operator volume. Web serves only indexed supported media paths; game files are excluded from Git, build context, release source archive and images. Missing media does not prevent textual character/item data. Native DBC lookup for talent/achievement metadata is a different read-only Functions input. [Armory data](ARMORY-DATA.md), [appearance/localization](ARMORY-LOCALIZATION.md).


## Profession API1 and source freshness (0.4.0-RC1 candidate)

The existing two portal services support the deployed profession module without native code/image/schema changes. [Native contract, activation and limits](PROFESSION-EXECUTOR-CONTRACT.md). Player boost targets450/450, trainer/all and native specializations; recipes-all requires existing450/450. Online requests apply on next human login. Explicit admin profession policy opt-in is required; upgrades preserve prices and do not silently enable sales. Admin character operations are uncharged.

Apply reviewed portal-only migrations `20261216085231_NativeProfessionServices` and `20261216090642_StoreSourceFreshness` after backing up the own database/keys. They add policy/receipt context, cancellation/worker lease and source-fingerprint fields; no native tables. Normal runtime keeps `PortalData:ApplyMigrations=false`. Existing own-DB CRUD and native world SELECT grants suffice (including `world.updates`); no profession fulfillment SQL writes.

Two bounded workers live inside Functions: native receipt reconciliation (never redispatch) and Store source refresh. Store source fingerprints cover sorted world update names/hashes, Spell/ItemExtendedCost/AreaTable/Map DBC bytes and importer version. After a native data change, an existing indexed catalog becomes nonpurchasable while rebuilt; activation, rules, overrides and set definitions survive. Item and set dispatch recheck source freshness. Initial catalog creation still uses the admin refresh. Missing source access fails closed. Keep matching read-only DBC media mounted; never mount the Docker socket.

Upgrade only the Web and Functions images on the existing stack/network; no third service, Service Bus or worldserver restart is required. Keep database/key volumes and native image locks. Unknown receipts retain holds; no_changes releases without debit; only committed completion debits. Dummy mode remains synthetic.
