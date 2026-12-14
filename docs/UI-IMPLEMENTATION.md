# A Blazor UI megvalósítási jegyzete

Állapot: futtatható, öt nyelvű UI skeleton, szintetikus Functions háttérrel; magyar alapnyelvvel. A munka a meglévő Dalaran világ megvalósítási kiterjesztése; nem új arculat. A gyökérben lévő [DESIGN.md](../DESIGN.md) a megtartott történeti HTML-prototípus design-szerződése. A normatív palettát és a `.impeccable/design.json` tokenjeit nem írtuk át; ez a jegyzet a jelenlegi natív Blazor komponenseket és az eltéréseket rögzíti.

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
| `Pages/Armory.razor`, `Armory/ArmoryGrid.razor`, `ArmoryPager.razor` | `.armory-filters`, `.armory-grid`, `.armory-pagination`: 76 dummy karakter, szerveroldali keresés/szűrés/rendezés/lapozás; iLvl-, achievement- és Honorable Kills-ranglista. |
| `Armory/CharacterSheet.razor`, `EquipmentSlot.razor` | `.character-sheet`, `.paper-doll`, `.equipment-column`, `.weapon-slots`, 19 `.equipment-slot`; ugyanaz a komponens a publikus `/armory/{Realm}/{Id}` és saját `/characters/{Id}` nézetben. Stat-, két spec-, szakma- és achievementszakaszok. |
| `Armory/ItemTooltip.razor`, `ItemIcon.razor`, `Pages/ItemPage.razor` | `.item-link`, `.equipment-tooltip`, `.item-tooltip`, `.item-detail`: billentyűfókuszra/hoverre megnyíló tooltip és külön `/items/{Id}` oldal; szintetikus statok, külön megjelenési referencia és helyi ikon. |
| `Armory/ModelPreview.razor` | `.model-preview[data-model-state]`, `.model-canvas`, `.viewer-controls`, `.viewer-options`; tényleges helyi M2/BLP render vagy kifejezett betöltési/hiányzó/hibás/WebGL-állapot. |
| `Shared/LanguagePicker.razor` | `.language-picker`, `select[name=language]`: publikus, játékos- és adminfelületen elérhető nyelvválasztó, alkalmazás POST-tal és sütis megőrzéssel. |

A komponensnevek a `src/RealmPortal.Web/Components/` könyvtárhoz relatívak. A közös megjelenés forrása a [wwwroot/app.css](../src/RealmPortal.Web/wwwroot/app.css); az adat- és komponenshatárokat a [COMPONENTS.md](COMPONENTS.md) részletezi.

## Megőrzött vizuális rendszer

A Dalaran `.portal` változói a történeti tokeneket használják: `--rp-accent` szilvalila (`#654586`), `--rp-nav` sötétlila (`#2b203e`), `--rp-bg` törtfehér (`#f5f2f8`); a SHARD `--rp-gold`/`--rp-gold-bg` színe arany (`#86621e`/`#faf0d7`). A világos kártyák és mezők `--rp-surface`, a határolók `--rp-line` szerepét követik. A siker-, hiba-, információs és tárgyminőség-színek külön funkcionális CSS-változók.

Törzsszöveg: Segoe UI/system-ui, 14 px/1.5; főcím: 28 px/600; szakaszcím: 17 px/600; egyenleg: 38 px, tabuláris számjegyekkel. Dalaran és Icecrown Georgia szójelet használ, Chronicle rendszerbetűs 19 px/500 szójelet. A vezérlők legalább 44 px magasak, 7 px sarkúak; a kártya 12 px sarkú, 22 px belső térrel. A közös munkafelületek laposak, raszteres díszlet és generált képi elem nélkül. Az új itemtooltip elkülönülő sötét felületét és kis árnyékát alább külön rögzítjük.

| Sablon / szelektor | Jelenlegi különbség |
| --- | --- |
| Dalaran, alapértelmezett | Asztalon 186 px bal oldali navigáció; lila műveletszín és arany SHARD. |
| `.portal[data-template=icecrown]` | Sötét munkafelület (`#152335`), kékesfehér művelet (`#b9daf7`), világos arany SHARD (`#d9c18c`), `color-scheme:dark`; felső, tördelődő navigáció. |
| `.portal[data-template=chronicle]` | Fehér munkafelület, szürke felső navigáció, kékesszürke művelet (`#305b75`); a `.panel` keret és lekerekítés helyett alsó elválasztót használ. |

