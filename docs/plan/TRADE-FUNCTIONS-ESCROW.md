> **Historical assessment — superseded for native integration.** The module now exists. Follow [published Trade API1](../TRADE-NATIVE-API.md); the portal consumer is still inactive. Commands and missing-capability claims below describe the earlier source baseline, not the current server.

# Trade: Functions-owned escrow

Implementation follow-up: [Trade candidate behavior and limits](../TRADE.md). The assessment below records the design decision; it does not certify native fulfillment.

Status: **architecture proposal, not an implemented or live-tested transfer**. Assessment 2026-12-20, following the user's request to reconsider the native-module prerequisite. This document supersedes the mandatory-module conclusion in the earlier [executor assessment](../TRADE-EXECUTOR-CONTRACT.md). No native source, game data, permissions, containers or running services were changed for this assessment.

## Decision

Use Functions for listings, escrow bookkeeping, SHARD settlement, expiry, returns, audit and reconciliation, with EF Core in the existing separate portal MySQL database. A dedicated native Trade module is **not an inherent requirement of this business model**. Investigate existing SOAP plus narrowly scoped SQL as the first adapter; keep any new native extension conditional on capabilities that cannot be established safely with the deployed server.

This is not yet a claim that the current SOAP commands implement a complete web-only marketplace. Asset withdrawal/delivery, login/loading/logout, native caches and durable persistence need separate evidence. Do not activate an asset kind on the strength of an offline flag or a successful command message alone. Portal DAL/API/UI work can proceed against the typed adapter independently of the outcome of that native feasibility check; native accounts must never fall back to Dummy fulfillment.

The two existing Web/Functions containers and existing MySQL are sufficient. No Azure resource, Service Bus or extra portal service is required. Portal identity remains the WotLK account.

## Verified primitives and limits

Monster's running world revision matches core `57cb2dc51d0b7575d939ad42a2439838714bf415`, native release `2026.12.17-Mortoize-RC1`. All nine deployed module pins were inspected; there is no dedicated Trade receipt/escrow API. That absence does not prove that a new module is necessary.

| Primitive | Observed behavior | Consequence |
| --- | --- | --- |
| `additem` with a negative count | `Console::Yes`; accepts a player identifier; removes by ItemID. Offline branch queries inventory stacks and deletes/decrements them in a character-DB transaction. Online branch calls `DestroyItemCount`. | Withdrawal exists over SOAP, contrary to the earlier incomplete inventory. It cannot select the exact instance GUID and does not create a portal escrow receipt in the same transaction. Do not combine a pre-read instance snapshot with arbitrary template-based destruction. |
| `send items` | Creates new instances from ItemID/count and sends mail. | Useful Store grant; not a lossless transfer of a seller's actual item. |
| `send money` | Creates mail containing money; does not debit a source character. | Possible delivery primitive after a proven debit, subject to correlation, duplicate prevention, mailbox lifecycle and money limits. |
| `modify money` | Registered `Console::No`; operates on a selected in-game player. | No generic offline SOAP gold debit. |
| `character changeaccount` | Target account first; optional character second. Checks destination capacity, kicks a connected character, updates `characters.account` and CharacterCache. | Existing transfer primitive, including a possible technical escrow account. No expected-owner guard, marketplace receipt or verified loading/logout barrier. Confirm actual DB ownership after a lost response. |
| `mail return` | Returns a delivered normal mail to its original sender. | Can help return a deposit; does not provide arbitrary buyer delivery. |
| Native MailMgr | Maintains counts outside player sessions and coordinates delivery during login; raw mail insertion/deletion must notify it. | Do not treat direct `mail`/`mail_items` writes as a complete native delivery implementation. |

