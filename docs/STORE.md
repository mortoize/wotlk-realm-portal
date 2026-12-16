# Native Store

This feature branch adds real realm-specific Store browsing and one-item SHARD purchases. It is an acceptance candidate, not an accepted live-game release. `/store` is the player entry; `/admin/store` is restricted to the current GM's authorized realms. Dummy mode retains the synthetic preview. Trade and profession/recipe execution remain separate work.

## Enable a realm catalog

1. Apply portal EF migration `20261216030217_NativeStoreCatalog` with the migration identity, after a private backup. Runtime uses the separate portal MySQL database with CRUD rights; no native DDL is performed.
2. Mount matching 3.3.5a `Spell.dbc`, `ItemExtendedCost.dbc` and `AreaTable.dbc` under `Native.DbcRoot`. Grant the native reader the SELECT permissions below. Keep SOAP private and give its existing administrative identity permission for `server info` and `send items`.
3. In `/admin/store`, select the realm and refresh its catalog. Import reads the realm in a consistent SQL snapshot and stores a separate indexed projection in the portal database. Every import pauses that realm's Store.
4. Review approved/excluded/unresolved sources and prices. Set a whole-SHARD base price, Emblem of Triumph/Frost coefficients, or item overrides. Zero is an unset tariff, never a free purchase. The minimum valid base/emblem candidate is used; an item override takes precedence. Vendors requiring other tokens do not become emblem-only prices.
5. Activate explicitly. Only approved, individually enabled products appear to players. Unpriced products and paused categories remain visible with an explanation, but cannot be purchased. Category switches remain in the existing commerce policies. No prices or activation are silently invented.

Reimport preserves item disable/price overrides. A manually documented source survives only when the imported template, derived origin and origin state remain identical. An administrator may document a verified alternative Pre-ICC source (20–1000 characters); this is public player-facing text and the change is audited. Revision conflicts require reloading rather than overwriting another admin's edit.

## What Pre-ICC means here

Only Epic and higher qualities (4–7) are retained: weapon, armor/accessories and item-based pet/mount products. TEST/QA/debug/unused/placeholder/deprecated item names and native Deprecated (0x10) or Internal (extra0x800) flags are excluded. Name matching uses token boundaries, so Hatestrike, Contest and Testament are not false positives. These restrictions apply to pet/mount products too and cannot be waived with manual source evidence. Consumables, gems, enchants, glyphs, materials and recipe items are not Store products, but may be acquisition prerequisites.

The initial source preset excludes map 631 (Icecrown Citadel) and post-ICC map 724 (Ruby Sanctum). Earlier raids, old content and 3.3 five-man dungeons are eligible. Item level is not an exclusion rule. Source alternatives are OR; prerequisites within one alternative are AND. A valid earlier source can admit an item that also drops in ICC. A vendor outside ICC cannot admit an item that requires an ICC-only token.

The importer follows spawned creature/gameobject loot, loot references, item containers, fishing, vendors/extended costs, quest starters/objectives/previous quests/rewards, modern trainers, item-taught spells, discovery and crafting reagents. Unresolved conditions, missing/scripted sources and cycles without an entry point remain **review**, not fabricated proof. This graph is a review aid, not a complete simulation of every core script or progression requirement. Scripts, kill-credit aliases, target-item spell loot and other special acquisition paths may need manual evidence. Direct spell-only grants are not implemented. Current paging is bounded SQL offset paging (10/20/50 rows), with stable ItemID tie-breaking.

Canonical item, spell, class, slot, rarity and binding names stay English. Portal labels are available in hu/en/de/es/ru. Local media provides item icons when installed; a semantic fallback remains usable without it.

## Purchase and delivery

Select an owned human character, item and its automatically loaded price, then confirm once. Character status refreshes every five seconds; the server repeats ownership/offline/eligibility checks. Gear acquisition does not waive its native use requirements. Known pet/mount spells and native Unique counts across owned items/mail block duplicate purchases. Pet/mount level/class/race/skill/required-spell prerequisites are checked; remaining game rules are enforced by the core.

The five-minute quote freezes item, one-unit quantity, target, template hash, price, catalog version and policy revision. The existing durable service pipeline reserves exact SHARD, rejects stale quotes and conflicting character operations, records dispatch before SOAP, and preserves the item name in order history. It sends `send items` to a numeric character GUID, never a user-supplied command or mutable name. No direct INSERT/UPDATE of native item/mail tables occurs.

SOAP success alone is insufficient: the API verifies exactly one persisted normal GM mail matching recipient/sender, controlled order subject/body, no money/COD, and the exact attached item/count. Only this proof completes the order and debits SHARD once. The native mail commit is asynchronous, so the first check briefly retries **reads**.

There is no native idempotent Store receipt. A crash, ambiguous dispatch or a parcel claimed/deleted before proof leaves the order `unknown` with its hold intact. Refresh inspects; it never resends. Cancellation cannot promise to retract a dispatched parcel. A scoped GM must inspect the real delivery and use the existing audited order settlement procedure. Do not retry by creating another purchase until the first is resolved.

## Required read permissions

In addition to existing native reads of `item_template`, character identity, item instances, spells and skills, the importer needs SELECT on these world tables:

```text
conditions, creature, creature_template, creature_loot_template,
gameobject, gameobject_template, gameobject_loot_template,
reference_loot_template, npc_vendor, quest_template, quest_template_addon,
creature_queststarter, gameobject_queststarter, item_loot_template,
spell_loot_template, fishing_loot_template, pickpocketing_loot_template,
skinning_loot_template, creature_default_trainer, trainer_spell,
skill_discovery_template
```

Character reads additionally need `mail` and `mail_items` (including the proof columns used in `NativeStore.cs`). Apply only to configured realm databases and the existing native reader host identity. These permissions grant no native DML. Existing broad-SELECT self-host examples already cover them; table-scoped installations must extend their allowlist. The modern `trainer_spell` schema must match this importer; legacy `npc_trainer` is not silently assumed.

A read-only operator audit uses the current native connection and DBC mount, does not touch portal catalog/settings, and prints aggregate counts:

```sh
docker exec YOUR_FUNCTIONS_CONTAINER dotnet /home/site/wwwroot/RealmPortal.Functions.dll --inspect-store-catalog 1
```

This does not test a real purchase. See [operations](OPERATIONS.md) for private backups, migration and targeted two-container replacement. Native core/modules/images are separate products and require no rebuild for this Store implementation.

Existing imported rows are filtered before SQL count/paging; quote creation and dispatch revalidate eligibility. An operator metadata-only upgrade can add Flags/FlagsExtra to existing portal template JSON without resetting catalog/prices/activation. Bump the Store policy revision and audit this change so previous quotes must be refreshed. No schema migration or native SQL write is needed.
