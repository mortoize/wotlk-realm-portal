# Operations, upgrades and recovery

Use the [installation HOWTO](INSTALLATION.md) for initial setup and [configuration reference](CONFIGURATION.md) for keys/paths. The portal has two services; maintenance does not require restarting a native world, auth server or MySQL.

## Health and diagnostics

| Check | Meaning |
| --- | --- |
| Web `/health` | Web process responds |
| Functions `/api/v1/health` | Functions host/worker responds |
| Web `/health/ready` | Backend status is available; native mode performs its actual SQL/status queries |
| `/status` | Realm status; a parked realm is not started automatically |
| `/admin/operations` | Persisted audited portal/admin operations, with filters and server-side pages |
| `/admin/mail/log` | Mail outbox result: queued, accepted, failed or uncertain; provider acceptance is not final delivery |

Check only the portal containers' logs when diagnosing the portal. Avoid dumping private JSON, resolved environment or token-bearing URLs into reports. Preserve the request/operation ID and safe error message. WebSockets must pass through the proxy for interactive pages; if a page appears only after reload, check browser errors and proxy/circuit logs as well as readiness.

## Backups

Create an access-controlled backup before migration/deployment. Retain:

- The separate portal MySQL database, including EF history, audit, security, quotes, orders and wallet ledger.
- The Functions security directory (`security.key`, `installation.enc`, `setup.token`) with original permissions.
- Web Data Protection keys and the private startup configuration.
- `Native.SecretsKey`, the existing native TOTP master key, and a coordinated native auth backup when an operation may change account credentials/factors.
- Current immutable image references, Compose/overlay and the network/container inventory. Back up appearance media separately or preserve a reproducible manifest.

Use the existing host's authenticated MySQL backup procedure; do not put SQL passwords in committed shell commands. A backup should be readable only to its operator and verified before depending on it. Restoring SQL without its matching encryption keys is insufficient. Do not initialize a new empty key directory over existing encrypted state.

## Upgrade sequence

1. Select the matching Release source/version and **both** image digests. Read the changelog and migration diff. Record the current digests and backup location.
2. Quietly validate the combined Compose model (`docker compose ... config --quiet`), then pull only the two portal services.
3. If the release adds a migration, apply it **only to the portal database** with the reviewed migration identity. Keep normal runtime `ApplyMigrations=false` when it lacks DDL. See the one-off image command in [installation](INSTALLATION.md).
4. Update the portal image env file and replace only those two services. For an existing stack, retain its original project name/files/network:

   ```sh
   docker compose --project-name YOUR_PROJECT --env-file .env --env-file portal.images.env \
     -f YOUR_EXISTING_COMPOSE.yaml -f compose.portal.yaml \
     up -d --no-deps --wait portal-functions portal-web
   ```

5. Check health/readiness, welcome, public Armory, signed-in layout and admin authorization. Confirm the native container IDs/start times, config hashes, keys, mail/profiles, audit and data remain as expected. Test actual game/service/provider behavior only with an explicitly chosen test account/action.

