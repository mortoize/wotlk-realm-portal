# A Blazor UI megvalósítási jegyzete

Állapot: futtatható, magyar nyelvű UI skeleton, szintetikus Functions háttérrel. A munka a meglévő Dalaran világ megvalósítási kiterjesztése; nem új arculat. A gyökérben lévő [DESIGN.md](../DESIGN.md) a megtartott történeti HTML-prototípus design-szerződése. A normatív palettát és a `.impeccable/design.json` tokenjeit nem írtuk át; ez a jegyzet a jelenlegi natív Blazor komponenseket és az eltéréseket rögzíti.

## Megvalósított felület

| Felelős komponens | Tényleges szerkezet és szelektorok |
| --- | --- |
| `Layout/AppFrame.razor` | `.portal[data-template]` témagyökér, `.shell`, `.sidebar`, `.topbar`, `.demo-banner`, `main`, `footer`. A `.portal[data-ready=true]` az interaktív nézet készenléti jelzése. |
| `MainLayout` / `AdminLayout` | Külön játékos- és `/admin/*` navigáció ugyanazon shell komponenssel; az aktív `NavLink` a `nav a.active` állapotot kapja. A játékos menüje nem tartalmaz adminbelépőt. |
| `PublicLayout.razor` | Külön `.public-header` és `.public-main` a nyitóoldalhoz, Armoryhoz, szerverstátuszhoz és belépéshez; Dalaran alapmegjelenéssel. |
| `Dashboard.razor` | `.split` jutalom- és wallet-panelek, `.amount` SHARD-egyenleg, külön aktivitási bizonyíték és claim-állapot. |
| `Shared/CharacterRow.razor` | `.character`, `.level`, `.row.end`: név, szint, spec, online állapot és célzott szolgáltatási belépők. |
| `Pages/Store.razor`, `Commerce/ProductTable.razor`, `TradeTable.razor` | `.auction-layout`, `.auction-categories`, `.auction-filters`, `.auction-table`, `.auction-pagination`; mintaadatokon működő keresés, szűrés és ajánlat. |
| `Shared/QuotePanel.razor` | `#quote-panel.preview`: cél/realm, teljes ár, lejárat, tételes részletek, kötelező megerősítés; megnyitáskor fókusz a bezárógombra. |
| `Services/FastForwardForm.razor`, `ProfessionForm.razor` | Közös címkézett vezérlők; a választott profilhoz tartozó dummy ajánlat és tiltások. |
| `Admin/CharacterSearch.razor` | `#admin-character-search[role=combobox]`, `#character-options[role=listbox]`, `.combobox-results`; legfeljebb 12 találat, nyilak/Enter/Escape, pontos cél kiválasztása. Átírás törli a célt és az előnézetet. |
| `Admin/AppearanceSettings.razor` | Sablonelőnézet, mintamentés és theme-manifest ellenőrzés. Tetszőleges asset/CSS/JS vagy RCL betöltése nincs megvalósítva. |

A komponensnevek a `src/RealmPortal.Web/Components/` könyvtárhoz relatívak. A közös megjelenés forrása a [wwwroot/app.css](../src/RealmPortal.Web/wwwroot/app.css); az adat- és komponenshatárokat a [COMPONENTS.md](COMPONENTS.md) részletezi.

## Megőrzött vizuális rendszer

A Dalaran `.portal` változói a történeti tokeneket használják: `--rp-accent` szilvalila (`#654586`), `--rp-nav` sötétlila (`#2b203e`), `--rp-bg` törtfehér (`#f5f2f8`); a SHARD `--rp-gold`/`--rp-gold-bg` színe arany (`#86621e`/`#faf0d7`). A világos kártyák és mezők `--rp-surface`, a határolók `--rp-line` szerepét követik. A siker-, hiba-, információs és tárgyminőség-színek külön funkcionális CSS-változók.

Törzsszöveg: Segoe UI/system-ui, 14 px/1.5; főcím: 28 px/600; szakaszcím: 17 px/600; egyenleg: 38 px, tabuláris számjegyekkel. Dalaran és Icecrown Georgia szójelet használ, Chronicle rendszerbetűs 19 px/500 szójelet. A vezérlők legalább 44 px magasak, 7 px sarkúak; a kártya 12 px sarkú, 22 px belső térrel. Nincs árnyék, raszteres díszlet vagy generált képi elem.

| Sablon / szelektor | Jelenlegi különbség |
| --- | --- |
| Dalaran, alapértelmezett | Asztalon 186 px bal oldali navigáció; lila műveletszín és arany SHARD. |
| `.portal[data-template=icecrown]` | Sötét munkafelület (`#152335`), kékesfehér művelet (`#b9daf7`), világos arany SHARD (`#d9c18c`), `color-scheme:dark`; felső, tördelődő navigáció. |
| `.portal[data-template=chronicle]` | Fehér munkafelület, szürke felső navigáció, kékesszürke művelet (`#305b75`); a `.panel` keret és lekerekítés helyett alsó elválasztót használ. |

