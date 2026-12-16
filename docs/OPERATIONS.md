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

The nine current EF migrations are `InitialPortalData`, `CharacterPoliciesPayments`, `AccountSecurityAndMail`, `ConfigurableDailyReward`, `AccountProfiles`, `PlayerServiceOrders`, `WelcomePage`, `NativeStoreCatalog` and `ConfigurableStoreRulesAndSets`. Their identifiers and code are in `src/RealmPortal.Native/Persistence/Migrations`. The initial schema and later add-only columns/tables must not be confused with native importer migrations.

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

- Native Trade, gold exchange/account merge/character transfer commerce and profession/recipe bundle fulfillment are not connected. The profession executor is explicitly deferred to the separate native-module project; [handoff](PROFESSION-EXECUTOR-CONTRACT.md) is a proposal, not an installed command.
- Daily reward amount, timezone and claim policy are configurable; native automatic world-entry detection/reward processing is not complete. A portal login does not earn SHARD.
- Dummy data/payment results are synthetic and reset with the Dummy backend. No live PayPal/Stripe purchase is asserted by automated tests; an operator must configure and verify the chosen provider/environment before enabling it.
- Saved Armory Stats are the latest native saved snapshot, not live inspect. Rich talent/achievement names require matching DBC. No client data is distributed in the portal images/source.
- Admin TOTP enforcement is a portal rule. An existing native GM without a factor is not blocked by a newly invented core login rule; shared-factor protection applies after enrollment. Game/portal OTP replay tracking is not shared.
- Authenticated Functions sessions are in memory. SQL/security/business state is durable; the mail security aggregate is intended for a small family/test server, not high-volume mail processing.
- The fresh full-stack example is configuration-validated against the published native image contracts. This portal release does not claim a new full-stack native client playtest, a real mail-provider delivery test or a paid service transaction on Monster.

See [development verification](DEVELOPMENT.md) for isolated checks and the Release for the exact tested source and deployed image manifest.

Store starts inactive and needs reviewed source import/pricing; ambiguous native mail delivery requires manual settlement. Read [Store operations and exact read permissions](STORE.md).
