# Trade marketplace

This feature candidate implements the portal-owned Trade workflow. **Native game asset movement is not enabled.** The current adapter has not established a safe native login/loading/logout/save/cache boundary, and the portal does not replace that proof with an `online=0` poll. No AzerothCore/module source or production game data is changed by this package.

## Available surfaces

- `/trade`: realm-scoped marketplace, search/category/sort, bounded server paging, listing detail and price/fee confirmation, own listings and purchases.
- New listing: select an owned offline character, an eligible asset and a positive whole SHARD price; Gold packages may specify an exact amount down to one copper. Individual items must be exactly Epic; whole-character contents have no Epic filter or Pre-ICC ceiling.
- `/admin/trade`: separate GM route with listing/status filters and category enablement, fixed buyer fee and 24/48/72-hour duration. Native policy writes require current global GM authority because fee/duration share the existing global configuration. Category switches are realm-specific.
- Existing wallet/order/operation-log views remain the common source of SHARD and audit data. Pending Trade orders link back to Trade and cannot be manually settled through the generic service-order endpoint.

The explicit Dummy backend exercises listing, custody, purchase, return, replay, same-GUID character transfer, item details and wallet movements on synthetic process-local state. It is not durable native fulfillment; restarting the Dummy Functions process resets its market. Native mode never substitutes this state.

## Portal persistence

Migration `TradeEscrow` adds four portal-owned InnoDB tables:

| Table | Responsibility |
| --- | --- |
| `portal_trade_listings` | Seller/buyer/realm, source/receiver character, immutable sale price/fee/expiry, state, revision and unique active asset key |
| `portal_trade_escrows` | Exact asset snapshot, executor payload and custody/disposition evidence; never returned in a grid response |
| `portal_trade_operations` | Unique actor/request pair, frozen request, effect direction, outcome, durable dispatch transition and SQL lease |
| `portal_trade_policies` | Realm category switches with optimistic revision control |

Purchases reserve through `portal_service_orders`, so existing services and payments see the same held balance. On proven delivery, one portal transaction debits the buyer, credits the seller's listing price, consumes the hold and writes both ledger entries. The fixed buyer fee is included in the buyer debit. It is not credited to the seller or silently assigned to an invented account.

Existing listing prices, fees and expiry remain frozen when policy changes. Disabled categories reject new listings and purchases; returns of already reserved assets remain possible when their executor supports them. Sold, returned and rejected records remain as history and duplicate-prevention evidence.

List endpoints do not load escrow JSON, full inventory or character manifests. Filtering/sorting/paging runs server-side, with a maximum page size of 50. Private asset details are fetched for confirmation, and native account/receiver authority is checked again by the adapter. Price sorting uses a fixed-width numeric sort key rather than lexical ordering of unpadded amounts.

## Functions API

All routes below are relative to `/api/v1` and require the existing internal service key and authenticated actor. Native actors come from the backend session; role/account headers do not authorize a native user. Security-only sessions cannot trade.

| Method | Route | Purpose |
| --- | --- | --- |
| GET | `/trade?realm=...&scope=market` | Market; `mine`, `purchases` and GM-only `admin` scopes are also available |
| GET | `/trade/assets?realm=...&character=...` | Own source-character candidates and actual executor availability |
| GET | `/trade/listings/{id}` | Listing, detailed asset description and permitted actions |
| POST | `/trade/listings` | Create with request ID, exact asset reference/revision, policy revision, SHARD price and optional Gold copper quantity |
| POST | `/trade/purchase` | Buy with request ID, listing revision and owned receiver where needed |
| POST | `/trade/return` | Owner or authorized GM requests a return |
| GET / POST | `/trade/policy` | Read policy / save with expected revision and current admin authority |

Web calls only the typed `IPortalTrade` HTTP client. A separate bounded Functions worker handles expiry and pending operations using MySQL leases. SQL transactions are not held open over SOAP/network calls.

## Failure and concurrency behavior

`reserving -> active -> sale-pending -> sold`, or `active -> return-pending -> returned`. A definitive reserve rejection produces `rejected`. A definitive delivery rejection releases the buyer hold and restores an active listing; a rejected/blocked return retains custody and remains pending for inspection.

A root-row lock coordinates Trade and existing service holds. Listing revision/state chooses one winner between buyers and cancellation/expiry. A persisted `dispatching` transition precedes an external effect; an expired worker lease permits status inspection, never blind redispatch. Unknown results preserve escrow and the buyer hold. A completed outcome requires nonempty executor evidence, and stale leases cannot overwrite a completed operation.

The executor is a trusted internal typed boundary. It must prove ownership, native eligibility, exact instance identity/state, native capacity/caps, cache coordination and outcome correlation. A generic message or a quantity difference is not sufficient evidence for a real adapter. The shipped `UnavailableTradeExecutor` does not mutate game tables or dispatch SOAP effects, and cannot be activated by an admin category checkbox.

## Native feasibility evidence and next integration gate

The pinned [Functions escrow analysis](plan/TRADE-FUNCTIONS-ESCROW.md) inventories the existing commands. Negative `additem` supports offline withdrawal, but chooses ItemID stacks rather than a selected GUID; `send items` creates new template instances. Account transfer updates ownership/cache but exposes no proven marketplace loading/save barrier. Direct mail SQL also needs native MailMgr bookkeeping. No complete lossless native adapter is claimed.

Two isolated MySQL experiments accompany this candidate: one verifies commit/rollback across schemas on one connection; the other deliberately simulates a late stale save and demonstrates that a correct SQL escrow transaction plus an offline flag does not prevent it. **These are SQL experiments, not tests of a running worldserver.**

The current pinned native code lacks a human-character admission/save barrier and an exact-instance durable transfer API. Native Trade is therefore deferred by explicit user decision to a separate server-development session; server code must not be changed here. The concrete handoff is [Native Trade module plan](plan/NATIVE-TRADE-MODULE.md), supported by [source evidence](TRADE-NATIVE-PREREQUISITE.md). The portal adapter must follow the actual future module contract; no planned command is claimed to exist today.

## Running verification

Use the existing test-only MySQL at `127.0.0.1:17831`, database `realmportal_tests`. The SQL boundary tests also need the isolated `realmportal_trade_probe_20261220` schema, with the same test user's permissions; CI provisions it explicitly. Never point these tests at game/production databases. `SecurityPersistenceTests.Options` enforces local host/port/database.

Run the .NET tests with `PORTAL_TEST_MYSQL` set as described in [Development](DEVELOPMENT.md). For HTTP/browser checks, set `BASE_URL` and `FUNCTIONS_URL` to the isolated Web/Functions pair and build the solution in Release, then run `npx playwright test tests/api/trade.spec.mjs tests/ui/trade.spec.mjs tests/ui/trade-faults.spec.mjs`. The UI checks cover three themes, desktop/mobile, online source rejection, instance detail, create/return and separate admin policy handling. The fault checks start a temporary local Web process against the real Dummy Functions through a local proxy; they inject delayed/failed reads and a lost response after a completed create. They verify retained queries, disabled controls, one-custody replay, 50-digit prices and localized purchase blockers without changing native runtime data. Feature evidence is recorded in [Trade verification](TRADE-VERIFICATION.md).