A sablonváltó a „Megjelenés és mintaadatok” lenyitható blokkban található. Az admin Arculat oldal külön előnézetet és dummy mentést kínál. A teljes témagyökér saját háttérszínt kap; a placeholder a `--rp-muted` színt örökli.

## Nyelvek és helyi Armory-média

A `Localization/{hu,en,de,es,ru}.json` katalógusok egyenként 551 szövegkulcsot és `code`/`culture`/`name` metaadatot tartalmaznak. A JSON-ok automatikusan felfedezhetők; hiányzó fordítás az angolra, majd a forráskulcsra esik vissza. A nyelvváltás antiforgery-védett `/culture` POST, `rp.language` süti és a dokumentum `lang` attribútuma együtt. A statcímkék, socket-színek, valamint a szintetikus itemadatok és Store-szabályok magyarázatai mind az öt katalógusban szerepelnek; a megjelenítés fordít, az adatmezők azonosítói változatlanok. A WoW class/race/spec/item/profession tulajdonnevek ellenőrzött lokalizált adat híján angolul maradnak; egyes dummy/Functions diagnosztikák forrásszövegre eshetnek vissza. Anyanyelvi német/spanyol/orosz lektorálás még nincs igazolva.

A `client/viewer.js` lokálisan bundle-ölt `wotlk-viewer-core` renderert használ: `CharacterBuilder` karaktert és felszerelést, `ItemBuilder` önálló weapon/helm/shoulder/shield modellt épít; a testtextúrás armor karakteren jelenik meg. A forgatás, kamera-reset, animációszünet, helmet/cloak kapcsoló és Dance működő vezérlő; csökkentett mozgásnál az animáció alapból áll. A renderer útvonal-/karakterváltáskor felszabadul.

Az ikonút a külön `AppearanceItemId` → `Item.dbc` displayId → `ItemDisplayInfo.dbc` InventoryIcon → helyi BLP → böngészőikon; sikertelen feloldásnál saját, általános SVG kategóriaikon marad. A dummy ItemID/stat nem a megjelenésként használt natív item tényleges adata. A `LocalMedia` csak az indexelt `.dbc/.m2/.skin/.anim/.blp` állományokat szolgálja ki a `/media/client` útvonalon. A saját kliensből kinyert `media/client/` Gitből és Docker build contextből kizárt, Compose-ban csak olvasható csatolás; játékfájl nem kerül a repositoryba vagy image-be. Részletek: [ARMORY-LOCALIZATION.md](ARMORY-LOCALIZATION.md).

## Reszponzivitás és visszajelzés

- 1100 px alatt a Store kategóriaoszlopa tördelődő vízszintes sor, a szűrők két oszlopba kerülnek.
- 760 px alatt egyoszlopos shell, tördelődő navigáció, 16 px főtartalmi oldaltér; a `.split`, `.fields-pair`, `.summary-grid` és `.equipment-grid` egy oszlop. A fiókfelirat és oldalsó mottó eltűnik, az egyenlegcímke teljes szélességű; a főcím 24 px, a beviteli mező 16 px.
- 700 px alatt a Store/Trade táblák címkézett blokksorok; a cellák `data-label` szövege adja a mobilcímkét. A szűrők egy oszlopba kerülnek. Más admin táblák `.table-wrap` burkolata helyi görgetést enged.
- Az Armory szűrője asztalon négy, 1100 px alatt három, 760 px alatt két oszlop; mobilon a kereső teljes sort foglal. A 900 px minimális szélességű Armory-tábla helyben görgethető, fejlécei nem törnek. A `p#armory-caption.armory-caption` felirat a görgethető régión kívül marad; a tábla `aria-labelledby=armory-caption` kapcsolattal kap nevet. A karakterlap asztalon felszerelés–modell–felszerelés szerkezet, alul három weapon slot; 1100 px alatt a modell felülre kerül, 760 px alatt a felszerelésoszlopok, weapon slotok és itemoldal egymás alá. A modellvászon magassága 380/360/320 px.
- A mezők és gombok `:focus-visible` állapota 3 px arany körvonal, 3 px eltolással. A státusz `role=status`, a központi hiba `role=alert`; a fontos tiltások szöveges magyarázatot is kapnak. `prefers-reduced-motion:reduce` esetén a gombátmenet kikapcsol.

