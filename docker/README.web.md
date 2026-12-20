# RealmPortal Web image

The migration pages now support encrypted file intake, section/nested-list paging, confirmation and explicit GM review. No password is persisted or placed in URLs; the form clears it after attempts. Accepted packages visibly wait for the separately developed native importer. The Exporter Addon is deferred. See included `docs/MIGRATION-EVIDENCE.md`.

Character lifecycle screens are `/account/migration`, `/admin/migrations` and `/admin/characters/deleted`. They use typed Functions HTTP calls and retain the authenticated shell in all templates/locales. Source discovery and saved previews do not authorize a native grant. See the included `docs/CHARACTER-LIFECYCLE.md`.

The public Blazor UI. The portal account is the WotLK account; this image never connects directly to SQL or SOAP. It calls the private Functions API over HTTP.

- Entry: dotnet /app/RealmPortal.Web.dll; internal HTTP port 8080; UID/GID 1654.
- Required backend options: Backend__Mode=Http, Backend__BaseUrl=http://functions:8080/api/, Backend__ServiceKey matching Functions BackendServiceKey.
- Portal__Native=true selects native UI expectations. Backend mode is configured independently on Functions.
- Security__SecureCookies=true for the public HTTPS deployment. Configure Security__ReverseProxy with the actual trusted proxy IP; do not trust arbitrary forwarded headers.
- Persist DataProtectionPath=/home/app/keys, owner 1654. Optional Media__Root=/app/media/client is a read-only operator media pack.
- /health is liveness; /health/ready also checks Functions. Public routes include /, /login, /register, /armory and /status; administrator entry is /admin/login.
- Normal output goes to container logs. Do not put SQL/provider secrets in Web configuration.

Full instructions: docs/INSTALLATION.md, docs/CONFIGURATION.md and docs/OPERATIONS.md in this directory. The image includes license/third-party notices and public configuration templates. OCI image labels contain version and source revision.

Signed-in `/store` provides the native Store and `/admin/store` its scoped AH-style catalog, ordered price/inclusion rules and FF/manual item-set controls. Web uses typed Functions HTTP contracts; it needs no native SQL credentials. See docs/STORE.md.

Store admin and player views share compact AH lists and on-demand item tooltips. Catalogs show only the automatic rule-defined offer; source review and per-item pricing are not prerequisites. Item detail navigation remains available.


## Profession API1 and source freshness (0.4.0-RC1 candidate)

The existing two portal services support the deployed profession module without native code/image/schema changes. [Native contract, activation and limits](../docs/PROFESSION-EXECUTOR-CONTRACT.md). Player boost targets450/450, trainer/all and native specializations; recipes-all requires existing450/450. Online requests apply on next human login. Explicit admin profession policy opt-in is required; upgrades preserve prices and do not silently enable sales. Admin character operations are uncharged.

Apply reviewed portal-only migrations `20261216085231_NativeProfessionServices` and `20261216090642_StoreSourceFreshness` after backing up the own database/keys. They add policy/receipt context, cancellation/worker lease and source-fingerprint fields; no native tables. Normal runtime keeps `PortalData:ApplyMigrations=false`. Existing own-DB CRUD and native world SELECT grants suffice (including `world.updates`); no profession fulfillment SQL writes.

Two bounded workers live inside Functions: native receipt reconciliation (never redispatch) and Store source refresh. Store source fingerprints cover sorted world update names/hashes, Spell/ItemExtendedCost/AreaTable/Map DBC bytes and importer version. After a native data change, an existing indexed catalog becomes nonpurchasable while rebuilt; activation, rules, overrides and set definitions survive. Item and set dispatch recheck source freshness. Initial catalog creation still uses the admin refresh. Missing source access fails closed. Keep matching read-only DBC media mounted; never mount the Docker socket.

Upgrade only the Web and Functions images on the existing stack/network; no third service, Service Bus or worldserver restart is required. Keep database/key volumes and native image locks. Unknown receipts retain holds; no_changes releases without debit; only committed completion debits. Dummy mode remains synthetic.


## 0.4.0-RC2 compatibility fix

Current character spell reads use guid/spell/specMask. The admin journal has bounded, authorized current identity resolution and server-side actor/character/current-owner filters before paging. No migration or additional native write permission; update the same two portal services. See [operation log](../docs/OPERATION-LOG.md) and [Store](../docs/STORE.md).

## Reference pricing candidate0.5.0-RC2

The focused Store rule editor places reference-iLvl/Heroic fields first, automatic before/after preview next, and explicit save last. Five locales, three templates and shared Heroic item tooltips use the typed Functions contract. Browser-side catalog or money calculation is not introduced. See docs/STORE.md and docs/STORE-REFERENCE-PRICING-VERIFICATION.md.

Trade pages are `/trade` and the separate GM-only `/admin/trade`. The Web uses typed Functions HTTP calls for paging, asset selection, confirmation and policy updates; it never accesses a game or portal database. The native readiness notice is authoritative and no client-side switch enables fulfillment. See the included `docs/TRADE.md`.

Recommended addons: public `/addons`, GM `/admin/addons`. Functions owns a bounded in-host public GitHub release refresh worker and the portal-only EF `RecommendedAddons` table. Apply its additive migration to the portal database after backup; retain runtime `ApplyMigrations=false`. Optional `Addons__Owner`, `Addons__BackgroundRefresh`, `Addons__GitHubToken` belong to Functions only; no third container/network or world restart. Instructions: included `docs/ADDONS.md`.
