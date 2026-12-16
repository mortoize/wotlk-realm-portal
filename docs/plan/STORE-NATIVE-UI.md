# Native Store extension

Mode: Operate. Audience: existing WotLK players and realm-scoped GMs. Established Dalaran/Icecrown/Chronicle world; source is current Store/Commerce/ProductTable and shared item/character views. No new visual identity or shipping raster.

StorePage owns the typed, server-paged query and request cancellation/version. StoreFilters emits immutable query changes; StoreProductGrid displays real item names/icons/source/SHARD with loading/error/empty states; StorePurchase owns one selected item, target, automatic quote and one explicit confirm. AdminStore owns realm-scoped import, unpublished policy/prices, review table and explicit activation. Existing Orders reconciles the durable purchase and never retries a native mail mutation blindly. Web talks only to Functions.

## Direction contract

THESIS: A familiar auction-house list makes the real catalog searchable and makes the exact recipient and price obvious before confirmation.

OWN-WORLD: Inherit the three current templates, shared controls, rarity colors, item icons, focus rings and shell; preserve DESIGN.md and its tokens.

STORY: Choose realm/character, search/filter real Pre-ICC items, inspect an item, see the automatic exact SHARD price and mailbox delivery, then confirm once. Follow uncertain delivery in Orders. A GM imports and reviews sources/prices before activation.

FIRST VIEWPORT: Page title, compact balance/order links, category rail, persistent filters and dense results. Selection opens an inline purchase panel alongside/below results. Mobile categories wrap and rows become labelled fields. Error/empty/retry retains the filter context.

FORM: seed: none (pinned), “aukciósház jellegű” with weapon/armor/pet/mount category list, inherited from the accepted Store plan and existing UI.

FINISH: "unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance"

Native mail uses numeric character GUID, never a user-supplied command/name. Quote and SHARD hold freeze account/realm/character/item/price/catalog. Only verified exact attachment delivery completes; uncertainty stays held for inspection/manual reconciliation. Unknown item origins are admin review entries, never guessed Pre-ICC from iLvl. No native core/module edit, direct game-item SQL write, Trade or profession executor is part of this sprint.
