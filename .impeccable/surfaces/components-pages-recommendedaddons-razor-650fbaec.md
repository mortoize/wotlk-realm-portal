---
version: 1
slug: "components-pages-recommendedaddons-razor-650fbaec"
primary_target: "src/RealmPortal.Web/Components/Pages/RecommendedAddons.razor"
related_targets: ["src/RealmPortal.Web/Components/Pages/AdminAddons.razor","src/RealmPortal.Web/Components/Addons"]
---

# Addon section
Mode: Read / Operate. Local extension of the existing public portal and GM administration. Code-led, no generated images.
Audience: WotLK players looking for the maintained public addon packages; administrators maintaining the curated sources.
Job: Find an addon, compare its current Stable and RC publication, download an actual release ZIP and install it. No login required.
Proof: GitHub publication date, tag, repository and release links. Never claim a missing package exists. No private, draft or beta output.
Constraints: Existing three themes and five languages, public/authenticated shell, server-side bounded paging, separate GM route. No server code changes.

## Direction contract
THESIS: A compact addon directory joins the existing public navigation; package choices are visible beside the addon name.
OWN-WORLD: Inherit Dalaran purple/gold, Icecrown and Chronicle tokens, existing headings, controls, focus and footer. No new design tokens.
STORY: Search or filter; inspect Stable and RC versions with publication dates; download a ZIP; expand the installation guide. Admin edits sources separately.
FIRST VIEWPORT: Page title and short introduction, installation disclosure, one horizontal filter row and a divided list. Each row places addon identity left and Stable/RC choices right; mobile stacks those regions without horizontal scrolling.
FORM: seed: none (pinned), local extension of the existing portal's compact public listing composition. Signature interaction: channel filtering keeps the list anchored while choices update; native disclosure reveals installation steps. No decorative animation.
FINISH: "unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance"
