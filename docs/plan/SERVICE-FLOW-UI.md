# Service flow and character sheet refinement
Mode: Operate. Code-led extension of established Dalaran, Icecrown and Chronicle; user reads gear/stats and buys one configured service. No new world or rasters.

## Component plan
CharacterSheet orchestrates CharacterIdentity, CharacterEquipment, CharacterStats and existing talents/professions/achievements. Models flow down; section state lives in CharacterSheet.
ServicesPage owns selection/state, child FastForwardForm and ProfessionForm emit options; ServiceConfirmation consumes latest frozen quote; FastForwardReservations reads only own realm jobs. Typed backend options supply ownership and native reservations, never admin settings.
LanguagePicker enhances its antiforgery POST with collocated module; current browser URL is captured immediately at submission.

## Direction contract
**THESIS:** Character identity, equipped items and saved values have a clear reading order; service selection leads directly to its price and explicit purchase.
**OWN-WORLD:** Existing template palettes, typography, item rarity and44px controls remain; generous section spacing and quiet separators.
**STORY:** See the character, inspect gear or switch detail, then configure a service and confirm its total price. Already effective account access is absent.
**FIRST VIEWPORT:** Compact identity at top, full-width section switch beneath; desktop equipment flanks the central model, mobile model precedes readable item rows. The service configuration sits above its price and single confirm action.
**FORM:** seed: none (pinned), user: Dalaran lilás-arany szolgáltatási felület, Icecrown and Chronicle preserved. Established operational layout extension.
**FINISH:** "unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance"

Constraints: preserve WoW names, no fake native values; saved stats are snapshots; no core/module edits; no design-system rewrite. Profession executor dependency documented separately.

Welcome: public configurable plain-text per-language welcome, explicit client version/auth host, three realmlist steps; admin Appearance editor, EF settings persistence, no native connection assumptions.

## Finished implementation and evidence · 2026-12-15

Implemented the character identity/equipment/stat hierarchy, immediate language submission with aligned header actions, automatic service pricing with one explicit confirmation, own-realm FastForward reservations, and the localized configurable welcome/connection guide. The fresh full finish review reached `ship` with no material findings: `artifacts/service-flow/ui-finish-review.md`. The separate shipped documenter compatibility check is complete: `artifacts/service-flow/design-compatibility.md`, with direct rendered/source evidence and unchanged SHA256 baselines for both `DESIGN.md` copies and `.impeccable/design.json`. This remains an extension of Dalaran/Icecrown/Chronicle; no design-system rewrite or new shipping raster was introduced. Profession/recipe native execution remains deferred to its separate chat; no native core/module change is implied.
