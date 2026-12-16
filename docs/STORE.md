# Native Store

This feature branch adds real realm-specific Store browsing and single-item or complete-set SHARD purchases. It is an acceptance candidate, not an accepted live-game release. `/store` is the player entry; `/admin/store` is restricted to the current GM's authorized realms. Dummy mode retains the synthetic preview. Trade execution remains separate work; [profession API1](PROFESSION-EXECUTOR-CONTRACT.md) is integrated independently of item commerce.

## Enable a realm catalog

1. Apply portal EF migrations through `20261216044134_ConfigurableStoreRulesAndSets` with the migration identity, after a private backup. Runtime uses the separate portal MySQL database with CRUD rights; no native DDL is performed.
2. Mount matching 3.3.5a `Spell.dbc`, `ItemExtendedCost.dbc`, `Map.dbc` and `AreaTable.dbc` under `Native.DbcRoot`. Grant the native reader the SELECT permissions below. Keep SOAP private and give its existing administrative identity permission for `server info` and `send items`.
3. In `/admin/store`, select the realm and refresh its catalog. Import reads the realm in a consistent SQL snapshot and stores a separate indexed projection in the portal database. Refresh preserves the realm's activation state; a newly configured realm starts inactive.
4. Set a positive whole-SHARD base price and optional Emblem of Triumph/Frost coefficients; configure ordered category/quality/iLvl/source/price rules. Every save automatically recalculates the complete offer and fixed item prices. No item-by-item source review, exclusion or pricing is required.
5. Activate explicitly. Both admin and player catalogs contain only rule-allowed, source-backed, enabled, priced products; unknown sources, TEST/internal items and paused categories are absent before SQL counting/paging. The admin can browse the allowed catalog while the Store is paused. Activation requires a positive base price.

The portal keeps a private native source index so widening rules immediately restores newly allowed items without manual import/approval. This index is not the catalog and is never returned by catalog endpoints. Reimport preserves historical explicit disable/price overrides and source notes. Old notes are audit metadata only: free text never establishes eligibility. Revision conflicts require reloading rather than overwriting another admin's edit.

## What Pre-ICC means here

The default offer is Epic and higher (4–7): Weapon, Armor and item-based Companion/Mount products. Administrators may include any quality 0–7 and Container through ordered rules. The internal source index retains these candidates; a quality or category alone does not establish a valid acquisition source. TEST/QA/debug/unused/placeholder/deprecated item names and native Deprecated (0x10) or Internal (extra0x800) flags are excluded. Name matching uses token boundaries, so Hatestrike, Contest and Testament are not false positives. These hard bans apply to Companion/Mount products too and cannot be waived with manual source evidence. Consumables, gems, enchants, glyphs, materials and recipe items are not Store products, but may be acquisition prerequisites.

The initial source preset excludes map 631 (Icecrown Citadel) and post-ICC map 724 (Ruby Sanctum). Earlier raids, old content and 3.3 five-man dungeons are eligible. Item level is not an exclusion rule. Source alternatives are OR; prerequisites within one alternative are AND. A valid earlier source can admit an item that also drops in ICC. A vendor outside ICC cannot admit an item that requires an ICC-only token.

The importer follows spawned creature/gameobject loot, loot references, item containers, fishing, vendors/extended costs, quest starters/objectives/previous quests/rewards, modern trainers, item-taught spells, discovery and crafting reagents. Unresolved conditions, missing/scripted sources and cycles without an entry point are automatically excluded from the offer. The internal graph does not simulate every core script or progression requirement. Supporting a missing scripted acquisition path requires an automatic source adapter; an admin note cannot admit it. Direct spell-only grants are not implemented. Current paging is bounded SQL offset paging (10/20/50 rows), with stable ItemID tie-breaking.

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

