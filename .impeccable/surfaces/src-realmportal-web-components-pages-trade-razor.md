---
version: 1
slug: "src-realmportal-web-components-pages-trade-razor"
primary_target: "src/RealmPortal.Web/Components/Pages/Trade.razor"
related_targets: ["src/RealmPortal.Web/Components/Pages/AdminTrade.razor","src/RealmPortal.Web/Components/Commerce/TradeMarket.razor"]
---

# Trade marketplace

Scope: /trade and /admin/trade; extend the existing marketplace, preserve the surrounding shell.
Mode: Operate. Audience: human WotLK players and realm-scoped GMs. Job: sell and buy eligible Epic instances, gold packages and complete characters for SHARD; inspect custody and recovery status.
Proof: explicit Dummy synthetic flow, separate native readiness, persistent EF/MySQL invariants and browser/API checks. No live transfer is claimed.
Constraints: existing Dalaran/Icecrown/Chronicle worlds, five catalogs, English WoW terms, two containers, typed HTTP, compact paged grid and instance details; no native source edits.

## Direction contract

THESIS: An AH-style working marketplace puts listings and their price first, with custody state explicit during sale and return.

OWN-WORLD: Inherit existing theme tokens, system typography, flat bordered controls and gold SHARD emphasis. Users browse on ordinary desktop screens and phones at home; keep the current readable light/dark theme choices.

STORY: Browse, inspect, select a receiver and confirm. Sellers choose an owned offline character and asset, set SHARD price and confirm custody. Own listings and purchases preserve completed and pending records.

FIRST VIEWPORT: Page heading, inline mode/readiness notice, marketplace/own/purchases tabs and a heading-adjacent New listing action, one compact filter row and a paged result table. Selecting a row opens an inline detail/confirmation region below the list; no decorative metrics or modal task.

FORM: seed: none (pinned), following the user's “Hasonló kinézet is kell neki” AH marketplace and “data grid HATALMAS” compact-grid constraints. Signature interaction: hover item information plus exact instance details on confirmation. Motion is limited to inherited control feedback and respects reduced motion.

FINISH: "unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance"