Az equipment link `aria-describedby` kapcsolattal hivatkozik a tooltipre; a `.equipment-slot:focus-within` egér nélkül is megnyitja, az itemoldal pedig külön navigálható. Üres slot nem állít kitalált felszerelést. Hiányzó média mellett az adatnézet megmarad, a nem használható 3D vezérlők tiltottak.

Ez a megfigyelt megoldások jegyzéke, nem teljes WCAG- vagy képernyőolvasó-tanúsítás. A mobilmenü sok függőleges helyet foglal: tördelődik, nem összecsukható.

## Eltérések a történeti prototípustól

A natív skeleton teljes böngészőfelületet használ: `.shell` sarka 0 px és nincs külső kerete; a történeti prototípus 14 px-es befoglaló kerete és 196 px-es Dalaran navigációja helyett 186 px-es sín van. Ez a beágyazott vázlat szándékos adaptációja önálló alkalmazássá. A felső sávban realmválasztó, account, wallet és kijelentkezés szerepel; a sablonválasztó az alsó demóblokkba került.

A dashboard `.split` jelenleg minden asztali sablonon 1.3:1. A történeti szerződés Dalaran 1.35:1, Icecrown 1.6:1 arányt és Chronicle esetén egymás alatti jutalom-/egyenlegsávot ír le; ezek a pontos geometriák még nincsenek átültetve. A felső navigáció és a Chronicle lapos panelei megvalósultak, de a teljes prototípus-geometriával való egyezés nem állítható.

Az Armory szélesebb publikus munkafelületet használ (`.public-main` legfeljebb 1600 px). Az itemtooltip új, témák között egységes sötét adatfelület (`#152335` háttér, `#f0f5fb` szöveg), 7 px sarokkal és `0 6px 16px #15233525` árnyékkal. Ez a történeti „nincs árnyék” szabályhoz képest helyi komponenskiterjesztés; a gyökér design-tokenjeit nem módosítja.

A történeti DESIGN és a sidecar narratívájában maradt „planning-only / nem Blazor” állítás a korábbi HTML-demó státuszát írja le. A jelenlegi kód natív Blazor; a régi tokeneket és narratívát ez a bővítés nem írja felül. A sidecar forráshivatkozásai hordozható repository-útvonalakra lettek igazítva.

## Ellenőrzési bizonyíték és határok

A Playwright Store-nézetet rögzítő képei: `artifacts/dalaran-desktop.png`, `dalaran-mobile.png`, `icecrown-desktop.png`, `icecrown-mobile.png`, `chronicle-desktop.png`, `chronicle-mobile.png`. Az asztali kép 1440 px, a mobil 390 px széles, teljes oldalas felvétel. Ezek saját helyi böngészőképek, nem termékbe szállított képi assetek; az `artifacts/` könyvtár ignorált. Új shipping raster nem készült, így új képgenerálási provenance-bejegyzés sem szükséges.

A javítás utáni, 2026-12-14-i renderellenőrzés mind a nyolc friss helyi képet megnyitotta a `.impeccable/review/expansion/` könyvtárban:

| Kép | Megfigyelt bizonyíték |
| --- | --- |
| `armory-hu-desktop.png`, `ranking-en-desktop.png` | Magyar lista és angol Honorable Kills-ranglista, 76 karakteres lapozás, a táblán kívüli olvasható felirat. |
| `armory-ru-mobile.png` | Orosz mobil lista, teljes látható felirat és egy soros helyezésfejléc, a széles tábla helyi görgetési régiójában. |
| `character-en-desktop.png`, `character-ru-mobile.png` | Felszerelt M2 karakter, nyolc natív BLP ikon és a többi helyen értelmes fallback/üres slot; mobilon modell felül és egymás alatti felszerelés. Az orosz statcímkék fordítva, a WoW-nevek változatlanul jelennek meg. |
| `item-de-desktop.png`, `item-es-mobile.png` | Önálló fegyver, illetve karakteren mutatott armor; fordított stat- és szintetikusitem-magyarázat, külön dummy ItemID és megjelenési referencia. |
| `missing-media-mobile.png` | Egyértelmű helyimédia-hiány, tiltott rendervezérlők, megmaradó felszerelés- és statnézet. |

