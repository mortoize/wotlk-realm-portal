# Verified Warmane character migration

Status: analysis and proposed design, 2026-12-20. No migration feature, verifier, addon, native command, schema migration or configuration change is implemented by this document. Server/core/module work remains a separate session. The implemented native interface, once available, will supersede proposed command syntax here.

**Later user decisions:** [Full transfer completion plan](WARMANE-FULL-TRANSFER.md) supersedes this document's operator-witness recommendation and gear-only first scope. The collector runs in the applicant's client; quests, achievements, pets, mounts and inventory/bank are required. Packages with publicly unverifiable data receive GM review. The earlier options below remain historical analysis, not selected requirements.

## Accepted product decisions

The first implemented portal preparation phase is documented in [Character lifecycle](../CHARACTER-LIFECYCLE.md). It does not satisfy the source-verifier or native-creation gates below.

- An admin can enable/disable the feature and configure source/target realms and migration rules. Default: disabled; missing prerequisites guide the admin through setup.
- Successful source-character verification leads to automatic processing under the configured policy. An admin does not approve every ordinary request. Unverified requests never become automatically eligible.
- Only a newly created target character is permitted. Existing characters are never selected, overwritten or merged, including an apparently unused level 1 character.
- The destination owner is the signed-in WotLK account, which is also the portal account. No separate linked web identity or Warmane account password is introduced.
- This is a verified recreation on the destination. The source character remains at Warmane; the portal has no source deletion authority.
- Armory and a helper can supply different evidence. Their presence does not make every exported field trustworthy.

The recommended first implementation supports a verified baseline plus permitted equipped gear. Exact bags, bank, gold and all character history are outside its automatic scope. The preview states that boundary before submission.

## Observed source capabilities

