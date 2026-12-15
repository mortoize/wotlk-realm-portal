# Security/mail feedback refinement

Mode: Operate; code-led refinement of approved Dalaran with Icecrown/Chronicle retained. No image generation, no new visual world or token changes.

## Direction contract
THESIS: Keep the signed-in workspace present while users manage account safety and email; each mail task has its own view and feedback stays beside the action.
OWN-WORLD: Existing rp tokens, typography, sidebar/topbar, flat forms, explicit focus and restrained notices. Preserve DESIGN.md and .impeccable/design.json.
STORY: Authenticated status/security retain role navigation; enrollment-only users see the restricted public pairing flow. Recovery codes download once as TXT. Mail settings/test, five-language templates and delivery history are separate routes. A test stays visibly queued/processing until its own receipt has an outcome. Admin configures daily whole SHARD amount. Ordinary sessions remain usable through a working day.
FIRST VIEWPORT: Familiar app shell, page heading and compact mail subnavigation; task controls follow immediately. Test feedback sits below its send button. Template language appears above subject/body. Security status precedes proof fields; mobile keeps labels and actions readable.
FORM: seed: none (pinned). User chose “Dalaran – lilás-arany szolgáltatási felület”; refine existing implementation.
FINISH: "unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance"

Components: ContextLayout -> AppFrame/PublicLayout; RecoveryCodesPanel -> typed JS export; MailNavigation -> settings/templates/log pages; MailTestPanel owns test receipt polling; MailTemplateEditor edits language variants. SessionHeartbeat renews HTTP cookie only for visible recent activity. Backend session sliding remains bounded by absolute maximum and native identity checks.

Profile addition: Operate, same role shell and typography. Optional display name, short bio, browser-resized private JPEG avatar and preferred language. Two-column identity/form at desktop, one column on mobile; explicit save/error and separate security link. No public profile publication, external avatar URLs or native account renaming. Own EF row keyed by AccountRef, optimistic revision, private no-store route.
