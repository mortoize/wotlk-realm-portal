# RealmPortal Functions image

Warmane package intake/review uses the additive own-schema `MigrationEvidenceReview` EF migration (two tables), existing `Native.SecretsKey` at-rest protection, pinned jose-jwt and request-scoped authorization. No additional worker or native mutation. Preserve database/key backups; runtime migrations remain off. See included `docs/MIGRATION-EVIDENCE.md`.

Character lifecycle preparation adds the portal-only `CharacterLifecycle` EF migration: versioned discovery policies, immutable source requests and expiring restore previews. Functions reads Warmane through a bounded fixed-host adapter and retained deletions through SELECT-only game queries. Source verification, native creation and restore execution remain gated. See the included `docs/CHARACTER-LIFECYCLE.md`.

The private Azure Functions isolated host, self-hosted without Azure. It owns WotLK SQL/SOAP access, separate portal EF/MySQL persistence, native authentication, service receipts and the mail outbox worker. There is no Service Bus or third permanent portal worker.

- Work directory /home/site/wwwroot; internal HTTP port 8080; UID/GID 10001.
- BackendServiceKey must match Web Backend__ServiceKey and must not reach browsers.
- Portal__Mode=Dummy is explicitly synthetic/in-memory. Portal__Mode=Native uses existing WotLK accounts and the configured realm adapters.
- PortalData__Provider=MySql and a separate PortalData__ConnectionString are required for normal Native persistence. Native.ConnectionString is a different, limited WotLK SQL identity.
- Persist Security__StatePath (default example /home/site/portal-security), owner 10001, private directory 0700/key files 0600. Losing security.key loses access to encrypted portal security/installation data.
- Native.SecretsKey and an existing Native.TotpMasterSecret must be preserved; do not generate replacements for an existing installation.
- GET /api/v1/health is liveness. Other API calls require the internal service key, with a verified native session for protected operations. Do not publish this port to the Internet.

Maintenance inside a running container:

```sh
dotnet RealmPortal.Functions.dll --setup-token
dotnet RealmPortal.Functions.dll --migrate-portal
dotnet RealmPortal.Functions.dll --inspect-store-catalog 1
```

Setup-token output is a private local operator secret. Migration uses this process's portal connection; use a migration identity or pre-generated EF SQL for DDL. --recover-admin ACCOUNT resets that account's factor and is an explicit operator recovery action, not a routine startup step.

See docs/SECURITY-SETUP.md, docs/PORTAL-DATA.md, docs/CONFIGURATION.md and docs/OPERATIONS.md in this directory. OCI labels record source/version/license; image documentation contains no live secrets or game media.

Native Store requires matching DBC/source read permissions and portal migrations through ConfigurableStoreRulesAndSets (nine migrations,21 tables), including Map.dbc for source types. The operator-only --refresh-store-catalog REALM EXPECTED_REVISION command refreshes the portal projection and preserves its activation state. Rules and item sets are stored separately from native game data. Its catalog stays inactive until configured and explicitly enabled. Ordered rules automatically determine eligibility and deterministic prices; unusable price references fall back to the required base price. Both catalog APIs exclude disallowed, unknown-source and unpriced index entries. Delivery uses existing SOAP and verifies persisted mail; uncertain delivery is not resent. See docs/STORE.md.


## Profession API1 and source freshness (0.4.0-RC1 candidate)

The existing two portal services support the deployed profession module without native code/image/schema changes. [Native contract, activation and limits](../docs/PROFESSION-EXECUTOR-CONTRACT.md). Player boost targets450/450, trainer/all and native specializations; recipes-all requires existing450/450. Online requests apply on next human login. Explicit admin profession policy opt-in is required; upgrades preserve prices and do not silently enable sales. Admin character operations are uncharged.

Apply reviewed portal-only migrations `20261216085231_NativeProfessionServices` and `20261216090642_StoreSourceFreshness` after backing up the own database/keys. They add policy/receipt context, cancellation/worker lease and source-fingerprint fields; no native tables. Normal runtime keeps `PortalData:ApplyMigrations=false`. Existing own-DB CRUD and native world SELECT grants suffice (including `world.updates`); no profession fulfillment SQL writes.

Two bounded workers live inside Functions: native receipt reconciliation (never redispatch) and Store source refresh. Store source fingerprints cover sorted world update names/hashes, Spell/ItemExtendedCost/AreaTable/Map DBC bytes and importer version. After a native data change, an existing indexed catalog becomes nonpurchasable while rebuilt; activation, rules, overrides and set definitions survive. Item and set dispatch recheck source freshness. Initial catalog creation still uses the admin refresh. Missing source access fails closed. Keep matching read-only DBC media mounted; never mount the Docker socket.

Upgrade only the Web and Functions images on the existing stack/network; no third service, Service Bus or worldserver restart is required. Keep database/key volumes and native image locks. Unknown receipts retain holds; no_changes releases without debit; only committed completion debits. Dummy mode remains synthetic.


## 0.4.0-RC2 compatibility fix

Current character spell reads use guid/spell/specMask. The admin journal has bounded, authorized current identity resolution and server-side actor/character/current-owner filters before paging. No migration or additional native write permission; update the same two portal services. See [operation log](../docs/OPERATION-LOG.md) and [Store](../docs/STORE.md).

## Reference pricing candidate0.5.0-RC2

Functions owns exact reference-iLvl/Heroic calculation, read-only bounded before/after preview and revision-checked bulk pricing. Source adapter v2 resolves verified ToC scripts and ICC transport context; table-specific native readers need SELECT on world.instance_template. No native code/schema/data migration or portal EF migration. See docs/STORE.md and docs/STORE-REFERENCE-PRICING-VERIFICATION.md.

Trade adds portal-owned EF escrow/operation/policy tables and an in-host reconciliation worker. Apply the portal migration through the normal migration step. SHARD holds share the existing service-order/wallet tables. Native Trade mutation remains disabled until its session/save/cache and exact-asset adapter is verified; category switches do not bypass that gate. Dummy Trade is explicitly synthetic and process-local. See the included `docs/TRADE.md` and `docs/TRADE-VERIFICATION.md`.

Recommended addons: public `/addons`, GM `/admin/addons`. Functions owns a bounded in-host public GitHub release refresh worker and the portal-only EF `RecommendedAddons` table. Apply its additive migration to the portal database after backup; retain runtime `ApplyMigrations=false`. Optional `Addons__Owner`, `Addons__BackgroundRefresh`, `Addons__GitHubToken` belong to Functions only; no third container/network or world restart. Instructions: included `docs/ADDONS.md`.