Existing imported rows are filtered before SQL count/paging; quote creation and dispatch revalidate eligibility. An upgrade from the original catalog needs migration `ConfigurableStoreRulesAndSets` and a fresh source import to populate structured origins, vendor purchase metadata, subtype and rule projections. New columns fail closed until recalculated. Pause Store during the upgrade, back up policy and item overrides/evidence, refresh, verify and restore only the authorized activation state and exact real tariffs. Existing sets survive reimport; every member is revalidated at quote and dispatch. No native SQL writes or additional native grants are required.

## Rules, prices and AH categories

`/admin/store` separates **Rules and prices**, **Catalog** and **Item sets**. Rules are ordered: the first enabled rule matching every configured criterion wins; an exclusion stops evaluation. No match means outside the offer. Empty rules mean an empty offer. Legacy null rules retain the Epic+ default. Saving or reordering a rule atomically recalculates the realm projection and increments its revision; preview is read-only and does not change policy, audit or prices.

Match criteria are Category, AH subtype, quality, inclusive iLvl range, proven acquisition sources, optional MapIDs and ItemIDs. The typed rule contract also supports slots; existing slot conditions are preserved by the editor. Sources include Vendor, Emblem of Triumph/Frost, 5-man, Raid, World Drop, Quest, Crafting, Fishing, PvP and Other. `Map.dbc` identifies instance type; missing or unfamiliar map types stay Other. A valid multi-source item can match any proven alternative. Reagent prerequisites do not falsely make a crafted item a World Drop. Legacy manual-source notes are retained but are not an acquisition path.

Price modes produce stable whole-SHARD values from saved settings and native data:

| Mode | Fixed per-item calculation | Missing/unusable reference |
| --- | --- | --- |
| Automatic (`inherit`) | Lowest valid reachable EoT/EoF alternative cost × configured coefficients; mixed EoT+EoF costs sum both | Base price |
| Fixed (`fixed`) | Configured SHARD value | Base price if zero |
| Linear iLvl (`ilvl`) | Configured SHARD multiplier × max(1, item iLvl) | Base price if zero |
| iLvl steps (`ilvl-step`) | Base + ceil(max(0, iLvl − ReferenceItemLevel) / ItemLevelStep) × Value | Base; defaults reference200, step13 are editable |
| Vendor (`vendor`) | ceil(native copper cost / (copper per SHARD × native BuyCount)) | Base price |
| EoT / EoF (`eot` / `eof`) | Matching single-emblem cost × configured SHARD multiplier | Base price |

Base is a **fallback**, never a cap on a reference-derived price. Only sources matching the winning rule supply a price reference. Unknown or additional token requirements cannot become a single-currency conversion. A zero multiplier means unavailable reference, not a free item. Exact integer arithmetic avoids floating-point and JavaScript rounding; a derived amount over the 60-digit limit falls back to base. Existing explicit item price overrides are retained after inclusion; the editor needs no per-item price workflow.

Weapon, Armor and Container have AH-style subtype branches; Mount and Companion are separate roots. The same compact AH list and item hover/focus tooltip serve admin and player. Detail navigation remains available. Tooltip data loads on demand once per item/realm in a bounded circuit cache; failures can be retried by hovering/focusing again. Escape dismisses it. Both catalog APIs apply saved qualities/categories, allowed source projection and global category switches before count/paging.

### Pricing rationale and research

