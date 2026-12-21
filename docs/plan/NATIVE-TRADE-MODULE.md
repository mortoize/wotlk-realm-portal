> **Historical assessment — superseded for native integration.** The module now exists. Follow [published Trade API1](../TRADE-NATIVE-API.md); the portal consumer is still inactive. Commands and missing-capability claims below describe the earlier source baseline, not the current server.

# mod-portal-trade · native implementation plan

Status: design/handoff for a separate server-development session. Explicit user decision2026-12-20: no server code is modified in the Web/Functions session. This document proposes an API; none of these commands currently exists. The implemented native module and its published contract will be authoritative for the subsequent portal adapter.

## Boundary and deployment unit

Create a small native `mod-portal-trade` companion module in its own maintained repository, compiled into the existing worldserver image. Keep the two portal containers and current MySQL/network. Native code owns asset admission, movement, caches and durable effect receipts. Functions continues to own listings, SHARD pricing/holds/settlement, seller/buyer authorization, expiry, audit and the UI. Native tables contain no SHARD prices or wallet balances.

The pinned [prerequisite assessment](../TRADE-NATIVE-PREREQUISITE.md) identifies the missing human-session primitive. Reuse existing tracked bot saves where appropriate, but do not relabel human clients as bots or remove the current human-protection guards. A small companion core change may be necessary; its implementation and tests belong to the separate server session.

## Required core integration points

1. A world-thread character admission lease covers the human character-login start and its delayed LoginQueryHolder completion, reconnect/disconnected sessions, headless possession and conflicting asset jobs. Acquisition either proves quiescence or returns a typed busy result; an offline DB flag is not an acquisition acknowledgment.
2. Pending character/inventory/gold/pet saves submitted before the lease must complete or definitively fail before movement. Expose a tracked completion mechanism covering the actual queues; do not replace it with a fixed delay. Native callbacks must not retain an unowned Player pointer.
3. Ownership changes update CharacterCache and realm/account character counts before the lease is released. Stale character-list/login callbacks cannot load a transferred character for its former owner.
4. Bootstrap reloads pending operations and reserved custody before admitting affected characters after restart. A lease timeout is not permission to discard uncertain custody or rerun an effect.

First API version requires source and item/gold receiver characters to be offline. It returns ONLINE/LOADING/SAVING rather than automatically kicking players. Other characters on the same account may continue playing unless a short account-creation lease is needed for a whole-character capacity check. No realm-wide login shutdown or recurring world restart is the transaction boundary.

## Proposed SOAP surface, API1

All commands require a dedicated realm-scoped administrative permission and the existing authenticated SOAP channel. Accept only bounded typed identifiers/options; no raw SQL or arbitrary command strings. Functions derives source/buyer account IDs from its WotLK session and native code rechecks expected ownership, realm and current eligibility.

| Action | Required input | Result |
| --- | --- | --- |
| capabilities | realm | API/schema/core/module revision, enabled kinds, native limits, actual receipt support |
| preview | realm, source account/character, kind, bounded paging or exact asset ID | Canonical asset selector, revision, full details and refusal codes; read only |
| reserve | request ID, expected owner/asset revision, kind, exact quantity | Reserved native escrow or definitive no-effect rejection |
| commit | request ID, escrow ID, expected escrow revision, buyer account/receiver | One committed disposition or typed refusal/pending result |
| return | request ID, escrow ID, expected revision, original owner | Same asset returned, or durable waiting-for-slot/capacity state |
| status | request/operation ID | Durable current outcome and receipt; never inferred from success text |
| cancel | request ID, target operation ID | Atomic cancel-if-not-started; definitive cancelled receipt or already-started result |

Proposed command prefix: `portaltrade`. Final syntax is settled by the native implementation before the portal invokes it. API1 envelope example:

```json
{
  "apiVersion": 1,
  "realmId": "1",
  "requestId": "opaque-id",
  "operationId": "native-operation-id",
  "escrowId": "native-escrow-id",
  "action": "reserve",
  "status": "completed",
  "escrowState": "reserved",
  "revision": "opaque-native-revision",
  "proof": { "receiptId": "durable-receipt", "assetId": "native-guid" },
  "error": null
}
```

Statuses: accepted, applying, completed, rejected, cancelled, unknown, not_found. Completed proof binds the operation/action, realm, source, receiver, asset identity/quantity and resulting state. `not_found` is not a rejection proof after an uncertain dispatch. A repeated request with the identical canonical payload returns its original result; a changed payload yields REQUEST_ID_CONFLICT. IDs/copper are decimal or opaque strings, not JavaScript floating-point values.

Capabilities state itemPartialStacks support explicitly. Full-stack sale is the baseline; partial stacks require a native allocation/split implementation preserving every item property and reporting both resulting identities. The portal must not offer unsupported quantity controls. Preview manifests and details are paged/bounded; a public market grid never receives inventory, bank, mail or credential dumps.

## Native persistence

Module-owned additive InnoDB migrations in the character database:

