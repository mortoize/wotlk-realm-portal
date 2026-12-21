> **Historical assessment — superseded for native integration.** The module now exists. Follow [published Trade API1](TRADE-NATIVE-API.md); the portal consumer is still inactive. Commands and missing-capability claims below describe the earlier source baseline, not the current server.

# Trade: optional native executor contract

Status: **optional native extension proposal; not an implemented Trade API**. Read-only assessment2026-12-20. The earlier conclusion that a dedicated native module is mandatory is superseded by the [Functions-owned escrow plan](plan/TRADE-FUNCTIONS-ESCROW.md). Functions owns the business workflow; existing SOAP plus scoped SQL is the first adapter to investigate. Its native session/cache/persistence guarantees remain unproven, not assumed. The contract below describes a possible extension only if an actual capability gap is established. This Web/Functions task does not edit/rebuild native core/modules, change game data or restart native services.

## Observed server and capability gaps

Monster's running world OCI revision and source lock identify core `57cb2dc51d0b7575d939ad42a2439838714bf415`, native release `2026.12.17-Mortoize-RC1`. Playerbots is `61f6a5f99c4cdc56a8f77a6f7f2b007991d64ece`; profession-services remains `71a804d5e23162b4d1cf0377c3e826996658dade`. All nine deployed module pins were inspected. No dedicated Trade escrow/asset-transfer command family or durable Trade receipt protocol was found.

The send/modify/character implementations are byte-identical to the previously examined core2a359c8 versions. Follow-up review also found the existing negative-count item-removal command:

| Existing command | Verified behavior | Missing Trade guarantee |
|---|---|---|
| `additem` with negative count | SOAP/console enabled; online removal or offline inventory-stack deletion/decrement by ItemID | No exact instance selector or atomic portal receipt; do not snapshot one GUID then destroy an unspecified template match |
| `send items` | Parses ItemID/count and calls `Item::CreateItem`, then sends GM mail | Does not remove/reserve the seller's exact item instance or preserve its actual enchant/gem/random-property state |
| `send money` | Adds the supplied amount to GM mail | Does not withdraw/reserve the seller's copper |
| `modify money` | Requires an in-game selected player; registered `Console::No` | Not a SOAP target/escrow operation |
| `character changeaccount` | Takes target account first and optional player second; checks capacity, kicks a connected player, changes owner and cache | No listing escrow/login exclusion, expected-owner/manifest comparison or durable one-use marketplace receipt |
| Profession/FF APIs | Typed, versioned operations for their own services | No general item/gold/character escrow |