A képek a vizsgált minták sikeres renderét és a fallback ágat igazolják, nem a teljes későbbi médiakatalógust. Az `artifacts/armory-character-render.png` és `armory-item-render.png` korábbi, előzetes felvételek. Minden ellenőrzőkép helyi, ignorált bizonyíték; játékfájl vagy képernyőkép nem shipping payload. A generikus SVG-k saját vektoros fallbackek; új generált raster nem készült.

A `tests/ui/portal.spec.mjs` mindhárom Store-sablonon 320/390/768/1024/1440 px szélességen vizsgálja a dokumentumszintű vízszintes túlfutást; a célzott kattintási tesztek játékos/admin határt, claimet, pontos SHARD-ot, ajánlatérvénytelenítést, Store/Trade folyamatot és admin célválasztást ellenőriznek. Ez nem minden útvonalra kiterjedő vizuális regresszióteszt. A futtatási eredményt a [VERIFICATION.md](VERIFICATION.md) és a helyi `artifacts/` naplói követik.

A `tests/ui/armory.spec.mjs` öt nyelv sütis fennmaradását, statcímkéit, socket-színeit, itemmagyarázatát és változatlan WoW-neveit, a keresést/lapozást/rangsorolást, a 19 slotot, billentyűzetes tooltipet, itemoldalt, hiányzó célokat és média nélküli állapotot ellenőrzi; orosz saját karakterlapon 320/390/768/1440 px túlfutásvizsgálatot végez. A külön orosz Armory-regresszió 320/390 px-en a felirat láthatóságát, görgetéstől független helyét és a helyezésfejléc olvashatóságát vizsgálja. A katalógus kulcs-/helyőrző-egyezését a `check:locales` ellenőrzés követeli meg. A javított bővítés 23/23 sikeres UI/API tesztjét, 0 kihagyást és Release 0 warning/error eredményét a [VERIFICATION.md](VERIFICATION.md) külön bővítési szakasza rögzíti. A helyi renderképek külön kézi bizonyítékok; a CI nem tartalmaz kliensmédiát.

Minden karakter, termék, ár, aktivitás, stat és rangsor szintetikus; a műveletek a dummy Functions memóriáját változtatják. Nincs valódi WotLK account-hitelesítés, SOAP, SQL, fizetés, teljes natív ItemID-katalógus vagy saját RCL-template betöltés. A helyi ikon- és 3D-megjelenítő ténylegesen működik saját kliensmédiával, de nem élő szerver-inspect vagy teljes médiaprofil-tanúsítás. A publikus Armory nem tartalmaz accountazonosítót, goldot, bankot, inventoryt vagy adminadatot. Az accounttranszfer/merge és a hirdetésfeladás követelmény-előnézet; a natív szerver és adatbázis továbbra sem része ennek a megvalósításnak vagy ellenőrzésnek.

## Functions-bekötés folytatása

A megtartott felületek adatútja egységes HTTP Functions. A publikus Status már a backend realmvetületét rajzolja, loading/error/retry állapottal. A belépés backendhiba esetén külön, fordítható hibát mutat; cookie csak backend által ellenőrzött identitásból készül. Az admin realmpróba és supportmegjegyzés is Functions-választ használ. Új designvilág vagy CSS-módosítás nem készült; a Dalaran rendszer és sidecar megmaradt. Az öt katalógus 551 kulcsot tartalmaz. Ez a bekötés továbbra dummy; a korábbi Armory képi review nem az új hálózati hibakezelés tanúsítása. A célzott állapotok helyi renderképei és teszteredménye a VERIFICATION következő szakaszában szerepel.
