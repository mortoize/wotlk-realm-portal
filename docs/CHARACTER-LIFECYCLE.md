# Character migration preparation and deleted-character discovery

This is the first portal implementation of the [Warmane migration plan](plan/WARMANE-MIGRATION.md) and [deleted-character recovery plan](plan/DELETED-CHARACTER-RECOVERY.md). It implements real source discovery, portal persistence and read-only recovery previews. **Native character creation and restore execution remain unavailable** until the source verification and native completion/concurrency acceptance gates pass. No character is created, restored, transferred or overwritten by these endpoints.

The later [full transfer completion plan](plan/WARMANE-FULL-TRANSFER.md) adds the selected applicant-side addon, full quest/achievement/pet/mount/inventory scope and GM review of publicly unverifiable packages. Its portal intake/review stage is now implemented in [Migration evidence](MIGRATION-EVIDENCE.md); the Exporter Addon and native importer remain deferred. This document describes the earlier discovery endpoints.

## Available screens

| Route | Access | Behavior |
| --- | --- | --- |
| `/account/migration` | Signed-in player | Discover an allowed Warmane source, inspect its fields, reload saved requests, cancel an unverified request |
| `/admin/migrations` | Realm-scoped GM | Enable discovery/previews, select source realms, account request allowance and maximum level; inspect paged requests |
| `/admin/characters/deleted` | Realm-scoped GM | Search retained soft deletions by realm, name/GUID and original account; sort/page and save a short-lived exact-GUID preview |

The **Enable Warmane previews** control enables discovery only. It never authorizes an unverified migration or enables a missing executor. New-character-only scope is fixed; existing destination characters cannot be selected. A source over the configured level limit is retained as evidence with an explicit blocker, never granted a different level. iLvl/item eligibility and other transfer-policy fields from the broader plan are not executable in this first phase.

Five locale catalogs and the existing three templates cover these screens. Player messages explain pending setup without exposing SQL/SOAP settings. Admin readiness names the missing verification/execution capability. Native mode never substitutes the Dummy source or sample deleted characters. Dummy mode uses explicitly synthetic, memory-only fixtures and also refuses execution; it demonstrates discovery, policy, cancellation and previews.

## Persistence and audit

EF migration `20261220103030_CharacterLifecycle` creates only these tables in the configured separate portal MySQL database:

- `portal_lifecycle_policies`: realm-scoped versioned discovery policy.
- `portal_migration_requests`: account/source identifiers, immutable canonical snapshot, state and timestamps, unique actor/request ID; indexed account/realm/status paging.
- `portal_restore_previews`: exact GUID, original owner/name/deletion time, blockers and expiry, bound to the requesting GM.

The original portal configuration row serializes own-database writers. Policy save replays the original result for the same actor/request/payload and rejects changed payload. Discovery replays its original request, checks account allowance again under the transaction and cannot create concurrent extra requests beyond the limit. Cancellation is naturally idempotent for the owned request. Another account cannot read or cancel it. Saved policy/discovery/cancellation writes enter the existing audit and operation journal, without claiming native fulfillment. Restore previews expire after five minutes and are bounded per actor.

Apply the additive migration with the existing controlled operator procedure; keep runtime `PortalData:ApplyMigrations=false`. Runtime portal credentials need CRUD on the new portal tables, not new game SQL write/DDL permissions. Back up the own database and existing configuration/keys before promotion. Old images can be restored while retaining the additive tables; do not drop tables to roll back images.

## Warmane adapter

Functions alone requests a fixed HTTPS Warmane Armory endpoint. It accepts a curated realm and bounded character name, not a URL, credentials, cookie, player file or arbitrary Lua. Requests have a 15-second timeout, a 256 KiB response limit, JSON depth 16, strict identity/level/class/race/gender validation and bounded equipment/profession arrays. Numeric strings are parsed explicitly; a profession skill of 436 remains 436 rather than silently becoming 450.

The shared adapter serializes source discovery, bounds waiting, caches at most 100 snapshots for two minutes and spaces uncached requests. HTTP 429/403 observes provider retry information with a minimum five-minute backoff. HTTP 200 JSON error objects, HTML and invalid schemas are rejected with backoff rather than becoming empty characters. Discovery caches are not ownership proofs. Public equipment IDs, summary talent totals or a player upload do not unlock any native effect.

## Deleted-character SQL boundary