Source references: [send handlers](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/scripts/Commands/cs_send.cpp#L54), [character transfer](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/scripts/Commands/cs_character.cpp#L1061), [modify registration](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/scripts/Commands/cs_modify.cpp#L54).

Native SQL can support mutations as well as readback. With the current same-instance topology, a single connection/transaction can atomically change eligible InnoDB native tables and portal escrow/receipt rows across schemas, after topology/engine/grant/provider checks. This solves the DB transaction boundary, not the native in-memory boundary. An `online=0` read plus direct UPDATE is not a native login/cache/escrow lock: a concurrent login or pending in-memory save still needs coordination. The Functions plan defines the required proof and lossless custody model. A template grant alone is not a transfer.

## Optional native extension responsibilities

If the existing interfaces cannot provide the required guarantees, the following is a candidate extension contract for a separate server session. It is not a request to implement a native marketplace or a prerequisite for portal planning/DAL/UI work. No new portal container, queue service or Azure resource is needed.

1. **Capability discovery.** Read-only versioned JSON identifies API version, enabled asset kinds, realm identity, native limits and whether reserve/commit/return/status and durable receipts are supported. Unknown/missing versions disable native Trade; no Dummy fallback for native accounts.
2. **Preview.** Read-only, bounded owner-scoped enumeration and a precise snapshot of one asset. Return native eligibility, current owner, revision/birth identity, full immutable manifest identity and refusal reasons. No item/gold/character changes.
3. **Reserve seller asset.** Revalidate ownership, snapshot and native rules while coordinating world-thread state, login/loading/logout and persistence. Withdraw or lock the exact asset into durable native escrow. A listing is purchasable only after an authoritative `reserved` receipt.
4. **Commit to buyer.** Atomically consume the same escrow once, revalidate the actual receiver and native limits, deliver the exact asset, synchronize required native caches and persist an authoritative `committed` receipt. The native service does not manage SHARD or decide portal prices.
5. **Return to seller.** Expiry/cancellation returns the same still-reserved asset once. Return and buyer commit have a single native winner. A committed transfer cannot later be returned.
6. **Status and recovery.** Persistent operation/escrow state survives native restart and lost SOAP responses. Identical request ID + canonical payload returns the same outcome; different payload with that ID is a conflict. An atomic cancel-if-not-started or equivalent definitive outcome is needed before releasing an uncertain buyer hold.

SOAP acknowledgement text alone is not proof of durable completion. `not_found`, unknown/unreachable and a definitive rejection/cancellation are distinct. Pending or ambiguous outcomes stay pending in the portal and are reconciled; no blind resend with a new ID, refund or duplicated asset.

### Asset-specific rules

**Standalone item:** exactly native Quality4(Epic), any item class and no Pre-ICC ceiling. Bind to instance GUID, seller character/account, quantity and complete native state. Use native tradability checks, including soulbound/accountbound/temporary raid-trade rules, nonempty bags, locks, AH/mail/trade occupancy, expiration and other restrictions. A temporary raid-BoP trade window is not arbitrary web-market permission. Never reconstruct an item from its template. A native stack split may produce a new GUID; the receipt must bind original/escrow/delivered identities, quantity and preserved properties.

**Gold:** positive whole copper represented as a decimal string, subject to the actual native limit. Debit/reserve the source amount and deliver it once; native receiver overflow/eligibility must be checked at commit. A positive GM mail grant is not the seller debit.

**Character:** transfer the same GUID in the same realm, with every GUID-owned item, bank/bag contents, gold/currency, pet, spell, mount/companion, talent/spec/glyph, profession/recipe, quest/reputation/achievement and other character progress. No Epic/binding filter applies to its contents. Account password/email/MFA, portal profile, wallet, admin privilege and account-level grants remain with the source account.

While a character is listed, native login/loading, bot possession and asset-changing routes must be excluded or invalidate the listing before it can commit. Check native human/bot classification, existing escrow, FF/profession jobs, queued portal operations, AH/bids/COD/mail, guild leadership/bank rights, arena/team memberships, recipient capacity and realm faction rules. Each unsupported state is a refusal, not silent removal of content. Unclaimed/late mail or other incoming changes must be covered by the native lock or invalidate the manifest. Required cache/account-count updates are part of native completion.

## Proposed functional wire surface

These names are **illustrative, absent on the observed server**, and must not be invoked as existing commands:

```text
portaltrade capabilities --format json
portaltrade preview <typed owner/asset selectors> --format json
portaltrade reserve <typed snapshot binding> --request-id <id> --format json
portaltrade commit <escrow and receiver binding> --request-id <id> --format json
portaltrade return <escrow and original owner binding> --request-id <id> --format json
portaltrade status --request-id <id> --format json
```

Use the established SOAP administrative authorization and explicit realm/actor/owner/receiver checks. Parse bounded numeric identifiers and typed options, never arbitrary SQL or caller-provided command text. Names are display data; account IDs/GUIDs are identities. Include API version, request ID, native operation/escrow ID, asset kind, source account/character, receiver, expected/observed manifest revision, state and machine-readable rejection reason in responses. Asset/manifest detail pagination must have fixed upper bounds.

The portal sends account identities derived from its authenticated WotLK session and never accepts a public arbitrary account search as buyer authorization. Native capability and current rights are checked again before starting a mutation. Native operation tables and their migrations remain module-owned; the portal gets only the documented read/command access and no ad hoc game-table write grant.

## Shared portal responsibilities

- Own EF/MySQL entities: listing, immutable asset snapshot, purchase/hold, native operation reference and durable audit/reconciliation state. Preserve the existing account model, SHARD integer strings and wallet ledger.
- Player UI: compact AH-style item/gold/character browsing, server-side search/filter/sort/paging, instance-aware item tooltip, listing preview/confirmation, buyer confirmation, own listings and purchase history. Retain all three templates/five locales and English WoW data names.
- Admin UI: fee/expiry/kind policy, listing suspension, escrow/receipt inspection, unresolved operations and reconciliation. No ambiguous forced completion/refund button.
- Seller confirms listing/reservation; buyer confirms frozen listing/manifest/price/fee/receiver. Self-purchase and duplicate purchase are rejected. A changed target, price, native snapshot or listing version invalidates the old confirmation.
- Native asset reservation precedes an active listing. Buyer SHARD hold precedes native commit. Only durable `committed` proof enables one own-DB transaction for buyer debit, seller net credit, fee and final order state. Unique operation/ledger keys prevent repeated settlement after restart.
- A bounded in-host Functions worker leases pending reconciliation records from the existing portal MySQL. Unknown native state retains the hold. Native-disabled or unsupported kinds remain truthfully unavailable; synthetic flows stay explicitly Dummy.

Current phase: the [portal Trade candidate](TRADE.md) implements EF/MySQL escrow/settlement, the Functions API and the synthetic player/admin flow; its separately authorized Monster rollout is recorded in [deployment evidence](TRADE-DEPLOYMENT.md). No native sale is implemented or claimed. The follow-up read-only assessment confirms the specific [human-session prerequisite on the deployed version](TRADE-NATIVE-PREREQUISITE.md); native-source authorization remains separate from the Web/Functions scope.

## Required acceptance for any executor before activation

| Native scenario | Required evidence |
|---|---|
| Exact Epic instance with enchant/gems/random property | Original quantity leaves seller, exact native state reaches buyer, no template replacement |
| Invalid item/binding/bag/occupied asset | Refusal with no item movement |
| Insufficient seller gold / recipient overflow | Refusal, no partial money movement |
| Double listing / concurrent buyers / cancel vs buy | One escrow and at most one final asset disposition |
| Timeout after reserve or commit / repeated request / server restart | Same durable receipt, no repeated effect |
| Same request ID with different payload | Conflict and unchanged original operation |
| Character login/bot control/incoming mail/queued jobs while listed | Native exclusion or invalidation before commit; no silent lost data |
| Character transfer | Same GUID and full native content; source wallet/profile/credentials/privileges unchanged |
| Unsupported guild/team/capacity/faction state | Explicit refusal or documented native handling |
| Native result uncertain during portal restart | Held SHARD and resumable reconciliation, never invented success |

Portal acceptance additionally needs actual MySQL concurrent settlement/leases, ownership/realm/GM scopes, stale confirmations, no duplicate seller credit/fees, five locales, three templates and real read-only native capability checks. Dummy or HTTP fixtures alone do not certify a live player-to-player transfer.
