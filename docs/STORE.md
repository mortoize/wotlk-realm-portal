# Native Store

This feature branch adds real realm-specific Store browsing and single-item or complete-set SHARD purchases. It is an acceptance candidate, not an accepted live-game release. `/store` is the player entry; `/admin/store` is restricted to the current GM's authorized realms. Dummy mode retains the synthetic preview. Trade and profession/recipe execution remain separate work.

## Enable a realm catalog

1. Apply portal EF migrations through `20261216044134_ConfigurableStoreRulesAndSets` with the migration identity, after a private backup. Runtime uses the separate portal MySQL database with CRUD rights; no native DDL is performed.
2. Mount matching 3.3.5a `Spell.dbc`, `ItemExtendedCost.dbc`, `Map.dbc` and `AreaTable.dbc` under `Native.DbcRoot`. Grant the native reader the SELECT permissions below. Keep SOAP private and give its existing administrative identity permission for `server info` and `send items`.
3. In `/admin/store`, select the realm and refresh its catalog. Import reads the realm in a consistent SQL snapshot and stores a separate indexed projection in the portal database. Every import pauses that realm's Store.
4. Review approved/excluded/unresolved sources and prices. Set a whole-SHARD base price, Emblem of Triumph/Frost coefficients, or item overrides. Zero is an unset tariff, never a free purchase. The minimum valid base/emblem candidate is used; an item override takes precedence. Vendors requiring other tokens do not become emblem-only prices.
5. Activate explicitly. Only approved, individually enabled products appear to players. Unpriced products and paused categories remain visible with an explanation, but cannot be purchased. Category switches remain in the existing commerce policies. No prices or activation are silently invented.

Reimport preserves item disable/price overrides. A manually documented source survives only when the imported template, derived origin and origin state remain identical (additional read-only source metadata does not invalidate an unchanged native template). An administrator may document a verified alternative Pre-ICC source (20–1000 characters); this is public player-facing text and the change is audited. Revision conflicts require reloading rather than overwriting another admin's edit.

## What Pre-ICC means here

The default offer is Epic and higher (4–7): Weapon, Armor and item-based Companion/Mount products. Administrators may include any quality 0–7 and Container through ordered rules. The safe catalog retains all these candidates; a quality or category alone does not establish a valid acquisition source. TEST/QA/debug/unused/placeholder/deprecated item names and native Deprecated (0x10) or Internal (extra0x800) flags are excluded. Name matching uses token boundaries, so Hatestrike, Contest and Testament are not false positives. These hard bans apply to Companion/Mount products too and cannot be waived with manual source evidence. Consumables, gems, enchants, glyphs, materials and recipe items are not Store products, but may be acquisition prerequisites.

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

Existing imported rows are filtered before SQL count/paging; quote creation and dispatch revalidate eligibility. An upgrade from the original catalog needs migration `ConfigurableStoreRulesAndSets` and a fresh source import to populate structured origins, vendor purchase metadata, subtype and rule projections. New columns fail closed until recalculated. Pause Store during the upgrade, back up policy and item overrides/evidence, refresh, verify and restore only the previously authorized activation state and exact real tariffs. Existing sets survive reimport; every member is revalidated at quote and dispatch. No native SQL writes or additional native grants are required.

## Rules, prices and AH categories

`/admin/store` separates **Rules and prices**, **Catalog** and **Item sets**. Rules are ordered: the first enabled rule matching every configured criterion wins; an exclusion stops evaluation. No match means outside the offer. Empty rules mean an empty offer. Legacy null rules retain the Epic+ default. Saving or reordering a rule atomically recalculates the realm projection and increments its revision; preview is read-only and does not change policy, audit or prices.

Match criteria are Category, AH subtype, quality, inclusive iLvl range, proven acquisition sources, optional MapIDs and ItemIDs. The typed rule contract also supports slots; existing slot conditions are preserved by the editor. Sources include Vendor, Emblem of Triumph/Frost, 5-man, Raid, World Drop, Quest, Crafting, Fishing, Manual, PvP and Other. `Map.dbc` identifies instance type; missing or unfamiliar map types stay Other. A valid multi-source item can match any proven alternative. Reagent prerequisites do not falsely make a crafted item a World Drop. Manual alternative evidence remains an explicit reviewed admin action, never a way around TEST/internal bans.

Price modes are inherited base/emblem minimum, fixed SHARD, SHARD per iLvl, copper per SHARD, or SHARD per Emblem of Triumph/Frost. Vendor conversion uses native BuyCount and rounds upward. Mixed or additional token/currency requirements cannot become a single-currency conversion. All arithmetic uses exact integers, at most 60 digits; 0 means unpriced. Per-item price overrides take precedence after inclusion. Public filters use indexed subtype/source projections and policy qualities before SQL count/paging; admin can inspect safe omitted candidates too.

Weapon, Armor and Container have AH-style subtype branches; Mount and Companion are separate roots. The same tree is shared by the admin catalog and player Store. Existing global category switches still apply at purchase time.

## Item sets and FF import

Create a set manually with name, optional Class/Spec, item lines and quantities, or import a read-only FastForward gear preview for an existing player character. An existing numeric FF job ID can also supply its saved gear plan. Import calls only `ff preview ... --format json` or `ff status ... --format json`, never reserve/apply. It copies base ItemIDs and quantities into an inactive editable draft; it does not copy talents, enchants/gems, travel or level changes. Missing catalog members and disallowed sources need review before activation. In particular an FF plan does not override Pre-ICC source checks.

Set price can be fixed or the exact sum of item prices multiplied by quantities. Sets are realm-scoped, revision-checked, audited and stored in `portal_store_sets`. Maximum 36 lines, quantity 1–200 per line, at most 36 native item stacks after grouping/splitting; Unique and duplicate Companion/Mount limits apply. A set's Class constrains purchase; Spec is descriptive. All members remain subject to current catalog/source/category rules and native target eligibility.

The player selects a complete set and receives one automatic quote and one confirmation. The quote freezes set revision/lines, every template fingerprint, stack plan, policy/catalog and total price. More than 12 stacks are split into up to three controlled GM mails using existing SOAP. Only proof of **all** exact parcels completes the order and debits once. Partial delivery, a lost response or a prematurely claimed parcel keeps the full hold for audited GM settlement; refresh never resends. This is deliberately not an atomic native bundle transaction.

An operator can perform the same revision-checked catalog refresh without a browser session:

```sh
docker exec YOUR_FUNCTIONS_CONTAINER dotnet /home/site/wwwroot/RealmPortal.Functions.dll --refresh-store-catalog 1 EXPECTED_REVISION
```

This writes only the portal catalog, preserves existing item overrides/evidence under the documented identity checks, increments its revision and **leaves Store paused**. It uses the runtime configuration/CRUD identity, prints aggregate counts only, and records Operator in the audit. Review and resume through admin policy after checking the refreshed offer.