The game connection performs SELECTs only against configured character/auth schemas. It selects rows with deleteDate set, joins only the original account's ID/name and returns at most 25 rows per page. Name/account matching is case-insensitive; wildcard characters are literal. Sort expressions and schemas are allowlisted. Exact preview lookup uses a numeric GUID and does not fall back to a partial-name restore command.

No restore SOAP, purge, direct character UPDATE, server configuration edit or restart occurs. A retained deletion is not a full historical rollback: Guild/Arena team membership may already have been removed by the core. Hard-deleted rows cannot appear in the grid. The Monster retention observation and proposed separately authorized configuration task are recorded in the recovery plan.

The implementation rechecked the actual running world: core `e1796dbe3d5f96352bd148c326772e1d3d6ebfd4`, native release `2026.12.20-Mortoize-RC1`. Its character command source matches the previously inspected handler byte-for-byte; the recovery plan records the pin correction and evidence. Portal execution remains gated on demonstrated semantics, rather than assuming an old checkout is the deployed server.

## HTTP contract

Actual routes are under `/api/v1/`; the earlier plans' route names remain proposals. All calls use the existing internal service key and validated WotLK session. A security-only session must complete TOTP enrollment before accessing these routes.

| Method | Path | Purpose |
| --- | --- | --- |
| GET | `lifecycle/options?realm=...` | Safe discovery policy and readiness |
| GET | `lifecycle/requests?realm=...` | Own server-paged requests |
| POST | `lifecycle/drafts` | Idempotent source discovery and immutable snapshot |
| POST | `lifecycle/actions` | Owned request cancellation only |
| POST | `admin/lifecycle/policy` | Versioned realm-scoped policy update |
| GET | `admin/lifecycle/requests?realm=...` | GM-scoped request grid |
| GET | `admin/lifecycle/deleted?realm=...` | Bounded retained-deletion query |
| POST | `admin/lifecycle/restore-preview` | Expiring exact-GUID preview |

There is deliberately no restore/create/submit grant endpoint in this phase. A fabricated action is rejected and cannot enqueue a native mutation. Future source verifiers, source-claim uniqueness, native jobs/receipts and automatic execution must be added against proved contracts in the separate implementation phases; do not enable them with an unchecked boolean or a generic SOAP success response.

## Verify locally

Use the isolated Dummy pair and guarded MySQL setup from [Development](DEVELOPMENT.md); never substitute Monster or game database credentials. The lifecycle tests cover policy revisions, replay, account separation, quota races, persisted reopen, literal/case-insensitive SQL filters and execution rejection. HTTP/browser checks include discovery, item links, reload/cancel, GM search/preview, service outage and retry after a response is lost after the write.

```sh
dotnet test tests/RealmPortal.Native.Tests/RealmPortal.Native.Tests.csproj -c Release --filter "FullyQualifiedName~CharacterLifecycle|FullyQualifiedName~DeletedCharacterSqlTests"
BASE_URL=http://127.0.0.1:17810 FUNCTIONS_URL=http://127.0.0.1:17811/api/v1 npm test -- tests/api/lifecycle.spec.mjs tests/ui/lifecycle.spec.mjs tests/ui/lifecycle-faults.spec.mjs
```

The UI tests exercise all five languages and three templates at desktop/mobile sizes. A successful synthetic preview does not accept a live ownership verifier, native creation, native restore, or a retention configuration change. Monster currently has no retained deletion to demonstrate; changing that server policy belongs to its separate server task.

## Candidate evidence

The local Release build has zero warnings/errors. The initial complete .NET run passed 784 tests with none skipped; a subsequent 12-test lifecycle/SQL persistence run passed after the final backend corrections. The complete HTTP/browser run passed 118 tests. After the readiness layout changes, 14 focused checks passed, followed by all six lifecycle checks on the final UI. All nine security checks passed. Five catalogs have 1,985 matching keys and pass the 95-term WoW glossary check. CI must verify the exact committed candidate before promotion.

Impeccable reviewed 30 refreshed desktop/mobile captures. Its one mechanical radius finding was corrected to the existing documented scale. The fresh full review requested an initial player readiness notice and a visible GM disclosure affordance; the scoped post-fix Verdict Pass returned `ship` for those two fixes. The existing DESIGN.md and sidecar remain unchanged, with no new shipping raster. This is not acceptance of native ownership verification or character mutation. The generic empty-name click probe remains deliberately disabled; valid input and successful discovery are separately exercised through the real Functions HTTP boundary.
