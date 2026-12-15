# Profession and recipe packages: native executor boundary

Status: researched dependency, not an implemented native service. Portal scope remains Web/Functions. The exact deployed core (627ae8595ca9d72ba6113e699161c976e2e506af) supports targeted `player learn <player> <spell>` for a connected character; `setskill`, `maxskill` and `learn all recipes` are not console/SOAP callable. FastForward does not grant professions. Direct online character SQL would race the worldserver cache.

Two distinct products are required:

- `recipes`: preserve current skill/rank and profession slots; teach every missing compatible crafting recipe up to the purchased rank, including trainer/vendor/drop/discovery sources. Exclude class/race/faction and mutually exclusive specialization conflicts; do not teach profession passives or raise skill implicitly.
- `profession`: learn/raise the selected profession to75/150/225/300/375/450 and teach the same compatible missing recipes. Respect two primary profession slots; never remove another profession. Secondary professions do not consume primary slots. Gathering professions with no crafting recipes still have a skill product; recipe-only purchases with no missing compatible recipes must be unavailable.

Proposed companion module interface (to be implemented in the separate native work):

1. `portal profession preview <character> --profession <key> --rank <rank> --mode recipes|profession --account <id> --format json`: read only; immutable planHash, character/account/realm identifiers, current/proposed skill and known/missing/excluded recipe IDs with reasons. Include DBC/catalog revision and current character revision. Apply profile requirements and exclusions on the world thread.
2. `portal profession apply <character> ... --plan-hash <hash> --request-id <id> --format json`: durable idempotent native job. Revalidate exact ownership, profile, specialization/slot constraints and planHash. A request ID permanently binds actor/target/payload; repeated identical requests return the existing receipt. Job and character changes must recover consistently after crash; no partial success marked completed.
3. `portal profession status --request-id <id> --account <id> --format json`: typed durable receipt, result and completed changes; native failed/cancelled proof must establish that no application remains before a portal SHARD hold can be released.

Suggested first release: request while offline, apply on the next authenticated world login using the authoritative Player object; serialize per character with FF/other pending character jobs. No forced logout, immediate client-cache SQL edits or hundreds of untracked SOAP mutations.

Portal integration reuses durable quotes/orders/SHARD holds and completion reconciliation. No charge until confirmed completion. Admin activation remains disabled while the native capability/version/health check is missing. This document is a reviewable handoff, not permission to change/rebuild the native images here.
