# Component and data ownership

Blazor Web App, global Interactive Server. Login is excluded from interactive routing and renders static SSR.

AppFrame owns the authenticated workspace shell. PortalSession owns account/realm/character selection, backend responses, quote invalidation and pending request identity. Typed IPortalBackend calls flow from Web to Functions; components never access native databases or SOAP.

- PublicLayout: landing, status, public Armory list/detail and item pages, with LanguagePicker. Public projections exclude account identifiers, gold, bank, inventory and admin settings.
- MainLayout → AppFrame → player pages. CharacterRow, CharacterSelector and QuotePanel are shared leaves.
- ServicesPage → FastForwardForm / ProfessionForm → typed quote → QuotePanel → Orders.
- Store → ProductTable; Trade → TradeTable and full manifest. Page owns filters, child receives IReadOnlyList and EventCallback.
- AdminLayout → separate AppFrame navigation. Admin settings are never returned in player snapshots.
- AdminCharacters → CharacterSearch (debounce/cancellation/exact selection) and the shared FastForwardForm.
- Focused admin editor components own local form copies; save produces a new immutable AdminSettings record.

Data flows down through parameters. Events flow up through EventCallback. PortalSession notifies shared workspace/header state. No native command text, connection string or payment secret is accepted by the dummy contract.

## Armory and item ownership

- `Pages/Armory` owns `ArmoryQuery`, loading/error/empty states and cancellation. Every search, filter, sort or page change calls `IPortalBackend.GetArmoryAsync`; the Functions dummy engine performs the query over all 76 synthetic characters. `ArmoryGrid` renders rows and a `p#armory-caption` outside its horizontal scroll region; the table uses `aria-labelledby` to reference that label, and headings do not wrap. `ArmoryPager` emits page requests. The same query supports rankings by average iLvl, achievement points and Honorable Kills, with 10/25/50-row pages.
- `Pages/ArmoryCharacterPage` loads one realm-scoped public `ArmoryCharacter`; `Pages/Characters` reuses `CharacterSheet` only after selecting an owned character, alongside private player data. `CharacterSheet` owns its stats/talents/professions/achievements view and composes 19 `EquipmentSlot` components plus `ModelPreview`.
- `EquipmentSlot` owns empty-slot presentation and an item link with a focus/hover tooltip. `ItemTooltip` renders synthetic binding, stats, sockets, enchant, level and ItemID. `Pages/ItemPage` fetches one `ItemInfo` and composes the tooltip, source, separate appearance reference and model preview. Store item names also link to this public item route.
- `ItemInfo.ItemId` identifies synthetic domain data; `AppearanceItemId` is a separate local-client appearance reference. Rendered native appearance does not establish that the dummy stats describe that native item.

## Local media and renderer

`ModelPreview` owns the host, state and controls; `ModelViewerInterop` imports its collocated module, which delegates to the locally bundled `client/viewer.js`. `wotlk-viewer-core` uses `CharacterBuilder` for race/gender/customization and equipped appearance entries, or `ItemBuilder` for standalone weapon/helm/shoulder/shield models. Texture-only armor previews on a character. Rotation, camera reset, pause, helmet/cloak toggles and Dance operate the local instance; reduced-motion preference initially pauses animation. Disposal clears the host and renderer on navigation or replacement.

`ItemIcon` and `ItemIconInterop` use the same local bundle: appearance ItemID → `Item.dbc` displayId → `ItemDisplayInfo.dbc` InventoryIcon → local BLP → browser image. Cached lookups retain an authored SVG category icon when media or an entry is missing. Request identity prevents a late icon result from replacing a newer item.

`LocalMedia` indexes only `.dbc/.m2/.skin/.anim/.blp` under the configured media root and serves indexed files through `/media/client/{path}`; `/media/status` exposes package availability. The browser does not call Functions for media. The Functions boundary remains typed dummy character/item data, with no SOAP or SQL. No separate Node or database server is required by the viewer.

`media/client/` is excluded from Git and Docker build context, then mounted read-only into Web. Client files are supplied locally, never shipped in the repository/image. Missing, loading, unavailable, missing-reference and WebGL states remain distinct from a successful render; equipment and item data stay usable without media. See [ARMORY-LOCALIZATION.md](ARMORY-LOCALIZATION.md) for the local extraction/profile contract and third-party licences.

## Localization ownership

`TranslationCatalog` discovers the JSON files in `src/RealmPortal.Web/Localization/`; `hu`, `en`, `de`, `es` and `ru` currently contain 630 matching text keys each plus `code`, `culture` and `name` metadata. `UiText` resolves the current request culture, falls back to English and then to the source key, and formats placeholders using that culture. `CharacterSheet` resolves stat labels through `L[...]`; `ItemTooltip` does the same for stat labels and socket colours. Synthetic item and Store explanations also have entries in all five catalogues; domain data and identifiers remain unchanged. A new locale needs a JSON file rather than a C# registration; `check:locales` checks key and placeholder parity.

`LanguagePicker` is shared by public, player and admin layouts. It posts the selected language and local return path to antiforgery-protected `/culture`; ASP.NET request localization reads the `rp.language` cookie, and `App` emits the selected document `lang`. Hungarian is the default. Domain identifiers remain separate from translated UI labels; WoW proper names retain English unless verified client-localized data exists. Native-language review of German/Spanish/Russian and complete localization of diagnostic fixture descriptions remain outside the verified scope.

## Functions-only execution

`HttpPortalBackend` is the only Web backend, including development. `DemoException` moved to Contracts; the Web has no Dummy project dependency. Demo login is verified by Functions before Web cookie creation. Public Status loads `PortalStatus`, handles loading/error/retry and never substitutes local realm rows. `RealmSettingsEditor` probes its draft via the backend without saving; `AccountSupport` saves a bounded dummy note in the backend audit. See [FUNCTIONS-WIRING.md](FUNCTIONS-WIRING.md).

## Native foundations

`RealmPortal.Native` implements the backend boundary using existing auth/character/world schemas. `PortalRuntimeState` exposes capabilities; `NativeDashboard`, `NativeAdminOverview` and `NativeUnavailable` keep unsupported commerce/mutations out of native flows. Static SSR `Register` and `Login` use antiforgery POSTs to `AuthEndpoints`. `PortalCookieEvents` revalidates the opaque backend session; admin policy depends on actual GM authority. `CharacterSearch` remains a bounded, server-side, realm-scoped autocomplete. Native character and item DTOs carry `Synthetic=false`; absent saved stats/talents are explicit. No CSS tokens or visual system changed.
