# Warmane full character transfer — completion plan

Status: design baseline, 2026-12-20. The [portal intake/review stage](../MIGRATION-EVIDENCE.md) is being implemented separately; the [Exporter Addon](TRANSFER-ADDON-HANDOFF.md) is explicitly deferred. Native execution is a separate server-session prerequisite. The remainder preserves the original planning scope.

Original plan status: planning only, 2026-12-20. No addon, portal feature, native module, schema, live configuration or deployment is changed by this plan. The currently deployed portal remains the [discovery/preparation phase](../CHARACTER-LIFECYCLE.md).

## Accepted decisions and scope

- The collector runs in the **applicant's own ordinary Warmane client**. No operator-controlled Warmane witness client is required; that earlier proposal was rejected.
- A dedicated transfer addon collects in-game data and exports a bounded package. The player uploads/pastes it into the portal, which validates it before creating an import plan.
- The addon guides the player through required collection steps, then asks for a separate export password and confirmation. The exported package is actually password-encrypted; the same password is required at import.
- This product uses **only original WotLK 3.3.5a capabilities**: stock Lua 5.1 and stock game APIs. No ElvUI, DataStore, LuaJIT, WrathClassicAPI, injected/native extension, desktop helper or modified client is a runtime requirement. This explicit task constraint supersedes the general preference for optional extended APIs.
- Significant addon obfuscation was requested as a deterrent. It is recorded as a packaging decision under discussion, not as evidence authenticity or an implemented protection. The policy/public-source concerns below must be addressed before choosing that direction.
- Required transfer scope includes completed and active quests, achievements, combat pets, companions, mounts and inventory. Inventory means equipment, carried bags/items, personal bank and keyring; exact instances and container relationships matter. Existing level, skills, spells, professions/recipes, talents and Glyphs must also be represented by an explicit capability map.
- **An admin reviews packages containing data that public sources cannot verify.** Approval permits automatic execution of the frozen plan; it does not turn applicant-reported data into provider-authenticated facts. Inventory/bank make this a real admin step for most complete transfers, not an exceptional screen that ordinary full requests bypass.
- Only a newly created destination character is allowed. The authenticated portal/WotLK account owns it. The Warmane source remains unchanged.
- No SHARD charge, paid service or currency conversion is introduced. Gold/currencies, mailbox, AH listings, guild bank, guild/Arena membership, raid binds and account privileges are separate scope decisions, not silently included in inventory. Never copy GM rights or account credentials.
- Web → Functions → native SOAP remains the boundary. Keep the existing two portal containers, separate EF/MySQL portal database and existing stack/network. Addon and native module implementation belong to their respective development sessions; native source is not edited here.

This document supersedes the earlier witness-client recommendation and gear-only initial transfer scope in [the original analysis](WARMANE-MIGRATION.md). Its useful source/receipt safeguards remain, with the trust model refined below.

## What “verified” means

| Classification | Meaning | Admission rule |
| --- | --- | --- |
| Public-source corroborated | Functions independently observed the matching public Warmane value | Can satisfy the corresponding automatic check |
| Applicant reported | Addon package has a valid structure and passes local consistency checks | Requires the configured admin review before effects |
| Admin accepted | A named GM accepted specified reported fields/identity for an exact plan | May proceed, retaining this provenance permanently |
| Missing / stale / inconsistent | Collection is incomplete, ambiguous or conflicts with another source | Recollect, resolve or reject; never silently treat as an empty collection |

An addon export, its checksum and a challenge value are not a Warmane attestation. The player's machine controls the file. A checksum identifies content and detects changed content; it is not proof of possession. An embedded addon secret or a player-side signature would not fix this trust boundary and is not part of the design.

A source GUID collected by the addon is also applicant reported until independently corroborated. The ledger can strictly prevent duplicate execution for an accepted canonical source key and request. It cannot alone prove that every changed name/GUID package describes a different real Warmane character. Source aliases and similarity warnings help review; they never become an automatic identity proof. Manual identity acceptance must be shown and audited as such. If independent source identity later becomes available, add an adapter without rewriting earlier decisions as verified.

### Current source observations

The provider's [historical API announcement](https://forum.warmane.com/showthread.php?t=307869) describes GET-only summary/achievement routes; it is not a present availability guarantee. Its reader-posted get-by-ID examples are requests, not implemented identity APIs.