Pinned source: [item removal](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/scripts/Commands/cs_misc.cpp#L1618), [mail grants](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/scripts/Commands/cs_send.cpp#L54), [account transfer](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/scripts/Commands/cs_character.cpp#L1061), [mail return](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/scripts/Commands/cs_mail.cpp#L195), [MailMgr](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/game/Mails/MailMgr.h#L151), [logout/save](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/game/Server/WorldSession.cpp#L1068).

## Asset custody

| Asset | Functions-first candidate | Required limits/checks |
| --- | --- | --- |
| Epic item | Move the same native instance into an inaccessible technical escrow character's inventory/bank; own DB records custody, full snapshot and original owner. Move that instance to buyer or back. | Exact Quality4, native tradability, full instance/auxiliary state, stable GUID, no duplication across inventory/bank/mail/AH/guild bank. Initially reject partial-stack splits until native allocation/split behavior is proven. |
| Gold | Atomically debit whole copper and record that escrow balance in the portal DB. On sale/return, credit a fenced offline recipient and consume escrow once. Native correlated money mail is an alternative delivery adapter, not an assumed safe default. | Sufficient balance, exact arithmetic, actual native cap, no negative or overflowing values. If a return would overflow, retain `ReturnPending` until a valid delivery can occur. |
| Whole character | Move the same GUID to a non-login technical WotLK escrow account via the existing transfer command, then to buyer or original account. Own DB stores original owner, escrow owner and manifest. | Same realm, human character, no active native/portal asset job, consistent native cache/account counts, recipient capacity/faction rules. Credentials, GM rights, portal wallet/profile and account-level grants remain on the original account. |

The own DB remains the authority for listing and escrow lifecycle. Keeping the original native item in a technical escrow character is preferable to deleting it and rebuilding it: ItemID alone omits enchantments, gems, random properties, charges, durability, creator and binding state. Deleting and reinserting a GUID also requires proving that the running/restarted native allocator cannot reuse that identity. Parking the instance is a proposed storage strategy, not an already-verified native operation.

If the payload is stored exclusively in the portal DB instead, the adapter must capture and restore every relevant native row, preserve eligibility and reserve identity safely. An arbitrary `send items` replacement does not meet that requirement. Do not silently downgrade existing items to fresh unmodified templates.

Escrow accounts/characters are technical custodians, never a new player identity, usable login, GM or PlayerBot account. Exclude them explicitly from public Armory and normal portal actions. Provisioning is not part of this analysis. Native capacity may require multiple technical accounts/characters; no assumption of unlimited slots.

For a character, keep all GUID-owned contents and progress in their native tables. Check AH sales/bids, mail/COD, guild leadership/bank rights, arena/team memberships, bot control and FF/profession jobs before custody. Reject unsupported states rather than discard them. Incoming mail or out-of-band changes while listed must be included in a refreshed manifest and invalidate an old purchase confirmation. Account transfer alone does not freeze all character activity.

Seller return capacity needs explicit handling: the game client can create new characters without consulting portal reservations. Do not claim that a portal-only slot counter reserves a native slot. If the source account fills up, hold the character safely in `WaitingForReturnSlot` and explain how to free a slot; never delete it or report a completed return. Validate the equivalent capacity/faction race for buyer accounts.

## SQL transaction boundary and native coordination

On the current same-MySQL-instance topology, one connection/transaction can span the portal schema and a realm's character schema when every participating table is InnoDB and the identity has the needed privileges. This can make native SQL debit/detach + portal escrow creation atomic. It can also make a SQL delivery + escrow consumption + SHARD settlement atomic. Two independent DbContexts/connections and separate `SaveChanges` calls do not provide that property.

Before enabling this adapter, verify actual engines, schemas, topology, grants and provider behavior. Use schema-qualified, parameterized operations for configured schemas. The ordinary portal migration context owns only portal tables; it must not generate game-schema migrations. Keep a typed native adapter with narrowly scoped write access, not an arbitrary SQL/command endpoint. Existing read/registration privileges are insufficient; no new grant was applied for this plan. Cross-schema SQL mode is unavailable when these prerequisites are absent; use another proven adapter or report it unavailable.

**A SQL row lock does not lock a native in-memory Player.** A stale in-memory gold value can overwrite a committed SQL debit later. Similarly, a login already loading data or a queued logout save can overlap a supposedly offline edit. Reading `online=0` twice or waiting a fixed number of seconds is not proof of exclusion.

The feasibility check must establish a boundary with all of these properties:

1. The source/recipient identity is currently authorized; it cannot start or finish a concurrent native login that could use stale state during the edit.
2. No live, disconnected or headless/bot session owns a mutable copy of the affected character/items.
3. Every preceding native save has durably completed, including inventory/mail/pet changes relevant to the operation.
4. The SQL transaction checks expected owner/state, locks relevant rows and commits the asset change together with its portal receipt.
5. Required native caches/counts are synchronized before gameplay resumes.

Existing bans/kicks/account transfer may contribute to this protocol, but none was verified here as a complete boundary. A temporary ban is not adopted as the default: it can affect other characters/realms and existing game/portal identity, may leave loading sessions or queued saves, and must not overwrite moderation bans or later blanket-unban an account. No temporary bans were applied.

If the existing interfaces cannot establish that boundary, a web-only hot SQL adapter remains disabled. A small separately developed native lock/flush/transfer hook may then be justified; the business workflow, own DB and UI still belong to Functions. This would be a concrete missing capability, not a requirement for an entire native marketplace.

## Durable workflow

Keep seller custody and buyer fulfillment as separate records:

```text
Listing: Draft -> Reserving -> Active -> SalePending -> Sold
                                  \-> ReturnPending -> Returned
Order:   Held -> Delivering -> Delivered -> Settled
                         \-> Unknown -> Reconciliation
```

Expiry and seller cancellation both request a return. A row-version transition under a DB lock chooses either purchase or return; there is never a second winner. Only proven custody makes a listing `Active`. Only proven delivery/ownership makes a purchase settle. A validation rejection before any effect releases a hold; an uncertain result retains it until reconciled.

For a SQL-only effect, the receipt commits in the same cross-schema transaction. For SOAP, write the operation intent first, perform one bounded dispatch, then reconcile using authoritative asset/owner/delivery evidence. A lost response is `Unknown`, not permission to resend blindly. `character changeaccount` prints its success text before its DB write; the message alone cannot settle a purchase. Readback showing an unexpected owner is a conflict, not a command to overwrite it.

The existing Store's correlated native-mail delivery is a useful recovery pattern, not evidence that arbitrary player-item withdrawal/transfer is supported. If an effect cannot be uniquely distinguished from a player's unrelated trade, item destruction or incoming mail, keep it unresolved rather than infer success from a quantity difference.

Completed entries leave the pending queue, but their final state and receipts remain. Do not hard-delete sold/returned escrow records. Retries after browser refresh, Functions restart or lost acknowledgement must find the same outcome. Audit retention may later redact old display/payload data; it must retain the operation identity needed for duplicate prevention.

## Portal DAL, worker and interface plan

Proposed EF entities: `TradeListing`, `TradeEscrow`, `TradeAssetSnapshot`, `TradeOrder`, `TradeOperation`, `TradePolicy`. Reuse the SHARD ledger and operation log. Store realm, seller account/character, buyer account/character, asset GUID/reference, original/escrow/current owner, expected revision, price/fee/policy version and terminal proof. Account identities come from authenticated sessions; only selected owned receiver characters are accepted.

Use unique request/settlement keys, one active custody record per native asset and row-version checks. Use whole copper/SHARD integer representations; no floating point. Index realm/kind/status/price/date and seller/buyer/account/character references. Listing reads use bounded server-side filtering/sorting/paging and DTO projections; full manifests load only on detail/confirmation. No entire inventory/catalog is sent to the browser.

`ITradeAssetExecutor` is a proposed typed adapter, with preview/reserve/deliver/return/status and capabilities per asset kind. Capability here means an actually verified operation, not merely that a SOAP command name exists. SQL, existing SOAP and a later optional native hook implement the same contract; Dummy remains explicitly separate. Method names are not new native commands.

A bounded Functions hosted worker claims due operations with SQL leases; no network call holds a long SQL transaction open. It reconciles unknown effects, expiry and pending returns. Lease expiry permits another worker to inspect the operation; it does not authorize repeating an ambiguous side effect. Deadlock retry repeats an entire rolled-back transaction with the same operation key; uncertain commit must be read back first.

Player flow: select an eligible owned asset -> configure price/expiry -> confirm custody -> listing appears only when custody is proven. Buyer selects a character where needed and sees item instance details/character manifest, SHARD price and fees before confirmation. Account/character offline requirements and pending delivery/return states are explicit. Existing AH-style categories, compact grid, hover item tooltip and five locales/three templates apply. Full native capability must be available before enabling the mutation button.

Admin controls: enabled kinds, fees, expiry, limits, technical custodian configuration/readiness, listing suspension, operation/escrow inspection and reconciliation. The operation log includes realm, source/target account and character IDs plus listing/order references and grid filters. No forced completion/refund button for an uncertain native effect.

## Feasibility and acceptance gates

No live mutation test is authorized by this planning request. First produce a bounded adapter proof in an isolated test environment; continue to respect the separate native-source boundary.

| Gate | Required evidence before enabling the kind |
| --- | --- |
| Native session boundary | Concurrent/repeated login, logout, disconnection/headless session and delayed save cannot restore or overwrite an escrowed asset. Verify the actual barrier; polling delays are not sufficient. |
| SQL transaction boundary | Real MySQL rollback, deadlock, connection loss/uncertain commit and Functions crash preserve exactly one asset and one receipt across both schemas. |
| Item instance | Enchants/gems/random property/charges/durability/binding and all required auxiliary rows survive custody, sale and return. Original GUID remains unique across restart. Ineligible items are refused without mutation. |
| Gold | Exact seller debit and one buyer/seller credit; insufficient funds and overflow do not cause partial loss, creation or duplicate payout. |
| Character | Same GUID and contents; native owner/cache/count agree; stale character-list login is refused; source credentials/GM/wallet/profile remain unchanged. Test source return slot and buyer capacity/faction races. |
| Concurrency/recovery | Two buyers, buy vs cancel/expiry, duplicate requests, worker lease loss and crashes at every phase have one winner. Unknown SOAP outcome cannot cause blind redispatch or SHARD settlement. |
| Mail-based variant | Native loading/count/delivery/expiry/return behavior and an unambiguous correlation survive restart; no unsupported raw-mail write is called delivery. |

In-game mail to a technical escrow character is a possible no-module deposit UX: the core performs seller withdrawal and tradability checks. It is not the requested web-only withdrawal, and the current `mail return` cannot redirect the deposited instance to an arbitrary buyer. Do not claim it solves the full market without a proven custody/delivery adapter. A world-offline maintenance queue is another possible SQL execution boundary, but is a different availability model and not the default for a continuously running server.

Recommended sequence: Functions DAL/state/adapter contract and explicitly Dummy flow; isolated proof of existing native primitives for gold, character and exact item custody; enable each native kind only after its gate passes. Decide on a small native hook only for a documented failing capability. This proposal does not merge, release or deploy Trade.

References: [MySQL transaction statements](https://dev.mysql.com/doc/refman/8.4/en/commit.html), [InnoDB locking reads](https://dev.mysql.com/doc/refman/8.4/en/innodb-locking-reads.html), [AzerothCore item instance data](https://github.com/azerothcore/wiki/blob/master/docs/item_instance.md). The pinned native source, rather than a generic wiki schema or another CMS, is authoritative for implementation details.
