# Admin recovery of deleted characters

Status: read-only analysis and proposed portal design, 2026-12-20. No restore/purge command, SQL update, server configuration change or server restart was performed. No recovery UI/API or EF migration is implemented by this document. Server/core/module changes remain outside this session.

## Scope and current installation

The first implemented read-only listing/preview phase is documented in [Character lifecycle](../CHARACTER-LIFECYCLE.md). Restore execution and retention changes remain subject to the gates below.

Add a realm-scoped GM recovery view for **soft-deleted characters still retained by the core**. It restores the same GUID to its original account by default. It does not import a backup, reconstruct a purged character, undo a Trade settlement or create a copy. Existing portal/WotLK account identity and GM authorization remain authoritative. Reasons are optional; audit is mandatory. The admin operation has no SHARD charge.

The initial source assessment used the local core snapshot `57cb2dc51d0b7575d939ad42a2439838714bf415`. The following configuration/SQL observations were read from Monster on 2026-12-20 at 08:58Z; the live-image pin was subsequently verified as described below:

| Observation | Result |
| --- | --- |
| Active world container | `ac-worldserver_realm_0`; the other two world containers were created, not running |
| Active container worldserver.conf | `CharDelete.Method=0`, `CharDelete.MinLevel=0`, `CharDelete.KeepDays=30` |
| Other relevant file values | `CharactersPerRealm=10`, `HeroicCharactersPerRealm=1`, `AllowTwoSide.Accounts=1` |
| Retained rows with deleteDate set |0 in each of the3 configured character databases |
| Executed mutations | None |

These are observed configuration-file values and SQL aggregates, not a runtime configuration reload test. Confirm the effective loaded values and any environment overrides before activation. In the inspected core, method 0 means permanent removal; KeepDays alone does not retain those characters. Consequently there is currently no recoverable live row to test, and enabling only the portal view would not make old hard deletions recoverable.

No CharDelete environment override was present on the inspected running container. The nine native containers, network addresses, native/private configuration files and thirteen portal migrations were rechecked unchanged after the read-only planning probes.

