> **Historical assessment — superseded for native integration.** The module now exists. Follow [published Trade API1](TRADE-NATIVE-API.md); the portal consumer is still inactive. Commands and missing-capability claims below describe the earlier source baseline, not the current server.

# Native Trade prerequisite on the deployed server

Assessment2026-12-20, following the request to finish and deploy the complete Trade. Read-only inspection reconfirmed Monster core `57cb2dc51d0b7575d939ad42a2439838714bf415`, Playerbots `61f6a5f99c4cdc56a8f77a6f7f2b007991d64ece`, native release `2026.12.17-Mortoize-RC1`. No native code, data, configuration or running service was changed in this assessment.

## Concrete missing primitive

The existing native implementations cannot currently expose a human-character exclusion plus completed-save acknowledgment to Functions. This is a prerequisite for safely detaching an exact item instance, debiting offline gold or selling a complete character while the world remains running. SQL transaction support and portal escrow already exist; they do not stop a native loading session or a queued save.

| Pinned implementation | Observed behavior | Why it does not finish native Trade |
| --- | --- | --- |
| core `WorldSession.cpp`, PrepareTrackedLogout at919 | Explicitly requires `SessionOrigin::Headless`; retains detached player until coordinated transaction acknowledgment | A real human session cannot use this primitive |
| Playerbots `src/Admin/PlayerbotAdminModel.h`, MutationFailure at146 | HumanClient rejects every action except AI selfoff with `REAL_PLAYER` | The existing bot hold/logout cannot be reused for a human seller/receiver |
| Playerbots `src/Admin/PlayerbotAdminMgr.cpp`, RequestLogout and LoginAllowed | Tracked logout requires owned headless session; admission checks are used by bot login paths | No general human-login/loading fence is exposed |
| core `PlayerStorage.cpp`, SaveToDB at7244 | Queues `CharacterDatabase.CommitTransaction` | `characters.online=0` or SOAP text does not acknowledge the final transaction |
| core `CharacterHandler.cpp`, HandlePlayerLoginFromDB at855 | Finishes an earlier LoginQueryHolder, using its loaded owner/data | A portal row lock or an external ban/readback does not establish a lease over that native callback |
| core negative additem / send items / changeaccount | Template-based removal; fresh-template grant; native ownership/cache command | They lack exact-instance custody plus a correlated, durable transfer outcome |

Source: [tracked logout](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/game/Server/WorldSession.cpp#L919), [queued save](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/game/Entities/Player/PlayerStorage.cpp#L7244), [human login callback](https://github.com/mortoize/azerothcore-wotlk/blob/57cb2dc51d0b7575d939ad42a2439838714bf415/src/server/game/Handlers/CharacterHandler.cpp#L855). The module paths and exact module pin above were read from the matching local checkout. The matching live inventory was rechecked read-only.

## Bounded native handoff

The [executor contract](TRADE-EXECUTOR-CONTRACT.md) already specifies the proposed wire surface and acceptance cases. Keep that small native adapter separate from the marketplace business logic. It needs:

1. Versioned, read-only capability and owner-scoped asset preview, with real refusal reasons.
2. Per-character native admission/exclusion covering human login/loading, disconnect/headless control and pending saves; explicit acknowledgment before external ownership/state changes.
3. Exact Epic item reserve/deliver/return preserving GUID and complete state; copper debit/credit respecting the actual cap; same-GUID whole-character ownership/cache/count updates. Unsupported assets/states must be refused without mutation.
4. Durable operation ID plus canonical payload, reserve/commit/return/status and exactly one terminal asset disposition across retries, timeouts and native restart. Definitive rejection is different from unknown/not_found.

The native task should settle the actual API/schema and provide its source/image pin and tests. The portal must adapt to that implemented contract, not call illustrative commands as if they already existed. Existing tracked bot-save machinery may be reusable internally; its human-session restriction must not be bypassed by relabeling humans as bots.

The portal keeps the EF marketplace, SHARD holds/ledger, prices, expiry, audit, worker and UI. No Azure service or extra permanent portal container is needed. Native activation follows real reserve/sale/return tests with representative items, gold and characters, including concurrent login and lost-reply recovery. Impeccable hooks are enabled/wired; final player/admin UI verification follows the existing three-template, five-locale surface contract.

## Authorization boundary

The user has repeatedly prohibited native core/module edits in this Web/Functions session. Completing the missing native adapter therefore requires a separate server session, or an explicit narrow exception before this session edits/rebuilds any native source. No native transfer is enabled on the strength of the current UI request alone. The deployed portal candidate remains unchanged until that boundary is resolved.

## Queued follow-up

After complete Trade: public recommended-addons page, offering the owner's latest published Stable and RC assets from public repositories only, with an in-host Functions refresh worker. This is queued, not a substitute for completing Trade.

The user confirmed that native code stays in a separate session. The concrete handoff is [mod-portal-trade implementation plan](plan/NATIVE-TRADE-MODULE.md); other portal features continue independently.
