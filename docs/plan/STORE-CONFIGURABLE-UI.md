# Configurable Store editor

Extension of the established Dalaran/Icecrown/Chronicle system; Operate, code-led, no new visual world or raster. User confirmed FF gear import, manual item sets and SHARD bundle purchases.

## Component/data map
AdminStore owns realm, versioned policy/rules, query, selected draft/set and requests. Tabs: Rules and prices; Catalog; Item sets. RuleList shows ordered matched priority and enables editing; RuleEditor owns a draft of type/quality/iLvl/source/IDs and price mode. CatalogFilter + shared AuctionCategoryTree emit immutable query changes, ReviewGrid shows only the automatically allowed, priced offer; the private source index is never listed. Shared StoreItemLink provides lazy cached ItemTooltip previews on hover/focus. SetList and SetEditor own manual selected item lines and quantity, FFImport emits read-only imported draft. Shared player AuctionCategoryTree + product/set grids reuse the selected-character/automatic-quote flow. Only Functions SQL/SOAP.

## Direction contract
THESIS: An AH category tree and explicit ordered rules make the published offer and exact price explainable before changing it.
OWN-WORLD: Reuse three current template tokens, native controls, rarity colors, item links, shell, footer and focus rings. DESIGN.md/.impeccable/design.json unchanged.
STORY: Choose realm, edit ordered match/price rules, preview effects, save; browse the automatically generated, priced catalog; import an FF gear plan or manually compose a set, validate lines/price and enable; player selects a complete set and confirms one quoted price.
FIRST VIEWPORT: Store title, realm context and compact catalog status, then three task tabs. Active Rules view shows ordered rules with match summaries and an editor; Catalog view shows an AH tree beside searchable paged results. Mobile tree stacks and its subtype branches collapse and controls wrap and compact table rows fit without clipping.
FORM: seed: none (pinned), “Legyen kategorizálva, ahogy például az AH-ban”; inherited operating identity, no comp-led image generation.
FINISH: "unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance"

All qualities configurable, default4–7; TEST/QA/deprecated/internal remain prohibited. WorldDrop/dungeon/raid/vendor/emblem are proven alternatives, not label guesses. Presets below current rules remain editable drafts and explain blocked lines. FF import reads base items only via preview/status; it does not invoke apply. Multi-mail set delivery freezes every line and charges only when the complete parcel set is proven; ambiguity stays held and is never resent. Defaults and existing real tariffs remain preserved; no fictitious business prices.
