# Player services and shared portal shell

Mode: Operate, code-led refinement of existing Dalaran; Icecrown/Chronicle retained. No replacement world, raster generation or token-file rewrite.

## Direction contract

THESIS: Signed-in players retain one workspace while browsing Armory/status and buying supported character/account services.
OWN-WORLD: Existing rp colors/type/sidebar, precise labels and compact forms; preserve DESIGN.md and .impeccable/design.json.
STORY: Home-linked server name and header template selector; content-aligned copyright/footer in public and role shells: © year Mortoize · RealmPortal, with product link to https://github.com/mortoize/wotlk-realm-portal (explicit user steering). Separate first-email proof/verification form. Services -> frozen quote -> exact SHARD reservation -> durable real-world result, with own operations for status/cancel. Missing native capabilities remain visible and unavailable.
FIRST VIEWPORT: Familiar role navigation, one page title, selected realm/character and available SHARD, then service selection and its requirements. No internal endpoint/SQL/SOAP narration in product flow.
FORM: seed: none (pinned), “Dalaran – lilás-arany szolgáltatási felület”. Ordinary extension of the existing task UI, preserving sidebar/header, compact service forms and the incumbent three templates. No replacement world.
FINISH: “unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance”. Ordinary extension: existing DESIGN.md and .impeccable/design.json remain unchanged; extension notes document the new shared components. No new shipping raster.

Components: ContextLayout(auth state)->AppFrame/PublicLayout; ServerBrand and PortalFooter shared. HeaderAppearance owns only UI selection callback. AccountSecurityPage retains TOTP and composes AccountEmailPanel with its own stable form/proof and pending status. ServicesPage composes available catalog, CharacterSelector, FastForwardForm or BasicServiceForm; QuotePanel and OrdersList have truthful native lifecycle states. Polling owns cancellation/current-target protection. Functions owns all authority, quotes and wallet/receipt transactions.