During implementation, a fresh OCI/source-lock check established the running world as `2026.12.20-Mortoize-RC1`, core `e1796dbe3d5f96352bd148c326772e1d3d6ebfd4`, started at07:52:09Z on2026-12-20. The [current cs_character.cpp](https://github.com/mortoize/azerothcore-wotlk/blob/e1796dbe3d5f96352bd148c326772e1d3d6ebfd4/src/server/scripts/Commands/cs_character.cpp) is byte-identical to the inspected snapshot (SHA256 `ba08c20bad8fcd122f5d3f325c4bbc3b4ffab8078a3efda85d54517bb273b1d5`). Thus the handler findings and completion gates below still apply. The deployed [mod-character-services](https://github.com/mortoize/mod-character-services/tree/f97f660f979c661cc505b068696a655356eeb2a7) provides NPC name/appearance/race/faction purchase flows, not a documented migration/restore receipt API. No native image or source was changed by this recheck. The live pin supersedes the earlier unverified association of the local17December snapshot with the running image.

For future retention, the proposed operator configuration is **Method1, MinLevel0, KeepDays30**. The admin may choose a different retention period. KeepDays 0 disables automatic purge of retained characters; it does not mean immediate deletion. Low-level characters below a nonzero MinLevel are permanently removed. Retention and its rollout belong to a separately authorized server/configuration task; the portal can show readiness and instructions but must not silently edit worldserver.conf. Existing backups remain necessary.

## Verified native behavior

The following links pin the exact inspected source, rather than assuming generic AzerothCore behavior:

- [Deletion modes and cleanup](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/game/Entities/Player/Player.cpp#L4018): soft unlink preserves the character row with original account/name and a deletion timestamp, then clears active name/account. Guild membership, Arena teams, group, petitions and an open ticket are handled before the delete-mode switch. Recovery cannot promise their automatic restoration.
- [Retention configuration](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/apps/worldserver/worldserver.conf.dist#L1964): Method 0/1, MinLevel and KeepDays semantics. [Expiry cleanup](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/game/Entities/Player/Player.cpp#L4383) permanently deletes retained rows older than the configured horizon.
- [Deleted-character command family](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/scripts/Commands/cs_character.cpp#L50): list/restore and destructive delete/purge are console-enabled with their own permissions. The portal exposes only list/preview/restore, never delete/purge or arbitrary SOAP commands.
- [Selection](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/scripts/Commands/cs_character.cpp#L113): a numeric needle selects exact GUID; a name can match multiple retained characters. The portal always dispatches a validated numeric GUID, never an empty needle, partial name or wildcard.
- [Restore helper](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/scripts/Commands/cs_character.cpp#L216): it checks account existence, capacity and cached name collision, schedules the character UPDATE and adds a CharacterCache entry. It can skip a target and return void.
- [Restore handler](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/scripts/Commands/cs_character.cpp#L634): it prints a restore heading/list before executing; its successful return does not prove a restore. An optional target account is used only when a new-name argument is supplied.
- [SQL statements](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/database/Database/Implementation/CharacterDatabase.cpp#L375): the restore UPDATE requires deleteDate not null and an exact GUID, but has no expected-deletion-timestamp/account predicate or durable request ID. It runs on an asynchronous connection.
- [Asynchronous execution](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/database/Database/DatabaseWorkerPool.cpp#L534): Execute enqueues work. A separate synchronous query is not proof that the preceding queued UPDATE has finished.

The restore helper has no explicit UpdateRealmCharCount call in this pinned path; the deletion path does. Account-count/cache consistency therefore requires an acceptance test, not an assumption that all side effects follow from the SOAP response. No native defect is being fixed here.

## Portal query and eligibility

Use Functions' existing read-only game SQL connection, per-realm configured schema allowlist and parameterized predicates. Query only `characters WHERE deleteDate IS NOT NULL`. Read GUID, deleteInfos_Name, deleteInfos_Account, deleteDate, level/Class/race/gender and the minimum fields needed for blockers. Do not fetch full equipment, bags, mail or credentials for the grid. Resolve original account name separately in the auth schema without treating a missing account as account0 ownership.

Use server-side page size 25/50 with a stable deleteDate/GUID sort and bounded filters in grid headers: realm, deleted name/GUID, original account name/ID, Class, level and deletion date. Name/account search is case-insensitive; literal wildcard characters are escaped. No all-realm thousand-character dropdown or unbounded client-side array. A realm must be selected for preview/restore. Show bot targets explicitly; inherit admin visibility controls, not public Armory projection rules. Soft-deleted characters stay excluded from every public/player Armory route regardless of the bot setting.

An eligibility preview is server-stored and short-lived, proposed 5 minutes, and binds realm + GUID + **deletion epoch** (deleteDate plus original owner/name and row fingerprint), target account/name, actor scope and relevant settings. A later delete of the same GUID is a different target version.

Here deletion epoch is an observed preimage, not an existing monotonic native generation. deleteDate has second resolution; a matching timestamp/fingerprint alone cannot distinguish every rapid restore/delete cycle or fence an asynchronous write. Strict generation/receipt guarantees require proven native coordination; the portal must not invent a reliable revision from those fields.

Required blockers/rechecks:

- The exact retained row still exists and matches the preview; it is not already active, expired/purged or changed by another admin.
- The actor is still an authorized GM for this realm and has satisfied the configured admin TOTP/step-up policy.
- The destination account exists, is eligible and has capacity under realm/account/Class restrictions. A disabled or missing destination is not silently replaced by the current GM account.
- Name satisfies actual native normalization/length/character/reserved-name rules and is available. The restore helper does not validate every naming rule itself; portal validation alone cannot reserve a racing name.
- Current account/login/creation state and conflicting character jobs permit the effect. Do not equate an offline SQL bit or a 5-second UI poll with an atomic native admission lease.
- No conflicting recovery, transfer, escrow, FF or other native job holds this GUID/account. A Trade-custody character is not an ordinary retained deletion and cannot be recovered around settlement rules.
- Retention purge is not concurrently consuming the row. The UI can show an estimated purge horizon, but it does not promise a scheduled exact deletion instant or acquire a hold by displaying the preview.

The UI disables Restore when eligibility is false or unknown and displays the reason beside it. Optional reason text must not affect enablement. Functions validates again at submission/dispatch; browser button state is not authorization.

## Restore command adapter

The initial scope restores to the original account, optionally with a new valid name. Advanced restore to another account is separately configurable, default off, explicit in the preview and restricted to a suitably scoped GM. It must not bypass normal transfer/capacity/faction/banned-account rules.

Candidate existing SOAP forms, pending isolated native acceptance:

```text
character deleted restore <numericGUID>
character deleted restore <numericGUID> <validatedNewName>
character deleted restore <numericGUID> <validatedNewName> <canonicalAccountToken>
```

The third form requires the name argument even when the name is unchanged. AccountIdentifier first tries an account **name**, then a numeric ID; a numeric token can therefore resolve to an account whose name is that number. Resolve and validate the canonical single-token account name from trusted auth data, and verify its expected ID; do not concatenate a player-supplied token or assume a numeric ID is unambiguous. Unsupported names/identifiers are blocked rather than shell-escaped into an arbitrary command. No command text is accepted through the HTTP API.

Before sending SOAP, persist the exact intent, original row version, destination and operation ID in the portal database. Only one active portal operation is allowed for realm/GUID/deletion epoch. Repeating the same actor/request ID returns the same operation; altered payload is a conflict. Durable leases/reconciliation handle concurrent Functions instances and restarts. Do not hold a long game DB transaction across an HTTP/SOAP call.

After dispatch, a 2xx/header message becomes **accepted/reconciling**, not completed. Read back the exact GUID with bounded polling until:

| Observed state | Portal outcome |
| --- | --- |
| Expected account/name; deleteDate and both deleteInfos fields cleared | Database effect observed; complete only when required native/cache/count acceptance is met |
| Definitive native no-effect refusal and unchanged deletion version | Rejected, with the exact actionable blocker |
| Timeout, row disappeared, unknown cache/count state or changed deletion epoch | Uncertain/reconciling incident; retain the intent, no blind resend |
| Wrong owner/name or mixed side effects | Incident requiring GM investigation; no automatic transfer/delete compensation |

SQL readback can prove the row transition, not that no late queued write will execute or that every in-memory index/account count is correct. Text parsing may explain a known refusal but cannot certify success or absence of effect. Following a restart or timeout, reconcile before offering another restore. A recently restored and then deleted character must not match an old operation.

### Existing SOAP versus a native extension

A new recovery module is **not assumed necessary merely because the feature is missing in the portal**. Existing selected-GUID SOAP is the first execution candidate. Test its real capacity/name/purge races, async completion, CharacterCache and realm count behavior with a disposable soft-deleted character. Expose a narrower original-account restore only if those guarantees can be met by existing native coordination.

The inspected handler has no deletion-epoch fence, capacity/name reservation, durable effect receipt or conditional cancel. A portal-only lock cannot stop direct GM commands, the game client or purge. If the required concurrency/failure tests fail, or no existing admission/completion primitive can establish those guarantees, request a **small separate-session native adapter**. Proposed operations are capabilities, preview, restore, status and cancel-if-not-started. Restore binds exact GUID/deletion epoch/original and destination account/name and returns a durable receipt after SQL/cache/count completion. Its native creation/login/purge coordination must fence the affected scope, without a routine realm restart.

Until that capability is proven, the UI may implement listing/readiness/preview but must not label a stock accepted response “restored” or enable unsafe automatic execution. No direct SQL clearing of deleteInfos fields, raw pdump upload or hidden maintenance restart is an alternative. The [Trade native plan](NATIVE-TRADE-MODULE.md) may supply shared admission/receipt foundations; recovery does not require the player market to be enabled.

## UI and typed API plan

Proposed admin-only route: `/admin/characters/deleted`, linked from Character management. Reuse the Admin shell, heading, realm selector, paged grid and existing character-name conventions. This is an application-screen extension in the existing Dalaran/Icecrown/Chronicle themes, not a landing page redesign.

```text
DeletedCharactersPage (owns realm/query/page, selection and preview)
  DeletedCharacterReadiness
  DeletedCharacterGrid
  DeletedCharacterPreview
  RestoreCharacterConfirmation
  RestoreOperationStatus
```

The readiness strip says whether retention is known/enabled, whether SOAP is available and whether completion guarantees are accepted. An empty grid distinguishes no retained characters from unavailable realm, missing SQL privilege or disabled retention. Explain that existing hard deletions need a backup workflow. Do not populate dummy rows in native mode.

Selecting a row shows GUID, deletion time, original account, destination name/account, capacity/name blockers and a brief note about Guild/Arena team membership. Default destination is visible and fixed to the original account. A name conflict reveals the name field; advanced account reassignment requires its explicit admin setting and separate confirmation. One primary Restore action starts progress immediately; no separate quote button, mandatory reason or optimistic success. Unknown effects remain visible after refresh, with a reconciliation action rather than another grant button.

Page owns typed state/fetch/cancellation; focused child components receive parameters and emit events. Reuse existing render mode and selectors; target roughly 40–140 lines per focused component. Five locale catalogs carry instructions/status; Class/race and game names remain English. Check keyboard navigation/focus, aria-live submission feedback, mobile grid overflow and the full header/sidebar/footer shell at 390/1440 widths in all three templates using Impeccable when implemented.

Proposed Functions endpoints, relative to the existing API prefix:

| Route | Authorization and behavior |
| --- | --- |
| `GET /admin/characters/deleted` | Current realm-scoped GM, bounded query/page/sort, safe grid DTO |
| `POST /admin/characters/deleted/{realm}/{guid}/preview` | Fresh exact row and destination; issue immutable expiring preview |
| `POST /admin/characters/deleted/restore` | Preview ID/revision + request ID + optional reason; reauthorize and persist before dispatch |
| `GET /admin/character-restores/{id}` | Same realm authorization; durable safe status/receipt projection |
| `POST /admin/character-restores/{id}/reconcile` | Observe existing operation, no second mutation |

No player/public routes expose deleted rows or recovery control. Reuse service-key/session/CSRF boundaries. Source realm, account and command are never trusted from an arbitrary client payload.

## Storage, audit and rollout

Proposed portal EF records are RecoveryPolicy (realm, enabled/readiness acceptance/revision), RecoveryPreview (expiry and immutable exact target) and RecoveryOperation (actor/request key, realm/GUID/deletion epoch, original/target account/name, state, dispatch/receipt and reconciliation). Use indexed realm/GUID/account/date/status fields; reuse a suitable durable jobs/outbox abstraction instead of adding duplicate dispatch engines. Native character tables remain owned by AzerothCore, not EF.

Extend the existing operation journal with immutable original and resulting account IDs, GUID/realm, deleted name, deletion epoch, target name, actor, optional reason, request/preview/native operation IDs and definitive or uncertain outcome. Resolve display names without replacing the stored IDs. Filters must work after a rename, deletion or account removal, when ordinary current-character lookups cannot resolve the old owner. This is important because a soft-deleted row has active account0. Avoid raw SOAP payloads and private account data in public/player projections.

Implementation order:

1. Read-only DAL/grid/readiness with mocked and real retained-row fixtures; no live deletion required for ordinary UI tests.
2. Isolated native acceptance under a separately authorized soft-delete configuration, with backup and disposable test accounts. Confirm exact loaded retention settings and source revision.
3. Implement the proven SOAP adapter and durable intent/readback flow, or hand off the missing fence/receipt primitive to the separate server session if necessary.
4. Add localized UI, audit/filtering, restart/cancellation/reconciliation checks, Impeccable rendered review and explicit realm activation.

Acceptance includes original-account restore; rename conflict; missing/full/banned account; Class/faction rules; optional reason; wrong GM realm; stale preview; restored-then-deleted same GUID; simultaneous restore/name/client creation; purge versus restore; world restart/queued write failure; lost SOAP response; native cache lookup; account realm count and real character-list/login; preserved retained inventory versus nonrestored Guild/Arena metadata; audit search after owner/name changes; and no exposure in public Armory. Repeated requests must not create another effect. Final status must be accurate even when the stock command returns true after a skipped target.

No additional product decision is required to continue planning. Two activation dependencies remain explicit: retained characters must actually exist under an authorized soft-delete policy, and the chosen execution path must pass native completion/concurrency acceptance. Permanently deleted characters can only enter a separate, controlled backup-restore procedure; this portal feature never promises to recover absent data.