Native quality, ItemLevel, BuyPrice (copper) and BuyCount come from [AzerothCore item_template](https://www.azerothcore.org/wiki/item_template); vendor/extended costs come from the server's own SQL and matching DBC. BuyCount matters: a vendor's stack price is not the one-item price. SellPrice is a vendor resale value and is not used as a power score. [EPGP loot systems](https://worldofmatticus.com/category/guild-topics/loot-distribution/) commonly relate fixed gear cost to iLvl and slot. The portal's step formula is its own simple, editable progression policy, not an asserted EPGP implementation. Separate rules can give Weapon/Armor, slot or quality groups different rates; iLvl bands can also use fixed prices. Emblem, vendor, linear, step and fixed-band strategies require no market service, auction scraping or probabilistic drop-rate valuation. No researched example silently activates real prices.

## Item sets and FF import

Create a set manually with name, optional Class/Spec, item lines and quantities, or import a read-only FastForward gear preview for an existing player character. An existing numeric FF job ID can also supply its saved gear plan. Import calls only `ff preview ... --format json` or `ff status ... --format json`, never reserve/apply. It copies base ItemIDs and quantities into an inactive editable draft; it does not copy talents, enchants/gems, travel or level changes. Missing catalog members and disallowed sources prevent activation until the set or automatic eligibility rules are changed. In particular an FF plan does not override Pre-ICC source checks.

Set price can be fixed or the exact sum of item prices multiplied by quantities. Sets are realm-scoped, revision-checked, audited and stored in `portal_store_sets`. Maximum 36 lines, quantity 1–200 per line, at most 36 native item stacks after grouping/splitting; Unique and duplicate Companion/Mount limits apply. A set's Class constrains purchase; Spec is descriptive. All members remain subject to current catalog/source/category rules and native target eligibility.

The player selects a complete set and receives one automatic quote and one confirmation. The quote freezes set revision/lines, every template fingerprint, stack plan, policy/catalog and total price. More than 12 stacks are split into up to three controlled GM mails using existing SOAP. Only proof of **all** exact parcels completes the order and debits once. Partial delivery, a lost response or a prematurely claimed parcel keeps the full hold for audited GM settlement; refresh never resends. This is deliberately not an atomic native bundle transaction.

An operator can perform the same revision-checked catalog refresh without a browser session:

```sh
docker exec YOUR_FUNCTIONS_CONTAINER dotnet /home/site/wwwroot/RealmPortal.Functions.dll --refresh-store-catalog 1 EXPECTED_REVISION
```

This writes only the portal catalog, preserves existing item overrides/evidence under the documented identity checks, increments its revision and **leaves Store paused**. It uses the runtime configuration/CRUD identity, prints aggregate counts only, and records Operator in the audit. Review and resume through admin policy after checking the refreshed offer.

## Browser resource budget

Item icons use a separate ~7 KB decoder bundle, not the 3D viewer. Item/DisplayInfo lookup maps build once; decoded BLPs and canvases are released after PNG conversion. Only visible/near-visible images load, with at most four concurrent jobs and 128 cached icon URLs; evictions revoke object URLs. Removed components unregister their observer. No character/item 3D model or WebGL context is created by a Store list. Data remains server-paged to at most50 rows and detail tooltips load only on demand. Character state polling remains five seconds; it does not preload tooltip/item media.


## Source freshness

Upgrade through portal migration `20261216090642_StoreSourceFreshness` after a backup. Existing indexed catalogs receive an update/DBC/importer fingerprint and are rebuilt by the existing Functions worker when it changes. A stale catalog cannot be purchased; its activation/rules/overrides/sets remain intact. Initial creation still uses admin refresh. Item and set dispatch recheck the live source. Native readers with table-specific grants also need `SELECT` on each configured world database's `updates` table; grant no native DML for this feature. See [operations](OPERATIONS.md).


## Character spell compatibility (0.4.0-RC2)

Player catalog eligibility and Armory share the known-spell SQL reader for the deployed `character_spell(guid,spell,specMask)` schema. The old Store `disabled=0` predicate referenced a removed column and caused503 for selected characters while the admin catalog still worked. Persisted spells assigned to either of the two specs count as known, including inactive-spec spells; masks assigned to neither spec do not. This follows the deployed core's `PlayerSpell::IsInSpec` bit semantics and does not invent an active/disabled column.

A catalog load failure shows retry without a false0-result grid/empty-search explanation or pagination. Existing rules, prices, activation and checkout safeguards remain authoritative. The fix is Web/Functions only; native server code/tables are unchanged.
