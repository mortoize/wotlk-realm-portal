# Native profession and recipe integration (API1)

Implemented portal contract for the existing `mod-profession-services` 0.1.0-RC1, commit `71a804d5e23162b4d1cf0377c3e826996658dade`, in the native 2026.12.16-Mortoize-RC2 stack. Native module/schema/images are separate products and remain unchanged by this repository. This document replaces the earlier proposed `portal profession` interface; those proposed commands must not be used.

## Capability and profiles

Functions reads `profession capabilities --format json` (which includes the catalog definitions), cached per realm for 30 seconds; unavailable capability is negatively cached for 10 seconds. Only API1 with `next_human_login`, target450 and bots unsupported is accepted. Definitions, minimum levels, trainer/all counts and specializations come from that catalog (14 definitions in the deployed version). Public DTOs omit module version, catalog hash, principal and native request IDs. Admin readiness exposes these for diagnosis.

`profession` is a fixed **450/450 Grand Master** boost. It requires an explicit `trainer` or `all` recipe mode. `recipes` is the module's `recipes-all` operation and requires an existing450/450 profession. There are no intermediate rank purchases, per-request discovery toggles or automatic profession removal. A missing specialization preserves the current choice. The native preview is authoritative for primary slots, specialization, class/race/faction and other compatibility constraints. Recipe-only offers with no applicable changes are unavailable.

Online characters may queue these operations. Application occurs on the next normal human world login; queuing does not force logout or imply completion. Bot and conflicting pending character changes are blocked.

## Exact SOAP command shapes

```text
profession preview boost <guid> --profession <skillId> --recipes trainer|all [--specialization <key>] --account <ownerId> --format json
profession boost <guid> --profession <skillId> --recipes trainer|all [--specialization <key>] --account <ownerId> --plan-hash <hash> --request-id <id> --format json
profession preview recipes-all <guid> --profession <skillId> [--specialization <key>] --account <ownerId> --format json
profession recipes-all <guid> --profession <skillId> [--specialization <key>] --account <ownerId> --plan-hash <hash> --request-id <id> --format json
profession status --request-id <id> --format json
profession cancel --request-id <id> --format json
```

GUID/owner/skill are positive numeric identifiers, never character-name SQL fragments. New profession request IDs allow1–96 ASCII letters/digits/`_.:-`; plan/catalog hashes are64 hex characters. Preview validates API, realm, owner, GUID, birth identity, skill and catalog revision. Dispatch freezes the exact plan hash and actual numeric SOAP principal; a different configured principal cannot resume another principal's work. Password rotation for the same principal remains possible. Status/cancel are scoped by the module's authenticated SOAP principal and realm. There is no global native job list.

## Pricing, receipts and recovery

Player boost price = existing `professionBase` + `recipeUnit × plannedRecipes.Length`; recipe-only = unit × newly planned recipes. Arithmetic uses exact integer SHARD strings. Known/excluded recipes are not charged. No-change previews produce no payable order. Existing prices are preserved on upgrade. Admin profession operations use the same validated plan but no wallet debit.

| Native evidence | Portal outcome |
|---|---|
| admitted nonzero job, queued | Hold; cancel available |
| applying/reconciling | Hold; no cancellation promise |
| completed + effectsCommitted, not unusedProven | Debit exactly once |
| no_changes + effectsCommitted, not unusedProven | Terminal, release hold, no debit |
| cancelled/rejected/failed + unusedProven, not committed, admitted nonzero job | Terminal release without debit |
| timeout/not-found/foreign target or hash/contradictory flags/preflight job0 | Unknown; keep hold |

Job IDs are parsed as unsigned64-bit values and returned as strings. Frozen target, native request and admitted job must all match. HTTP/SOAP success alone never proves fulfillment. The existing Functions process polls bounded pending batches; per-order MySQL leases coordinate multiple processes. It reads receipts after restart or lost acknowledgement and never blindly resends a mutation. Admin receipts/audit are durable in the same portal database. Repeated unchanged reads do not append duplicate audit rows.

Only portal-owned EF migrations are applied. Native profession tables are owned by the module: no portal EF mapping, schema migration or fulfillment SQL writes. SQL access to the game remains read-only for this feature.

## Activation and UI

Admin → Store/Trade/professions: inspect realm readiness, explicitly opt in to the new policy, choose allowed professions, secondary professions, recipe modes/default, then save. Enable the existing profession/recipes service switches and review `professionBase` / `recipeUnit` in pricing. Legacy enabled switches alone do not activate the new executor. Admin character actions support profession/recipes independently of player sales policy.

Player → Services: select character and service, configure available options, inspect automatic price/skill/new recipes and paged exclusions, confirm once, then follow Orders. Recipe detail lists render at most20 entries per page. All five UI locales preserve English WoW names. Dummy mode uses explicitly synthetic catalog/plans and simulated receipt outcomes; it never reports native success.

## FastForward compatibility in this candidate

Level60 pre-raid uses `--raid molten-core`. New request IDs obey the native64-character, nonnumeric rule; management commands use explicit `--job-id` or `--request-id` so legacy numeric requests cannot be mistaken for job IDs. Reservation times accept ISO UTC or null, never invented epoch dates. Failed/legacy expired jobs retain their hold until unused proof or audited financial reconciliation; relocation remains consumed and noncancelable. Extra FF history/retry/travel UI is future work, not invented native flags.

See [player services](PLAYER-SERVICES.md), [own persistence](PORTAL-DATA.md) and [verification](PROFESSION-VERIFICATION.md). Real human-login fulfillment is an operator acceptance test; HTTP fixtures and receipt-state tests do not claim a live game mutation.