- `mod_portal_trade_operations`: unique realm/principal/request ID, canonical payload, action, state, source/receiver identities, escrow reference, revision, receipt, timestamps and recovery/error code.
- `mod_portal_trade_escrows`: asset kind, source account/character, exact item identity or copper quantity, technical custodian/character reference, immutable state snapshot, revision and terminal disposition. One live escrow per asset.
- `mod_portal_trade_admissions`: durable affected character/account scope linked to operation, state and recovery ownership; runtime admission/cache coordination mirrors this state before accepting affected logins.

If a SQL asset effect and its receipt cannot commit atomically on the deployed topology, that capability is unavailable. Module migrations are not generated by portal EF. The runtime portal identity does not receive native DDL or arbitrary inventory UPDATE grants; normal fulfillment uses the typed native API. Portal EF remains in the separate `realmportal` schema.

## Item custody

- Require exactly native Quality4(Epic), no Pre-ICC ceiling, and the actual native tradability checks. Refuse bound/account-bound items, temporary raid-trade exceptions, unsupported refund/expiry states, nonempty containers, occupied AH/mail/trade assets and stale snapshots with a specific code.
- Preserve the original item instance and GUID in inaccessible native custody. Keep enchantments, sockets/gems, random properties, charges, durability, creator/gift/refund metadata and every required auxiliary row. Do not delete/recreate the instance from ItemID.
- Use native inventory placement/capacity checks for buyer and return. If mail is chosen, use MailMgr APIs and its native receipt/count/lifecycle coordination; raw mail-row insertion is not delivery.
- Escrow custodians cannot log in, appear in public Armory or be selected for normal player/admin services. Provisioning/capacity is explicit module configuration, without GM privileges or exposed passwords.

## Gold custody

Validate positive whole copper against the runtime MAX_MONEY_AMOUNT and the locked source balance. Source debit and reserved native escrow commit together; delivery/return credit and consumption commit once. Insufficient funds/overflow leave custody intact. A full recipient remains pending until capacity is available; no duplicate mail grant or silent truncation. Gold is independent of the portal SHARD ledger.

## Whole-character custody

Transfer the same GUID to a protected technical account; preserve every GUID-owned item, bank/bag, gold, pet, spell/mount, talent/glyph, profession/recipe, quest/reputation and achievement record. Account credentials, MFA, GM privileges, portal profile/wallet and account-level grants remain with the source account.

Validate guild leadership/bank rights, arena/team memberships, AH sales/bids, mail/COD, bot possession and FF/profession/portal jobs. Unsupported states are explicit refusals, not silent removal of character content. Incoming changes while reserved either update the full native manifest/revision or are blocked by a documented native rule; commit revalidates the preview revision.

A native lease protects buyer account capacity/faction rules against simultaneous character creation. A seller can fill the original account after listing: expiry/return then enters WAITING_FOR_RETURN_SLOT with safe custody until a slot is freed. A portal-only counter is not a reserved game slot. Custodian account capacity can span multiple protected accounts; no GUID/account deletion or account=0 shortcut.

## Lifecycle and failure rules

`reserve intent -> native admission/save acknowledgment -> atomic asset custody + receipt -> reserved`.

`commit/return intent -> compare-and-set escrow revision -> admission/capacity validation -> atomic effect + terminal receipt -> cache/count synchronization -> release admission`.

Only one native disposition wins among commit, return, expiry and cancellation. Unknown results retain custody and portal SHARD holds. Restart/lease loss performs status inspection rather than blind redispatch. Disabling new sales must still permit status/recovery and returns of existing escrow. Timeout codes explain whether no effect is proven; they do not manufacture a refund-safe outcome.

Errors include UNSUPPORTED_API, WRONG_REALM, OWNER_CHANGED, STALE_ASSET, ONLINE, LOADING, SAVING, BUSY, NOT_TRADABLE, INSUFFICIENT_GOLD, MONEY_CAP, RECEIVER_FULL, FACTION_RULE, WAITING_FOR_RETURN_SLOT, NATIVE_JOB_PENDING, REQUEST_ID_CONFLICT and UNKNOWN. Display text is localized by the portal; machine codes are stable.

## Acceptance and rollout

The server session must provide:

1. Native unit/policy and real MySQL transaction/recovery tests, with actual queued/delayed saves and human login/loading/reconnect races; existing Playerbots headless lifecycle tests remain green.
2. Same enchanted/gemmed/random-property Epic instance through reserve/sale/return; full-stack counts, optional split identities and ineligible-item refusal.
3. Exact gold debit/credit, cap/insufficient balance and interrupted-operation recovery with no duplication.
4. Same-GUID character transfer with native owner/cache/count agreement; buyer capacity/faction and seller return-slot races; unchanged source credentials/wallet/GM scope.
5. Two buyers, buy-vs-return, duplicate/changed requests, crashes before/after DB commit, lost SOAP replies and native restart. Definitive cancel/no-effect differs from unknown.
6. Published source/module/core pins, migration IDs, JSON fixtures and compatible world image digest. Run isolated native fixtures before any explicitly chosen Monster test accounts.

After that native package is deployed in its separate session, the portal work implements ITradeAssetExecutor against its actual API, runs MySQL/HTTP/UI and live chosen-account reserve/sale/return tests, checks all three templates/five locales through Impeccable, and deploys only the two portal services. Do not claim this design itself enables the existing New listing button.
