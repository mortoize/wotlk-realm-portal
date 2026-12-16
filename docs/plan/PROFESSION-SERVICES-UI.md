# Profession Services integration

The deployed native API1 module is authoritative. Scope: Web/Functions only.

Operate surface; preserve Dalaran/Icecrown/Chronicle identity and header/sidebar.

| Component | Role | Data owner |
|---|---|---|
| ServicesPage | Load realm catalog, selected character, automatic quote | Page |
| ProfessionForm | Canonical profession, trainer/all, compatible specialization, fixed450 | Inputs via parameters, callbacks up |
| ProfessionQuoteSummary | Current/target skill, new recipes and price, next-login instruction | Quote |
| ProfessionRecipeChanges | Paged additions and exclusions, English game names | Quote; local page index |
| ProfessionPolicySettings | Explicit native policy opt-in and existing prices | Admin settings editor |
| ServiceConfirmation / Orders | Existing once-only confirmation and receipt state | Session |

Build contracts and adapter first, then leaf summary/details, form, parent wiring, admin, locales and rendered checks. No extra quote-request action; no intermediate rank or discovery switch. Online profession requests are allowed. Queued work is fulfilled at next human login, no_changes is free, unknown outcomes keep the hold. Native tables remain module-owned.

## Direction contract

THESIS: Extend the existing service purchase task with native-authoritative profession choices and clear fulfillment timing.

OWN-WORLD: Existing Dalaran purple, Icecrown blue and Chronicle neutral tokens, typography, shell and controls remain fixed.

STORY: Choose a character and profession, inspect450/450, compatible recipes and exact price, confirm once and follow the queued order.

FIRST VIEWPORT: Existing heading, wallet link and character/service selectors precede the compact two-column profession form. The price and confirmation follow the configuration; recipe detail is collapsed initially and paged when opened.

FORM: seed: none (pinned), “Mindent a tervek alapján” and existing approved service flow; narrow extension, code-led, no image generation or new visual assets.

FINISH: "unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance".