The [historical Warmane staff announcement](https://forum.warmane.com/showthread.php?t=307869) describes GET-only character summary/achievement endpoints. It is historical discovery material, not a current versioned service contract. The [2023 community feedback](https://forum.warmane.com/showthread.php?t=463405) reports numeric strings/nulls, inconsistent wrappers and JSON errors with HTTP 200; it is community evidence rather than a provider guarantee.

A bounded, normal HTTPS GET of the [public example summary](https://armory.warmane.com/api/character/Dojun/Icecrown/summary) succeeded on 2026-12-20 at 08:57Z with HTTP 200, application/json, 1,485 bytes. The example is a public discovery fixture, not a migration applicant or proof of ownership. No credentials, challenge bypass or high-volume scraping were used. Its observed schema was:

| Field | Observation | Consequence |
| --- | --- | --- |
| name, realm, online | Strings and boolean | Match the requested canonical identity; public online state is only an observation |
| level | Numeric string | Parse a bounded integer, never a culture-dependent number |
| race, class, gender, faction | Canonical strings; separate race/class masks | Map explicitly to local WotLK IDs; masks are not race/class IDs |
| equipment |16 entries with name, numeric-string ItemID and empty transmog | No observed slot, instance identity, random properties, gems or enchants; array order is not a documented slot contract |
| talents | Two tree names and three point totals each | This does not describe exact talent allocation, active spec or glyphs |
| professions | Engineering436, Skinning450 | Observed skill values, no recipe list or complete specialization proof |
| achievements | Summary points only | Points are not individual earned achievements |
| stable source identity | No character GUID, birth marker or source account ID in this response | Name/realm alone cannot prevent repeat migration after rename |

Absence from this one response is an unverified capability, not proof that every Warmane endpoint lacks it. Before implementation, collect versioned fixtures for each admitted realm and additional endpoint; enable only fields actually validated. Missing, null, zero and unsupported remain distinct.

The [official realm information](https://www.warmane.com/information) listed Icecrown, Lordaeron, Blackrock and Onyxia under Wrath when checked. Use a configured allowlist with a checked expansion/data-version capability; do not assume a realm name permanently means3.3.5a or that Blackrock has the same progression rules as the others.

## Ownership verification

Maintain two separate records: **control proof** establishes access to the source character at verification time; **data evidence** establishes which rewards can be recreated. Neither proves legal ownership or exclusivity. A borrowed character can answer a challenge too; durable one-migration-per-source rules remain necessary.

### Armory adapter

Functions fetches the provider endpoint itself. The player supplies source realm/name, never an arbitrary URL or browser-downloaded JSON as authoritative Armory data. Fixed HTTPS host/path templates, encoded names, bounded JSON, timeouts, caching and provider backoff prevent a user-driven crawler. Redirects to other hosts, HTML/challenge pages, schema errors and HTTP 200 error objects produce a recoverable unavailable state, not an empty character.

Armory supports discovery, preview and corroboration. A random equipment-change challenge could demonstrate control only after a fresh baseline, unpredictable requested change and a later server-observed transition. It must handle slot ambiguity, delayed caches, already-satisfied challenges and restoration of the original gear. It does not solve stable identity in the observed summary. Consequently **Armory-only automatic migration stays unavailable until both control proof and stable identity are demonstrated by a tested provider capability**. Screenshots, a typed name, achievement totals and a matching uploaded file do not satisfy that gate.

If Warmane later exposes an authenticated character-control API, add a provider adapter using its documented authorization. Do not collect Warmane passwords, session cookies, client tokens or mailbox access to simulate such an API.

### Recommended helper path: trusted observer

A player-side read-only addon can collect optional data and explain the challenge, but the player's machine and its export are untrusted. Signing an export on that machine does not turn its contents into source-server evidence.

The proposed stronger path uses an operator-controlled ordinary Warmane client as a witness, paired with a small local helper and a verifier identity accepted by Functions:

1. Functions creates a short-lived, single-use challenge bound to portal account, provider, source realm/name and request. Proposed lifetime: 10 minutes; the challenge value is generated with the platform's established secure random API and is absent from ordinary logs.
2. The player sends the challenge from the source character to the configured witness using normal in-game interaction. The witness records the server-relayed sender and event, rather than accepting a pasted chat log.
3. In the proposed legacy path, an ordinary party relationship also lets the trusted client read the sender's UnitGUID and canonical name using supported game APIs. It must prove that the party unit and challenge sender are the same player on the configured realm. GUID availability/format, name normalization, same-faction restrictions, range and reconnect behavior require a real3.3.5a capability test. A whisper name alone is insufficient.
4. The paired helper sends the observation to Functions through an authenticated, revocable verifier identity. Transport/authentication uses established libraries. The client selected by the operator is the trust boundary; an applicant's own helper cannot enroll itself as a trusted verifier.
5. Functions atomically consumes the challenge, binds the observed stable source identity and captures fresh authoritative Armory data. A mismatch, expired challenge, replay or missing stable identity blocks automatic processing.

This is a proposed protocol, not an existing deployed service. It needs one usable witness per required realm/faction unless the tested game interaction supports more. A family server may run that helper on an operator workstation only when migrations are offered. It is an optional dependency for this verification mode, not a mandatory third portal container or a Windows GUI inside Functions. When unavailable, the UI says verification is waiting; it never silently weakens the check. The destination submission remains automatic after successful verification, without per-request GM approval.

Use only normal client/addon APIs and user interactions. No credential sharing, memory inspection, packet interception or protected-action automation is required. Source-side collection and publication belong to a separate addon/helper task after this protocol is proven.

A control proof does not authorize every field returned for the same name. The observed Armory response has no GUID, and cached data could survive a rename/name reuse. Bind permitted data to the verified stable identity: the trusted observer must corroborate Class/race/level and any copied equipment for that GUID in the verified session, or a tested source endpoint must provide the binding. Uninspectable, inconsistent or stale fields remain excluded/blocked. Including a JSON fingerprint in a challenge does not itself prove that the source server attributes those values to that GUID. This binding is part of the capability spike, not an assumed property of the public API.

## Data policy and preview

Each field has provenance, observation time, raw/canonical value, confidence class and adapter version. Only a permitted, independently verified field can generate an automatic native effect. Player export is supplemental evidence; it never upgrades its own trust level.

| Destination data | Proposed first scope | Validation |
| --- | --- | --- |
| Name | Player chooses a new destination name; source name is a suggested value | Native name rules, reserved/profanity restrictions and atomic availability check |
| Race/Class/gender | Preserve verified canonical values where supported | Explicit mapping and deployed DBC compatibility; no implicit race/faction conversion |
| Level | Preserve verified level within admin/native limits | Exact native capability; current FF preset levels are not arbitrary-level import support |
| Appearance | Player selects where not observed | No fabricated copy of unobserved hair/face/skin data |
| Equipped items | Permitted base ItemIDs only when authoritative and valid | Local item_template/DBC, class/race/faction, uniqueness, legal slot combination, source allowlist and configured iLvl/quality caps |
| Exact equipment slots | Only when observed or deterministically unambiguous | Rings/trinkets/dual wield/2H conflicts need validated placement; do not infer slots from undocumented array order |
| Gems, enchants, random properties | Disabled until independently observed and executable | A base ItemID cannot reproduce an item instance |
| Talents/specs/glyphs | Supported preset selected by player, unless exact allocation becomes verifiable | Three point totals do not reconstruct a build; native Class/level validation is authoritative |
| Professions | Verified skill mapped to an explicitly supported plan | Existing module only supports its published450/450 operations;436 must not silently become450 |
| Recipes | No exact automatic import from an unsigned client export | An admin may explicitly offer a standard recipe package, visibly labelled as a destination benefit |
| Achievements | Only individually verified IDs/dates if execution support is proven | No achievement generation from summary points; exclude realm-first/unsupported IDs by policy |
| Mounts/companions | Only independently evidenced learned spell/item data in a later scope | Local compatibility, ownership and spell checks |
| Bags/bank/mail/gold/currencies/quests/reputation | Excluded from initial automatic copy | Uploaded claims are insufficient; any configured starter benefit is shown separately |
| Guild/Arena team/raid IDs/GM status | Never copied as identity or permissions | Destination permissions come from its own account/security rules |

Migration policy is separate from Store eligibility/pricing. It can reuse local item taxonomy and validation, but enabling a Store item must not silently enable migration rewards. Proposed unsupported-item actions are **block**, **omit with explicit preview**, or **replace with a configured baseline preset**; default is block. ICC/custom items in source gear are evaluated explicitly, not assumed to be compatible or automatically admitted by an FF import.

Preview shows three concise groups: what will be created, what will change/receive a preset, and what cannot be copied. Each excluded/replaced line has a reason. Changes require a fresh preview and player confirmation; a different server plan is never applied behind an old confirmation. WoW names and terms remain English in every locale.

## Admin settings and admission

Proposed `/admin/migrations` has configuration, requests and verifier management. Keep these out of player DTOs. Settings include:

- Feature enabled, admission enabled and execution paused as distinct controls. Missing verified source mode or destination executor blocks enabling admission and links to setup.
- Allowed source/target realms and their data versions; enabled verification modes and verifier assignments; challenge/evidence expiry.
- Level/Class/race rules, item quality/iLvl/source/custom-item rules, excluded fields, preset replacements and explicitly advertised starter benefits.
- One migration per stable source identity, target-account quota and request rate limits. Suggested initial account allowance: 1; admin configurable. No automatic reset of a consumed source claim after destination deletion/transfer.
- Destination account capacity/faction/DK restrictions, ban status, conflicting FF/profession/Trade jobs and required verified destination email. Additional step-up authentication follows the portal security policy.
- Evidence retention and verifier revocation. No actual payment or SHARD debit is introduced by this design; a later priced service would need the existing wallet hold/settlement contract.

Policies are versioned. A request stores exact normalized source snapshot, target intent, policy revision, native plan revision and player confirmation. Recheck proof freshness, current admission and native prerequisites immediately before acceptance/dispatch. A changed policy invalidates an unaccepted preview. Accepted work retains its reviewed plan unless an explicit pre-effect cancellation or execution pause applies; edits do not mutate a running plan.

Unique source claim key: provider + provider realm namespace + stable source GUID. Define canonical GUID conversion only after the actual source format is observed. Renames and transfers must not create another allowance. If identity reuse/realm merge is ambiguous, block automatic eligibility and require an explicit audited exception; never release an old claim merely because a name disappears.

Create the source claim and account quota reservation in the same portal-DB transaction as accepting the request. Release a pending reservation only after definitive no-effect rejection/cancellation. Completed or uncertain native effects retain the claim. Disabling the feature stops new submissions, not reconciliation of dispatched jobs; a hard execution pause is separate and visible.

## Proposed architecture and target executor

Keep the current two containers and original network/MySQL. Web owns rendering and uses typed Functions HTTP contracts. Functions owns policy, proof evaluation, EF records, source adapters and a bounded in-process background worker. Portal storage is the separate portal database. No Service Bus, separate cloud service or game-table EF migrations are required.

Existing `ff reserve` handles the next matching new character with a selected FF preset; `ff apply` changes a current character. Neither is evidence of arbitrary Warmane character import, exact recipe recreation or an atomic imported-equipment transaction. The [profession API1](../PROFESSION-EXECUTOR-CONTRACT.md) has fixed450/450 semantics and next-human-login processing. Reuse an existing capability only when its advertised semantics exactly match the reviewed migration plan.

A general new-character migration therefore requires a proven native creation/execution primitive. Its absence is an execution gate, not permission to insert or clone character rows directly. Proposed separate-session native surface:

| Operation | Purpose |
| --- | --- |
| capabilities | Deployed API/module/schema revision, supported creation/data fields and limits |
| preview | Validate destination account, new name, source-derived normalized plan and DBC compatibility; return immutable native plan/rejection |
| create | Request ID + exact plan revision + expected destination account; create only a new GUID and persist the effect receipt |
| status | Durable outcome, resulting new GUID, plan revision and effect receipt |
| cancel | Cancel-if-not-started with definitive no-effect proof, or report already started/completed |

`portalmigration` is a proposed prefix only. The native implementation decides final commands and publishes the authoritative contract before the portal invokes them. Do not confuse these with existing commands.

Native code must serialize account-capacity/name decisions with real client creation/login, exclude a partly constructed character from normal login, apply legal inventory/spell effects and update runtime caches/account realm counts. Creation and its durable receipt must survive a crash without duplicate characters or partial playable rewards. Bootstrap recovers reserved creations before admitting their login. Reuse proven admission/receipt foundations from the [separate Trade plan](NATIVE-TRADE-MODULE.md) if available, without requiring the Trade market to be enabled.

Return the original result for the same request and exact payload; changed payload is a conflict. After a timeout, query status instead of sending a new create request. SOAP HTTP 200 or a generic completion message is not a durable receipt. No arbitrary player dump import, hand-built character INSERT or large untracked SOAP sequence is an acceptable substitute. If existing native interfaces cannot meet this contract, implement the necessary module/core adapter in the separate server session.

## State and persistence

Proposed request flow:

```mermaid
stateDiagram-v2
    [*] --> Draft
    Draft --> VerificationPending
    VerificationPending --> Verified: accepted single-use proof
    VerificationPending --> Expired
    Verified --> PreviewReady: fresh source + compatible native plan
    PreviewReady --> Accepted: player confirms / policy passes / claim reserved
    Accepted --> Executing: durable outbox / unchanged plan
    Executing --> Completed: matching native receipt
    Executing --> Reconciling: timeout or restart
    Reconciling --> Completed: matching native receipt
    Reconciling --> Failed: definitive no-effect rejection
    Accepted --> Cancelled: definitive pre-effect cancellation
```

The diagram omits recoverable discovery/verification errors for readability. Cancellation after dispatch may remain pending until native confirmation; it never becomes a local-only success. Mixed/partial effects become an incident requiring reconciliation, with source/quota claims retained. Native completion remains completion if a subsequent portal write fails; reconciliation finishes the portal record without another grant. Do not retry unknown create effects under a new ID.

Proposed indexed EF records in the portal schema:

| Record | Content and constraint |
| --- | --- |
| MigrationPolicy | Realm scope, normalized rules, revision and actor/time; optimistic concurrency |
| MigrationRequest | Account, source identity, target intent/GUID, snapshot/policy/plan revisions, status and request ID; unique actor/request ID |
| MigrationProof | Challenge binding/expiry/consumption, verifier ID and accepted observation; no raw credential or account password |
| MigrationSourceClaim | Unique stable source key and owning request; durable consumed/pending state |
| MigrationSnapshot | Immutable bounded canonical values with per-field provenance, observation time and adapter version |
| MigrationJob | Outbox/native operation ID, lease/retry/status/receipt; unique request/action and bounded reconciliation |

Use the existing operation journal for actor/account/realm/new GUID, policy change, verifier enrollment/revocation, proof acceptance, admission, native outcome and exceptions. Reasons remain optional; audit events do not. Logs omit challenge values, verifier tokens, source files and private account data. UI read models page/filter in SQL; no browser-wide load of snapshots or character inventories.

Proposed initial upload bounds: JSON only, 1 MiB, depth 16, at most 500 item rows and strict per-array/string limits. Parse the format; never execute Lua/SavedVariables, deserialize runtime types, unpack arbitrary archives or trust file-supplied URLs. The addon/helper exports JSON or a bounded declarative text format with a dedicated parser. Unknown versions fail with a useful upgrade message. Proposed raw evidence retention: 7 days after completion/expiry; accepted canonical proof/snapshot 30 days, configurable. Keep a minimal non-sensitive source claim and receipt long term to prevent repeat grants even after evidence cleanup. Exact retention is an admin setting shown during setup.

## Typed HTTP boundary

These are proposed routes, not implemented endpoints:

| Scope | Route | Behavior |
| --- | --- | --- |
| Player | `GET /migrations/options` | Admitted source realms, readiness, safe policy summary and current account allowance |
| Player | `POST /migrations/drafts` | Discover canonical source; do not accept a URL or target account ID from the player |
| Player | `POST /migrations/{id}/challenge` | Issue/replace a challenge for the owner; bounded attempts |
| Verifier | `POST /migration-verifier/observations` | Dedicated paired identity; submit server-observed challenge and source identity |
| Player | `POST /migrations/{id}/evidence` | Bounded supplemental export, explicitly untrusted |
| Player | `POST /migrations/{id}/preview` | Fresh source/policy/native validation; no effect |
| Player | `POST /migrations/{id}/submit` | Exact preview revision + idempotency key; automatically admit when eligible |
| Player | `GET /migrations` / `GET /migrations/{id}` | Owner-only paged history and safe progress |
| Player | `POST /migrations/{id}/cancel` | Request typed cancellation; no optimistic claim release |
| Admin | `/admin/migrations/settings`, `/requests`, `/verifiers` | Realm-scoped GM policy, evidence/outcome inspection and explicit exceptions |

All paths are relative to the existing Functions API version prefix. Existing service-key/session/CSRF boundaries apply; Web never talks directly to Warmane or native SQL. Every request rechecks ownership/GM realm scope. Verifier credentials cannot read account history or approve destination effects. Error DTOs identify the failed step and whether retry/reverification is possible, without exposing internal hosts, SOAP principals or secrets.

## UI decomposition and interaction

Extend the existing application screens in code-first mode. Reuse Dalaran/Icecrown/Chronicle, `ContextLayout`, `PageHeading`, item tooltips, `CharacterSelector` where relevant and the authenticated footer; no new landing visual world or independent shell.

```text
MigrationPage (owns request, preview revision and current step)
  SourceCharacterForm
  SourceVerificationPanel
  MigrationPreview (items use existing tooltip components)
  MigrationProgress
  MigrationHistoryGrid
AdminMigrationPage (owns policy draft, realm filter and selected request)
  MigrationReadiness
  MigrationPolicyForm
  MigrationRequestGrid
  MigrationRequestDetails
  MigrationVerifierList
```

Page components own typed fetch/state; children receive immutable parameters and emit events. Reuse the app's actual render mode; do not introduce a separate client data cache. Keep each major component focused, roughly 40–140 lines; split the policy form by responsibility rather than building a giant editor. Lists are server-paged,10/25 rows, with realm/status/account/source filters in grid headers. Source search and admin account autocomplete are case-insensitive, cancellable and bounded.

Player flow: **Source → Verification → Destination preview → Confirmation/progress**. The first page explains that a new character is created and lists omitted data. Verification has one visible next action, challenge expiry and a helper-unavailable recovery path. Preview shows exact Class/level/name/gear changes and blockers together with the automatic policy decision. Confirmation is disabled until the current server preview is eligible; adjacent text explains why. Submission immediately shows accepted/progress/error feedback, disables duplicates and restores status after reconnect. Completion links to the new Armory character once it is publicly eligible.

Do not expose an existing-character destination dropdown. No mandatory reason, separate quote-request button, source password form or generic “success” toast while work is still queued. Admin exceptions require step-up and an explicit typed override; they do not falsify a failed verification result. A normal successful request bypasses that exception workflow.

All labels/help/status text use hu/en/de/es/ru catalogs. Item names, Class/race/spec/profession names, talent names and WoW terms remain English. Narrow screens stack the preview regions and keep actions inside their section, without a nested page scrollbar; grids retain a contained overflow region. Preserve keyboard focus, labelled controls, aria-live progress, text status in addition to colour and usable error recovery in all three templates.

## Implementation order and acceptance gates

1. **Capability spike, no grants:** versioned live source fixtures; prove a stable source GUID and server-relayed challenge with an operator-controlled legacy client. Test rename, wrong realm/faction, stale inspection, reconnect and forged export. If it cannot prove the identity, automatic execution remains off; do not substitute a name-only check.
2. **Separate native session:** prove new-character creation, admission, runtime/account-count consistency and durable receipt semantics on disposable test accounts. The ordinary Store/FF/profession commands must not be relabelled as a generic importer.
3. **Portal orchestration:** EF migrations only in the portal DB, adapters, rules/preview, transactional claims/outbox, reconciliation, audit and setup readiness. Dummy fixtures remain explicit and never fulfill native requests.
4. **UI/helper work:** build the typed screens and separately published addon/helper around the proved contracts. Impeccable reviews actual rendered application states in all three themes at mobile/desktop widths; this document is not a visual acceptance result.
5. **Controlled activation:** test a single verified source on an isolated destination realm/account, inspect the native receipt and resulting playable new character, then explicitly enable the feature. Preserve deployment backup/rollback procedures and the existing two-container topology.

Required checks include forged/tampered/oversized evidence; replay/cross-account/expired challenges; renamed source; consumed source after destination deletion/transfer; parallel quota/name/capacity requests; mismatched policy/plan/catalog revision; item/gem/slot incompatibility; exact450 profession semantics; missing source fields; HTTP 200 provider errors/HTML/backoff; worker restart before/after native effect; lost response; cancel versus create; stale leases; helper revocation; native capability downgrade; feature disable during reconciliation; account ban/realm scope and private evidence leakage. Native crash tests must demonstrate no duplicate or partly playable target. UI checks cover every pending/error/blocked/empty/completed state, locale, keyboard flow and shell/footer layout.

## Remaining technical proofs

No additional product-choice question is required now. The accepted automatic/new-character decisions are settled. Three engineering proofs remain before automatic activation: a trusted and stable source-identity observation; the exact per-realm source data contract; and an idempotent native new-character executor. Until those pass, implementable preview/setup work must clearly report the blocked execution capability. No source/server/client modifications or live migration were performed during this analysis.