A sablonváltó a „Megjelenés és mintaadatok” lenyitható blokkban található. Az admin Arculat oldal külön előnézetet és dummy mentést kínál. A teljes témagyökér saját háttérszínt kap; a placeholder a `--rp-muted` színt örökli.

## Reszponzivitás és visszajelzés

- 1100 px alatt a Store kategóriaoszlopa tördelődő vízszintes sor, a szűrők két oszlopba kerülnek.
- 760 px alatt egyoszlopos shell, tördelődő navigáció, 16 px főtartalmi oldaltér; a `.split`, `.fields-pair`, `.summary-grid` és `.equipment-grid` egy oszlop. A fiókfelirat és oldalsó mottó eltűnik, az egyenlegcímke teljes szélességű; a főcím 24 px, a beviteli mező 16 px.
- 700 px alatt a Store/Trade táblák címkézett blokksorok; a cellák `data-label` szövege adja a mobilcímkét. A szűrők egy oszlopba kerülnek. Más admin táblák `.table-wrap` burkolata helyi görgetést enged.
- A mezők és gombok `:focus-visible` állapota 3 px arany körvonal, 3 px eltolással. A státusz `role=status`, a központi hiba `role=alert`; a fontos tiltások szöveges magyarázatot is kapnak. `prefers-reduced-motion:reduce` esetén a gombátmenet kikapcsol.

Ez a megfigyelt megoldások jegyzéke, nem teljes WCAG- vagy képernyőolvasó-tanúsítás. A mobilmenü sok függőleges helyet foglal: tördelődik, nem összecsukható.

## Eltérések a történeti prototípustól

A natív skeleton teljes böngészőfelületet használ: `.shell` sarka 0 px és nincs külső kerete; a történeti prototípus 14 px-es befoglaló kerete és 196 px-es Dalaran navigációja helyett 186 px-es sín van. Ez a beágyazott vázlat szándékos adaptációja önálló alkalmazássá. A felső sávban realmválasztó, account, wallet és kijelentkezés szerepel; a sablonválasztó az alsó demóblokkba került.

A dashboard `.split` jelenleg minden asztali sablonon 1.3:1. A történeti szerződés Dalaran 1.35:1, Icecrown 1.6:1 arányt és Chronicle esetén egymás alatti jutalom-/egyenlegsávot ír le; ezek a pontos geometriák még nincsenek átültetve. A felső navigáció és a Chronicle lapos panelei megvalósultak, de a teljes prototípus-geometriával való egyezés nem állítható.

A történeti DESIGN és a sidecar narratívájában maradt „planning-only / nem Blazor” állítás a korábbi HTML-demó státuszát írja le. A jelenlegi kód natív Blazor; a régi tokeneket és narratívát ez a bővítés nem írja felül. A sidecar forráshivatkozásai hordozható repository-útvonalakra lettek igazítva.

## Ellenőrzési bizonyíték és határok

A Playwright Store-nézetet rögzítő képei: `artifacts/dalaran-desktop.png`, `dalaran-mobile.png`, `icecrown-desktop.png`, `icecrown-mobile.png`, `chronicle-desktop.png`, `chronicle-mobile.png`. Az asztali kép 1440 px, a mobil 390 px széles, teljes oldalas felvétel. Ezek saját helyi böngészőképek, nem termékbe szállított képi assetek; az `artifacts/` könyvtár ignorált. Új shipping raster nem készült, így új képgenerálási provenance-bejegyzés sem szükséges.

A `tests/ui/portal.spec.mjs` mindhárom Store-sablonon 320/390/768/1024/1440 px szélességen vizsgálja a dokumentumszintű vízszintes túlfutást; a célzott kattintási tesztek játékos/admin határt, claimet, pontos SHARD-ot, ajánlatérvénytelenítést, Store/Trade folyamatot és admin célválasztást ellenőriznek. Ez nem minden útvonalra kiterjedő vizuális regresszióteszt. A futtatási eredményt a [VERIFICATION.md](VERIFICATION.md) és a helyi `artifacts/` naplói követik.

Minden karakter, termék, ár, aktivitás és eredmény szintetikus; a műveletek a dummy Functions memóriáját változtatják. Nincs valódi WotLK account-hitelesítés, SOAP, SQL, fizetés, ItemID/média-/3D-betöltő vagy saját RCL-template betöltés. A publikus Armory szöveges felszerelésprojekció; az accounttranszfer/merge és a hirdetésfeladás követelmény-előnézet. A natív szerver és adatbázis nem része ennek a megvalósításnak vagy ellenőrzésnek.