Normal bounded public GETs on 2026-12-20, one request per endpoint and no credentials, observed:

- The existing Dojun/Icecrown summary fixture has equipment ItemIDs, summary talent totals and profession skill values; no stable character GUID in that fixture.
- [Character HTML](https://armory.warmane.com/character/Dojun/Icecrown/summary): HTTP 200, 31,993 bytes. No character-ID/GUID hint matched the inspected patterns. Model/gem-related markup exists, but that alone does not establish a validated gem/enchant or identity contract.
- [Achievement API](https://armory.warmane.com/api/character/Dojun/Icecrown/achievements): HTTP 200 with a zero-byte body. This is unavailable evidence, not proof of zero achievements.
- Public guild summary: HTTP 200; the inspected roster row schema contains identity/class/level/profession summary fields, with no stable character GUID. No source identity guarantee was demonstrated.
- The [current realm information page](https://www.warmane.com/information) lists Icecrown, Lordaeron, Blackrock and Onyxia under Wrath. Revalidate each admitted realm's contract; one realm fixture does not certify the others.

No live source change challenge, source rename test or character import has been performed. Public equipment-change verification is a capability to test, not an already working ownership verifier.

## Player and admin journey

1. **Start in the portal.** Select the destination realm and Warmane source. Functions issues a short-lived request/capture code bound to the signed-in account and source realm/name. Capture code binds a session; it does not authenticate exported values.
2. **Collect in-game.** Enter the code in the transfer addon. A checklist guides the player through quest history, achievements, bags/bank, learned collections and any combat-pet/stable steps. Only the current source character is collected.
3. **Password-protected export and upload.** After collection is complete, the player sets and confirms a separate export password. Export an authenticated encrypted envelope, not plaintext JSON. Upload/paste it and enter the same password in the portal. The ordinary addon uses stock Lua APIs and its own SavedVariables; arbitrary HTTP/file writing and a desktop crypto helper are not assumed. Wrong password or failed authentication cannot produce a partial import.
4. **Validate and corroborate.** Functions validates package/version/identity binding, completeness and local content compatibility, fetches admitted public evidence and builds a per-section comparison. Unavailable public data stays unknown.
5. **Preview.** Show the new character, exact sections/counts, exclusions or unresolved fields, and destination compatibility. The player confirms the exact plan. A required unsupported section blocks a complete import instead of being silently dropped.
6. **Admin review where required.** Show public matches, reported-only sections, identity confidence, contradictions and previous source claims. GM approves or rejects the exact snapshot/plan/policy revision and scope. Reasons remain optional; the structured decision, actor and time are mandatory. Editing data or material policy/plan changes invalidate both confirmation and approval.
7. **Execute automatically.** Admission reserves source/quota and a durable job. Native staging creates a new, non-playable target and applies the approved plan. The portal reports progress and reconciles ambiguous outcomes.
8. **Publish once.** Only a matching durable native completion receipt makes the character available and the source claim consumed. Link the destination Armory and retain a transfer manifest. A restart reloads progress; it does not make another character.

```mermaid
flowchart LR
  A[Portal request] --> B[Player addon collection]
  B --> C[Export upload]
  C --> D[Validation and public corroboration]
  D --> E[Player confirms frozen preview]
  E --> F{Reported or unresolved trust?}
  F -->|Reported fields| G[GM review of exact plan]
  F -->|All required proofs pass| H[Reserve source and quota]
  G -->|Approved| H
  G -->|Rejected| R[Rejected, no effect]
  D -->|Missing or incompatible| X[Recollect or resolve]
  H --> I[Native staging and apply]
  I --> J[Durable receipt and publish]
  I -->|Uncertain result| K[Reconcile same job]
  K --> J
```

## Transfer addon and collection contract

Proposed independent product: `Mortoizes_CharacterTransfer`, original WotLK 3.3.5a / Interface 30300 / stock Lua 5.1 only. No ElvUI/DataStore installation or optional extended-client API path. The sole client acceptance baseline is the ordinary supported 3.3.5a client, including its stock bit library. Standalone Lua functional tests do not replace that client acceptance.

Our maintained DataStore already demonstrates completed-quest queries, achievement collection, containers and companion/mount enumeration. Its reviewed stock-API patterns are design references, not addon dependencies or optional capture providers. Do not copy foreign SavedVariables, take over InspectData's inspect queue, or export stale alt records as current evidence. Existing DataStore_Pets covers CRITTER/MOUNT; that is not a Hunter-stable collector. Reused licensed code keeps its license and attribution.

### Guided collection and export

The wizard presents the next necessary action, a reason, observed progress and a completion state. Opening a window is not proof that its data finished loading. It waits for the relevant stock event/cache response and checks the current character/capture generation before marking a section complete.

| Step | Player action / completion condition |
| --- | --- |
| Identity | Confirm the current character and paste the portal capture code; source realm/name/GUID remain visible |
| Quest history and log | Run the supported completed-quest query and await its response; collect active objectives. Request a window only when the tested stock collector needs it |
| Achievements | Collect the admitted IDs/criteria in bounded batches; show counts and unresolved entries, not a blocking full scan |
| Inventory and bank | Scan equipment/bags/keyring; ask the player to open the personal bank and wait for its current contents/bags |
| Professions and builds | Guide through required profession windows/filters. Read supported spec/Glyph data without requiring an unnecessary paid respec or spec switch |
| Mounts and companions | Collect learned entries through stock companion APIs; distinguish an empty list from an unavailable collection |
| Combat pets | Guide applicable Classes through active pet/stable collection and any actually necessary player-performed pet changes; unknown pets remain incomplete |
| Final check | List complete/incomplete sections and counts. Freeze one exact payload; relevant changes require a refreshed section/payload |
| Password and encryption | Separate masked password + confirmation, optional reveal, progress and cancellation; no source/target account password reuse requirement |
| Save and import | Report encrypted package ready separately from file saved. Copy bounded output or save through ordinary SavedVariables persistence, then guide to the matching portal import |

The addon does not automatically operate bank/stable/profession gameplay controls. Cancel, logout/reload or source changes have explicit outcomes. Raw collection and password stay out of SavedVariables; a reload before an encrypted export is ready requires recollection. Only the encrypted envelope and safe operational metadata may persist.

Each section carries schema version, source GUID/name/realm binding, capture generation, observed time, expected/observed counts, completeness and errors. States include not_started, collecting, complete, not_applicable, stale and failed. Complete-empty is distinct from an unopened bank or unavailable API. Only a genuine inapplicable Class feature can be not_applicable.

Collection is incremental and bounded, with progress and cancel controls. Large achievement criteria/quest scans yield between batches. Source/realm/logout/reload changes invalidate the capture session; relevant inventory/quest/achievement/pet events invalidate affected snapshots. Export requires compatible current sections. No large scan occurs automatically on every login or frame.

| Section | Exported data and collection requirement | Native import rule / open capability |
| --- | --- | --- |
| Character | Declared source GUID, canonical realm/name, Class/race/gender/level; supported appearance fields | Validate local Class/race/level; missing appearance is an explicit choice, never invented as a faithful copy |
| Equipment and inventory | Bag/slot/container graph, ItemID, quantity, observed item-string instance fields, binding and other supported state | Allocate new destination item GUIDs; preserve supported instance properties; reject invalid stack, owner, bag cycle, unique-equipped or class/faction combinations |
| Personal bank and keyring | Current bank-open observation, owned bank bags/slots and contents; legacy keyring support | Unopened/stale bank is incomplete, not empty. Guild bank is outside personal ownership |
| Completed quests | Fresh server query then completed quest IDs; classify repeatable/reset state using local definitions | Import history without replaying XP/gold/item/spell rewards. The API does not provide full historical completion timestamps |
| Active quests | Quest IDs, complete flags and observed objectives; actual counters when reliably available | Preserve supported progress. Localized text-only objectives and timed/reset state need validated adapters; unresolved required progress blocks the section |
| Achievements and criteria | Completed IDs, available completion date, criterion IDs/quantities and partial progress | Preserve character progress without issuing reward mail/items twice; distinguish imported realm-first history from destination realm-first rights/announcements |
| Mounts and companions | Known learned spell/creature IDs from MOUNT/CRITTER enumeration | Learn validated destination-compatible entries once; do not create an inventory item and also replay the learning reward |
| Hunter/combat pets | Active and stabled pet roster, species/model identity where observed, name/level, supported talents/spells and persistent state | Stable visit and potentially player-guided activation of each pet required. A family/icon alone is insufficient to identify species; allocate new destination pet identifiers |
| Skills/professions/recipes | Exact observed ranks/skill and learned recipe IDs | General import must preserve values such as 436. Existing profession API1 fixed450 behavior is not an exact importer |
| Spells/talents/Glyphs | Learned valid spells, actual spec groups/builds and Glyphs where supported | Validate Class/level/DBC and points. Summary talent totals cannot reconstruct a build; exclude temporary/GM spells |

Useful legacy references: [quest history](https://warcraft.wiki.gg/wiki/API_GetQuestsCompleted), [quest-query event](https://addonstudio.org/wiki/WoW%3AAPI_QueryQuestsCompleted), [quest objectives](https://warcraft.wiki.gg/wiki/API_GetQuestLogLeaderBoard), [companions](https://warcraft.wiki.gg/wiki/API_GetCompanionInfo), [item-string history](https://warcraft.wiki.gg/wiki/ItemLink/Archive). Modern additions on these pages are not automatically 3.3.5 capabilities. Item-string uniqueID is not assumed to be a stable item database GUID.

Exact item fidelity is not established by an ItemID/link alone. Binding, charges, durability, expiry and other instance properties need their own capture/support evidence. Unknown properties cannot silently become full charges, full durability or a different binding state. Any proposed normalization is an explicitly revised preview requiring approval; unsupported mandatory preservation remains blocked.

### Password-encrypted package and intake

The plaintext inside the encryption envelope is versioned JSON with request/capture identity, source identity, stock capabilities, sections and diagnostics. Proposed initial decoded limit: 4 MiB, depth 16, strict section/row/string limits derived from reviewed WotLK fixtures. Encoded/encrypted upload limits account for envelope/Base64 overhead separately. No executable Lua, runtime types, arbitrary archives/URLs or credential fields. Compression, if later needed, has explicit decoded-size limits and uses established libraries.

Requirements for the encryption profile:

- Use established authenticated encryption or a reviewed Encrypt-then-MAC construction, with a password KDF and separate keys where required. No proprietary cipher, embedded addon secret or encoding presented as encryption. The final wire profile is not selected merely because a library exposes an encrypt(password, text) helper.
- A stock-Lua feasibility candidate is a reviewed pure-Lua implementation of AES-256-CBC + HMAC-SHA-256, with PBKDF2-HMAC-SHA-256 key derivation. This is a candidate for functional/library review, not an accepted production cryptographic implementation. Prefer an established authenticated-encryption library/profile if actual stock-client support can be demonstrated. Never silently negotiate a weaker suite.
- The original game APIs are not assumed to provide a cryptographic random-byte API. A proposed source of salt/IV/other required randomness is a fresh Functions-issued export ticket, copied via the portal. Do not use game timestamps, character attributes or math.random as the security randomness source.
- The entropy/ticket lifecycle is an explicit feasibility gate: each new payload needs fresh parameters; ticket reuse, interrupted export, client restart and repeated copy must be handled without encrypting different payloads under reused parameters. One possible exchange freezes the payload first, submits its digest as an export intent, and binds the returned ticket to those exact bytes. This exchange requires review and interoperability tests; it is not a newly invented replacement cipher or an already validated protocol.
- KDF parameters, suite/version and lengths have strict approved bounds. The stock-client cost/memory/UI budget must be demonstrated without silently lowering the security profile. Password encoding is specified identically in Lua and .NET, with no undocumented trimming/normalization.
- The envelope authenticates its relevant metadata and ciphertext. Import verifies the envelope before parsing/decompressing its contents. Wrong password or a damaged envelope returns a safe failure; no partial fields become usable evidence.
- The export password is supplied again at import over the existing protected session, never through a URL. Do not log, persist, mail or store it in browser storage, SavedVariables, evidence or receipts. Clear UI values/references after use; Lua string garbage collection is not a guaranteed secure-memory erasure facility.
- If a password is lost before successful unlock, create a fresh export with a fresh ticket/password. There is no password-reset backdoor for that encrypted file. The same saved ciphertext may be copied again; a changed package is a new export.

Stock Lua has no arbitrary file/network API. Large output should not require rendering megabytes into an EditBox. A primary file route can persist **one armored encrypted string** as this addon's own SavedVariable through normal UI reload/logout. The portal may extract it with a narrowly specified declarative wrapper parser that accepts only that expected scalar and bounded ciphertext, never by executing Lua. Direct pasted armored ciphertext is another transport. Plaintext JSON export/import is not a fallback for this feature.

After the owner successfully unlocks and validates the package, store the private canonical snapshot under the portal's existing server-managed at-rest encryption for later GM review and background execution. Keep the original encrypted envelope as bounded evidence. The background worker/admin does not need the player's export password; their access is governed by portal authorization. This is therefore not a promise that the operator cannot access the reviewed character data.

The password protects package confidentiality and authenticated packaging. Because the player knows it and controls the client, it does not attest that exported possessions/progress are true. Public-source corroboration, GM acceptance and both ledgers remain mandatory under the accepted policy.

References: [OWASP cryptographic storage](https://cheatsheetseries.owasp.org/cheatsheets/Cryptographic_Storage_Cheat_Sheet.html), [stock Lua/bit-library boundary](https://warcraft.wiki.gg/wiki/Lua_functions). [Lua Lockbox](https://github.com/somesocks/lua-lockbox) and [aeslua](https://github.com/bighil/aeslua) demonstrate pure-Lua primitives, not an approved ready-made exporter: compatibility, packaging, maintenance/license, KDF/randomness handling, responsiveness and .NET interoperability still need acceptance.

Keep raw-file digest, normalized snapshot digest and frozen plan digest distinct. Functions computes these from the received/canonical data; it does not trust a digest supplied by the addon. A different nonce/timestamp makes a different file without making a different source character. Source passwords, cookies, OTP secrets and unrelated account/alt data are never collected. UI labels and error text use localization catalogs; WoW identifiers and names retain their canonical form.

### Requested obfuscation and release constraints

Significant obfuscation is a requested deterrence layer, not a trust or cryptographic boundary. This plan does not select a bytecode packer, encrypted code loader, virtual machine or native extension. Shipping readable source remains necessary under the existing publication workflow unless that product policy is explicitly changed; obfuscating one artifact would not make public source a secret.

There is a concrete policy issue: Blizzard's published [UI Add-On Development Policy](https://us.forums.blizzard.com/en/wow/t/ui-add-on-development-policy/24534/1), point 2, requires visible code and prohibits hiding/obfuscating addon code. This is a statement of that published policy, not a determination that Warmane has granted or denied a separate exception. Do not claim that a private target realm automatically resolves the source-platform/distribution policy.

Recommendation: keep intentional heavy obfuscation unapproved as the default packaging direction and put the authoritative checks in Functions/native code. Preserve source, licenses, reproducible artifact/version identity, diagnostics and the stock-client performance budget. A package manifest or client-reported self-check is useful for delivery/diagnostics, not proof that an unmodified addon ran or that its data is authentic. Password-encrypting the user's exported data is a separate requirement from hiding executable addon code.

## Public control check without an operator client

A proposed optional Armory challenge first records a baseline, then requests a reversible change to explicitly selected equipped ItemIDs, observes the expected changed multiset through Functions, and finally observes restoration of the original set. Do not rely on undocumented equipment array order or confuse duplicate rings/trinkets with slot identity.

Bind the challenge to one account/request/source, allow only one active control challenge for that source, expire it and bound retries/provider polling. Provider caches, missing timestamps, change propagation and HTML/empty/error responses need a real test. Never label the capture code alone as control proof. The code only correlates the addon session.

If the live transition cannot be demonstrated, control verification stays unresolved and the configured GM path is required. Even a demonstrated gear transition proves control at that time, not the authenticity of hidden bank/quest/pet claims or an independently stable GUID. It therefore does not bypass the accepted review rule.

## Two durable ledgers, with different jobs

### Global source claim — has this source already been imported?

Canonical accepted key: provider + source realm namespace + source GUID, as strings. It is unique across portal accounts **and all destination realms**, not just within one user's list. Store GUID provenance/manual acceptance, name aliases, owning request, target realm/account/GUID, state, revisions and receipt reference. Namespace changes/realm merges require explicit mapping; restart does not invent a fresh namespace.

States: reserved, consumed, uncertain, released_after_no_effect. Completed claims retain a minimal tombstone even after export cleanup, destination deletion, account transfer or Trade sale. Do not reset a consumed claim because the character was deleted. Re-exporting the source under another request/file digest does not create another allowance. Conflicting claimed identities and suspicious aliases go to review; no similarity fingerprint is treated as an infallible identity.

Reserve the source claim, target-account quota and job in one portal transaction. Cancellation releases a reservation only after definitive native no-effect proof. Timeout, lost response, stale worker lease or target outage retain it. Manual duplicate override, if offered, is separately privileged and visibly abandons the normal one-transfer rule; it must not be a routine Retry button.

### Native import receipt — what did this job already apply?

Native records bind request/claim/source key, plan digest, target GUID and per-component progress. Stable per-snapshot record keys map source slots/items/pets to newly allocated target IDs. Repeat identical requests return their original result; changed content conflicts. A completed component is verified/reconciled, not granted again. Quest/achievement reward suppression prevents cross-component duplication as well as repeated commands.

Functions stores a safe progress projection and the durable native receipt. It never infers completion from SOAP HTTP 200 or text saying accepted. Unknown effect means status/reconciliation for the same operation ID, not a new import. A portal DB restore must keep admission closed until claims reconcile with native receipts from all affected destination realms. Image rollback retains additive ledgers; restoring an older DB is a coordinated recovery task.

## Native importer handoff — separate server session

Proposed module: `mod-character-migration` (name/prefix not final). Its published contract is authoritative before Functions invokes it. General FF/Store/profession command loops and arbitrary character dumps do not meet the full import semantics.

| Proposed action | Required semantics |
| --- | --- |
| capabilities | API/schema/module/core revision; section/property support, size/chunk limits, suppression, quarantine and durable receipt capabilities |
| begin / append | Allocate bounded persistent staging for one request/manifest; idempotent numbered chunks with content conflicts rejected |
| validate | Resolve the complete typed plan against local content, destination account/name/capacity and other jobs; no playable character or rewards |
| commit | Execute exactly the confirmed/approved plan and source claim against the expected destination account; create only a new GUID |
| status / receipt | Durable stage/component/result/target mapping and typed failure or no-effect status, with bounded progress output |
| cancel | Cancel-before-effect, or retain staging/admission until native cleanup is proved; never claim optimistic cancellation after dispatch |
| receipts / reconciliation | Bounded lookup/enumeration sufficient to recover portal claims after a restore without new grants |

Bulk transfer is a protocol requirement: the full package must not be one enormous SOAP/chat command. Prefer advertised, bounded staging chunks over the existing authenticated private SOAP channel; validate the real gSOAP/parser/world-thread limits and benchmark payload/time. Compression is optional after bounded decoding is proven. The module owns its native staging/effect tables; portal EF migrations never create native tables and Functions never performs arbitrary character SQL writes.

Native acceptance must cover:

- A new target remains excluded from character enumeration, login and Playerbot/headless admission until ready; an offline SQL bit is insufficient. Crash recovery runs before admitting affected targets.
- Native account/name/capacity checks coordinate with real client creation/login and delayed callbacks. CharacterCache, realm/account counts and owner associations agree before publication.
- Import context coordinates with FF Prepare/Apply, queued profession/Trade jobs, starter kits and creation/login hooks. A pending FF reservation must not consume or overwrite the imported character. Native staging is not a human world-entry reward event.
- Apply valid item ownership/container graphs, pet owners, spells/skills/builds, quests and achievements using reviewed native integration. New item/pet GUIDs map explicitly; source identifiers are not copied as destination primary keys.
- Completed quest/achievement import must suppress replayed XP, gold, items, spell rewards, reward mail and realm-first side effects. Preserve explicitly imported learned rewards/history once. Recomputed derived state must not issue those rewards again.
- Use one transaction for state plus its receipt where supported. Otherwise persistent, non-playable staging and idempotent component application must survive every boundary; partial data cannot become a playable character. Any external side effect must be accounted for before a no-effect cancellation is possible.
- A final receipt is durable and binds source/claim/request/account/target/plan. Publication occurs only after data, cache and count consistency. Portal failure after native completion does not trigger a second creation.

Whether a companion core adapter is needed is for the native implementation to prove. No core/module change is authorized by this planning document.

## Portal persistence, review and UI

Extend the existing migration request/policy records with immutable package/section snapshots, proof observations, review decisions, preview/plan revisions, global source claims, durable jobs and native receipt projections. Scope every read/write to the WotLK account or current realm GM. Add EF migrations only when implementation starts.

Admin settings separate discovery, admission, execution pause and reconciliation. Configure allowed source realms, compatible content, required sections, review policy, account allowance, capture expiry and evidence retention. Full named scope is the default target; a narrower optional product tier is labelled partial and cannot masquerade as full transfer. Proposed retention: original password-encrypted envelope 7 days after terminal state, server-encrypted approved snapshot/proof 30 days, minimal claim/receipt tombstones long term; show the policy before upload. Export passwords are not a retained field.

Player flow becomes Source → Addon checklist/export → Validation/preview → Admin review if needed → Import progress/result. The admin grid shows source identity confidence, account, realm, required review sections, claim conflicts and selected job details. Each section shows collected, incomplete, corroborated, reported, admin accepted, blocked, applying or completed with counts and reasons. Required bank/stable steps have one clear recovery action. No mandatory free-text reason or separate quote button.

Reuse the existing authenticated shell, item tooltips, five locale catalogs, three templates and paged SQL grids. Confirmation/actions use current server eligibility, never a browser-only decision. Planning diagrams are not UI acceptance; actual implementation gets its own Impeccable review.

The browser receives section summaries and bounded pages, not thousands of quest/achievement/item rows or the full export on every render. Detailed data is loaded only for the selected section/page. Uploaded inventory, source GUIDs, evidence and review records remain owner/GM-only; public Armory projections never expose the migration package or bank.

## Work packages and acceptance before activation

1. **Read-only collection and encrypted-export feasibility:** ordinary stock 3.3.5a client fixtures for quests, achievement criteria, item instances/bank/keyring and every combat-pet/stable case. Demonstrate complete/empty/unavailable distinctly, invalidation and bounded scan cost. Separately prove the selected password format's Lua/.NET functional interoperability, approved randomness/ticket lifecycle, password handling, bounded file wrapper and responsive operation with no extended-client dependencies. No weakening/fallback on failure. User drives the client; no current native gameplay acceptance is claimed.
2. **Source corroboration spike:** versioned fixtures per admitted realm; test reversible Armory transitions, cache delay, duplicate ItemIDs, HTTP 200 empty/error, rate limit, rename and declared GUID ambiguity. Record which fields remain GM-reviewed.
3. **Native importer in the separate server session:** publish the typed bulk/capability/receipt contract; prove quarantine, all required sections, reward suppression and crash recovery on disposable accounts/realm.
4. **Addon and portal implementation:** separate addon product, versioned JSON, guided capture, EF claim/job/review records, exact-plan confirmation and reconciliation. No secret embedded in the addon.
5. **End-to-end isolated acceptance:** known source fixture → addon package → visible comparison → GM approval where needed → one playable new destination. Compare all required records and mappings; verify source unchanged and that rejecting/retrying does not grant anything extra.
6. **Controlled operator activation:** missing mandatory capabilities block admission; take coordinated backups and publish/deploy only through their normal accepted workflows. No activation or deployment occurs in this planning task.

Required failure tests include wrong export password, envelope/header alteration, unsupported suite/parameters, ticket reuse/restart, file-wrapper code rejection and password persistence/logging; repeat export/new request/different target realm/account; changed name/declared GUID; reused capture code; modified file after approval; missing/unopened bank; stale mixed-character sections; localized/ambiguous quest progress; unsupported custom item/spell/quest/pet; closed stable; stack/bag/unique-equipped conflicts; double quest/achievement rewards; pending FF reservation; target name/capacity race; crash before/after each native component/publication/receipt; lost response; cancel versus commit; database restore with missing claims; target deletion/Trade transfer after completion; inaccessible realm during reconciliation and privacy leakage. An unsupported required record blocks or awaits an explicitly revised plan; it is not silently discarded.

## Remaining decisions and engineering proofs

The source-client collector and GM review rule are selected. No operator witness client is planned. Still settle scope for gold/currencies and external mail/AH assets separately if desired. Completed quest history, active quests, achievements, pets/mounts and personal inventory/bank stay in the required design.

The guided wizard, password-encrypted export and stock-only client constraint are selected. The actual reviewed encryption profile/library, randomness/ticket lifecycle and client cost remain technical acceptance gates. Requested heavy obfuscation remains a disputed packaging choice with the explicit policy/public-source constraints above; it is not recorded as an accepted security guarantee.

Before implementation estimates or automatic activation can be promised, the collection spike must establish the exact legacy fields for pet species/state, active/timed/reset quest progress and item instance properties. The native session must prove complete import plus receipt/publication consistency. Manual acceptance handles trust; it cannot manufacture missing data or make an unsupported native write safe.