The published 0.6.0-RC1 has fifteen EF migrations through `20261220125515_MigrationEvidenceReview`. The account-movement development candidate adds only `20261220163104_AccountMovementConsents`, for sixteen migrations and thirty-one own tables plus EF history; see the complete [portal migration inventory](PORTAL-DATA.md#aktuális-migrációk). Their identifiers and code are in `src/RealmPortal.Native/Persistence/Migrations`. Preserve private keys, evidence and source claims; see [encrypted intake/review](MIGRATION-EVIDENCE.md) and [account movements](ACCOUNT-MOVEMENTS.md). Keep native execution disabled until its separate gates pass. Portal migrations must not be confused with native importer or Trade-module migrations.

Functions restart ends its in-memory authentication sessions. Users sign in again; their accounts, factors, profiles, mail and business data remain persisted. Keep the restart's scope limited to these two portal services.

## Rollback

Keep the previous image manifest and backups. For an image-only change compatible with the database, put the previous two immutable digests back and use the same targeted `up --no-deps` command. Confirm readiness and preserved state. A schema-changing rollback requires reviewing compatibility first; blindly running EF downgrade commands or restoring an older DB can lose newer audit/orders/security changes. Use a coordinated restore/maintenance procedure if database restoration is necessary.

Do not delete volumes or rerun fresh-environment bootstrap/importer scripts to fix an existing portal. A missing key, invalid native TOTP key or unavailable SQL is an operator problem; it must not activate a dummy fallback or bypass a factor.

## Troubleshooting

| Symptom | Check/action |
| --- | --- |
| Setup incomplete / readiness unavailable | Exact private config, SQL rights, native realm mappings and EF migration history; use `/setup` with a local owner token |
| Admin cannot perform a character action | Current GM realm scope, actual online/offline state, capability, configured action and quote expiry; an admin reason is optional |
| Stats missing for one character | Enable native stat saving in that server's maintenance process, then real login/logout/save; no backfill or invented stats |
| Talent/achievement metadata incomplete | Matching read-only `Native.DbcRoot`; the appearance pack is not the native metadata directory |
| Character icon/model unavailable | Optional read-only Web media pack/profile and manifest, supported WebGL, missing files; textual gear remains usable |
| Mail test appears uncertain | Read `/admin/mail/log`; do not repeatedly resend an unknown outcome |
| Existing account has no email | Add/verify one from Account security using the shared password and existing TOTP if enabled |
| Email/reset link fails | Check public origin, original fragment token, expiry and Functions readiness; never paste the token into public logs |
| Login expires after container replacement | Expected Functions token lifetime boundary; otherwise compare Sessions settings in both services and retained Web keys |
| Module access no longer offered | It is already owned in this realm, or native status/capability cannot currently be verified |

## Limitations

- Native Trade, gold exchange/account merge/character transfer commerce are not connected. Profession/recipes use the existing API1 module with explicit admin opt-in; see the [implemented contract](PROFESSION-EXECUTOR-CONTRACT.md).
- Daily reward amount, timezone and claim policy are configurable; native automatic world-entry detection/reward processing is not complete. A portal login does not earn SHARD.
- Dummy data/payment results are synthetic and reset with the Dummy backend. No live PayPal/Stripe purchase is asserted by automated tests; an operator must configure and verify the chosen provider/environment before enabling it.
- Saved Armory Stats are the latest native saved snapshot, not live inspect. Rich talent/achievement names require matching DBC. No client data is distributed in the portal images/source.
- Admin TOTP enforcement is a portal rule. An existing native GM without a factor is not blocked by a newly invented core login rule; shared-factor protection applies after enrollment. Game/portal OTP replay tracking is not shared.
- Authenticated Functions sessions are in memory. SQL/security/business state is durable; the mail security aggregate is intended for a small family/test server, not high-volume mail processing.
- The fresh full-stack example is configuration-validated against the published native image contracts. This portal release does not claim a new full-stack native client playtest, a real mail-provider delivery test or a paid service transaction on Monster.

See [development verification](DEVELOPMENT.md) for isolated checks and the Release for the exact tested source and deployed image manifest.

Store starts inactive and needs reviewed source import/pricing; ambiguous native mail delivery requires manual settlement. Read [Store operations and exact read permissions](STORE.md).


## Profession API1 and source freshness (0.4.0-RC1 candidate)

The existing two portal services support the deployed profession module without native code/image/schema changes. [Native contract, activation and limits](PROFESSION-EXECUTOR-CONTRACT.md). Player boost targets450/450, trainer/all and native specializations; recipes-all requires existing450/450. Online requests apply on next human login. Explicit admin profession policy opt-in is required; upgrades preserve prices and do not silently enable sales. Admin character operations are uncharged.

Apply reviewed portal-only migrations `20261216085231_NativeProfessionServices` and `20261216090642_StoreSourceFreshness` after backing up the own database/keys. They add policy/receipt context, cancellation/worker lease and source-fingerprint fields; no native tables. Normal runtime keeps `PortalData:ApplyMigrations=false`. Existing own-DB CRUD and native world SELECT grants suffice (including `world.updates`); no profession fulfillment SQL writes.

Two bounded workers live inside Functions: native receipt reconciliation (never redispatch) and Store source refresh. Store source fingerprints cover sorted world update names/hashes, Spell/ItemExtendedCost/AreaTable/Map DBC bytes and importer version. After a native data change, an existing indexed catalog becomes nonpurchasable while rebuilt; activation, rules, overrides and set definitions survive. Item and set dispatch recheck source freshness. Initial catalog creation still uses the admin refresh. Missing source access fails closed. Keep matching read-only DBC media mounted; never mount the Docker socket.

Upgrade only the Web and Functions images on the existing stack/network; no third service, Service Bus or worldserver restart is required. Keep database/key volumes and native image locks. Unknown receipts retain holds; no_changes releases without debit; only committed completion debits. Dummy mode remains synthetic.

For table-specific native reader grants, add only `GRANT SELECT ON <world-db>.updates TO <portal-reader>` and, for source adapter v2, `GRANT SELECT ON <world-db>.instance_template TO <portal-reader>` using the existing host-bound identity. Schema-wide world SELECT already covers it. This is a read permission, not a native schema/data migration.
