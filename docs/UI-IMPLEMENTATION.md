# A Blazor UI megvalósítási jegyzete

Állapot: futtatható, öt nyelvű Blazor UI, külön dummy és natív Functions móddal; magyar alapnyelvvel. A jelenlegi Armory-, karakterművelet-, árazás- és payment-kört a dokumentum végi „Armory és payment folytatás” szakasz rögzíti. A korábbi skeleton-, dummy- és natív alapfunkciós szakaszok saját időpontjuk történeti bizonyítékai; korlátaik nem a későbbi kör aktuális állításai. A munka a meglévő Dalaran világ megvalósítási kiterjesztése; nem új arculat. A gyökérben lévő [DESIGN.md](../DESIGN.md) a megtartott történeti HTML-prototípus design-szerződése. A normatív palettát és a `.impeccable/design.json` tokenjeit nem írtuk át; ez a jegyzet a Blazor komponenseket és az eltéréseket rögzíti.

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

A `Localization/{hu,en,de,es,ru}.json` katalógusok egyenként 630 szövegkulcsot és `code`/`culture`/`name` metaadatot tartalmaznak. A JSON-ok automatikusan felfedezhetők; hiányzó fordítás az angolra, majd a forráskulcsra esik vissza. A nyelvváltás antiforgery-védett `/culture` POST, `rp.language` süti és a dokumentum `lang` attribútuma együtt. A statcímkék, socket-színek, valamint a szintetikus itemadatok és Store-szabályok magyarázatai mind az öt katalógusban szerepelnek; a megjelenítés fordít, az adatmezők azonosítói változatlanok. A WoW class/race/spec/item/profession tulajdonnevek ellenőrzött lokalizált adat híján angolul maradnak; egyes dummy/Functions diagnosztikák forrásszövegre eshetnek vissza. Anyanyelvi német/spanyol/orosz lektorálás még nincs igazolva.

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

## Functions-bekötés folytatása — korábbi dummy szakasz

A megtartott felületek adatútja egységes HTTP Functions. A publikus Status már a backend realmvetületét rajzolja, loading/error/retry állapottal. A belépés backendhiba esetén külön, fordítható hibát mutat; cookie csak backend által ellenőrzött identitásból készül. Az admin realmpróba és supportmegjegyzés is Functions-választ használ. Új designvilág vagy CSS-módosítás nem készült; a Dalaran rendszer és sidecar megmaradt. E szakasz ellenőrzésekor az öt katalógus 551 kulcsot tartalmazott. Ez a korábbi bekötés dummy volt; a korábbi Armory képi review nem az új hálózati hibakezelés tanúsítása. A célzott állapotok helyi renderképei és teszteredménye a VERIFICATION megfelelő történeti szakaszában szerepel.

## Natív alapfunkciók — Monster, 2026-12-14

A Monsterre telepített, javítás utáni natív runtime image-ek forrása `9f01cfb2fca8f0f6944dbcc6c07384365a45678f`, image-tagjük `foundations-9f01cfb2fca8`. A Web továbbra csak HTTP Functions API-t hív; az adapter a meglévő WotLK auth-, character- és world-adatbázisból dolgozik. Ez az aktuális natív megvalósítási kör. A fenti dummy képek, mintakarakterszámok és teszteredmények a korábbi körök bizonyítékai; nem a natív szerver adatai. Az adat- és üzemeltetési szerződést a [NATIVE-FOUNDATIONS.md](NATIVE-FOUNDATIONS.md) részletezi.

| Felület / felelős komponens | Natív viselkedés |
| --- | --- |
| `Pages/PublicHome.razor`, `Layout/PublicLayout.razor` | A natív nyitóoldal a WotLK accounttal való belépést, engedélyezett regisztrációt, Armoryt és státuszt kínálja. A `.portal[data-mode=native]` és a felső tájékoztatósáv megkülönbözteti a valós adatkapcsolatot a dummy módtól. |
| `Pages/Status.razor` | Valós realm-lista és szerverelérés; betöltés, Functions-/SQL-hiba és újrapróbálás külön állapot. Az online jelzés realmlist-állapotot és world TCP-elérést követel; nem teljes játékmenet-próba. A parkolt realmek offline maradnak. |
| `Pages/Login.razor`, `Pages/Register.razor` | A `/login` és `/admin/login` ugyanazt a meglévő játékaccountot és jelszót ellenőrzi, szükség esetén a már beállított TOTP-kóddal. A `/register` tényleges WotLK játékaccountot hoz létre GM-jog nélkül, majd visszavisz a belépéshez. A felület jelzi az accountnév-/jelszóhatárokat, a WotLK jelszó kis-/nagybetű-kezelését és az e-mail-megerősítés hiányát. |
| `Layout/AppFrame.razor`, `Shared/NativeDashboard.razor` | A játékos első nézete a hitelesített accountot, az aktív realm saját karaktereit és a karakterekhez/Armoryhoz/státuszhoz vezető linkeket mutatja. Üres accountnál megmondja, hogy új karakter a játékban készíthető. Natív módban nincs wallet-chip, Store/Trade-menü, napi claim vagy szolgáltatásindító. |
| `Pages/Characters.razor`, `Shared/CharacterRow.razor` | A saját lista és részletek a belépett WotLK accounthoz kötöttek. A natív sorok csak karakterlap-linket adnak; Unstuck- és szolgáltatásgomb nélkül. A privát részletek és a közös publikus `CharacterSheet` külön adatvetületből épülnek. |
| `Shared/NativeAdminOverview.razor`, `Pages/AdminCharacters.razor`, `Admin/CharacterSearch.razor` | Külön admincookie és GM-ellenőrzés; a normál játékos navigációjába nem kerül adminbelépő. A realmre szűkített, legfeljebb 12 találatos autocomplete név/GUID/account szerint keres. A kiválasztott karakter adatai és publikus Armory-linkje olvasható; módosító űrlap és végrehajtógomb nincs. |
| `Pages/Armory.razor`, `Armory/ArmoryGrid.razor`, `CharacterSheet.razor`, `EquipmentSlot.razor`, `Pages/ItemPage.razor` | A keresés, szűrés, lapozás és rangsor valós szerveradatból készül. A 19 felszereléshely, tárgynév, ItemID és iLvl tárolt karakter-/itemadatot használ; a tooltip és külön itemoldal ugyanazt az adatot jeleníti meg. A publikus vetület nem tartalmaz accountazonosítót, goldot, bankot, inventoryt vagy hitelesítési adatot. |
| `Shared/NativeUnavailable.razor` | A natívan még nem támogatott útvonal közvetlen megnyitása is kifejezett elérhetetlenséget és az áttekintéshez visszavezető linket mutat. A backend sem fogad el ilyen módosító parancsot; nincs dummy sikernyugta valódi accountra. |

A Store, Trade, SHARD, napi jutalom, FastForward, Unstuck, accounttranszfer/-összevonás, fizetés és adminmódosítás nem része ennek a natív körnek. A dummy mód korábbi mintafolyamatai külön megmaradnak. A natív munkamenet lejáró Functions-tokenből és titkosított HttpOnly Web-cookie-ból áll; a token nem kerül a megjelenített accountadatba vagy böngészős JavaScriptbe. A GM-jog, tiltás és TOTP állapotának változása a következő védett kéréskor érvényesül.

### Megőrzött rendszer, nyelvek és hiányzó adatok

A natív bővítés nem vezet be új vizuális világot, tokent vagy shipping képi assetet. A Dalaran lila/arany palettája, a közös CSS, a komponensgeometria és az Icecrown/Chronicle választás megmarad; a `DESIGN.md` és `.impeccable/design.json` változatlan. A fent rögzített történeti shell-, dashboardarány- és tooltipeltérések ettől nem rendeződtek automatikusan.

A magyar, angol, német, spanyol és orosz katalógus jelenleg **630 kulcsot tartalmaz nyelvenként**. A natív belépés, regisztráció, GM-korlátok, valós adatkapcsolat és hiányzó adatok feliratai mind az öt katalógusban szerepelnek. A sütis nyelvmegőrzés és `html lang` változatlan; az angol WoW-tulajdonnevek továbbra szerveradatok. Ez nem igazol anyanyelvi lektorálást.

A Monsteren hiányzó `character_stats` sorok helyett a statfül „Nincs mentett részletes statadat ehhez a karakterhez” állapotot ad. A talent/spec kiolvasás még nincs bekötve: a felület ezt jelzi, a spec helyén hiányjel maradhat. Nem készül szintetikus stat, talenteloszlás vagy receptszám. Az iLvl a felszerelt `item_template` értékek átlaga Shirt és Tabard nélkül; nem GearScore, újraszámolt core-stat vagy élő inspect. Az opcionális achievementpont-adat a meglévő helyi `Achievement.dbc` alapján oldható fel.

A 3D és az ikonút továbbra opcionális helyi médiát igényel. **A Monsteren nincs csatolt kliensmédiacsomag**: a natív karakterlap kifejezett „Helyi médiacsomag szükséges” állapotot, tiltott rendervezérlőket és saját SVG kategóriaikonokat mutat, miközben a valódi felszerelés- és itemadat böngészhető marad. A korábbi helyi M2/BLP renderpróba nem bizonyít Monsteren elérhető 3D-t. Kliensfájl nem került a repositoryba vagy image-be.

### Natív ellenőrzési bizonyíték és határai

A helyi `artifacts/native-integration-reviewed.log` a javítás utáni runtime-on **10/10 sikeres natív integrációs tesztet, 0 hibát és 0 kihagyást** rögzít. A kör valós realmstátuszt, regisztrációt, a létrehozott account tényleges játék-authserver SRP6 hitelesítését, privát játékosadatot, GM-realmhatárt és jogvisszavonást, tiltás/TOTP változását, tárolt Armory-/felszerelésadatot, HTTPS belépő/regisztráló UI-t, olvasási adminnézetet és lokalizált mobilnézeteket ellenőriz. Az authserver-próba kölcsönös bizonyítékot és realmlistát igazol; **nem lép be a játékvilágba**.

A javított `tests/native/foundations.spec.mjs` a játékoskép készítése előtt külön megköveteli a kész shellt és az üres karakterlista teljes tájékoztatását. Az Armory Irány mezője az opciókhoz illeszkedő kisbetűs `false`/`true` értéket használ; a teszt a Karakterek → Ranglista → Karakterek váltáskor a `false` → `true` → `false` értéksort ellenőrzi. Az új képeken a karakterlista növekvő iránya látszik, „Növekvő” felirattal.

A `artifacts/native-unit-final.log` **9/9 sikeres natív egységtesztet, 0 hibát és 0 kihagyást** rögzít. A korábbi `3625d4a` forrás sikeres CI-futása 9 natív egységtesztet és a megőrzött dummy kör 28 UI/API tesztjét igazolja. A javított `9f01cfb` forrás [49316090765 CI-futása](https://github.com/mortoize/wotlk-realm-portal/actions/runs/49316090765) e dokumentáció ellenőrzésekor még folyamatban van, lezárt eredmény nélkül; a korábbi siker nem igazolja ezt a futást. A korábbi 23/23 és 28/28 helyi eredmények saját történeti szakaszukhoz tartoznak; nem adódnak hozzá a mostani natív tesztszámhoz. A részletes nyugtát a [VERIFICATION.md](VERIFICATION.md) tartja nyilván.

A `.impeccable/review/native/` könyvtárban megnyitott helyi képek a következő konkrét állapotokat mutatják:

| Kép | Megfigyelt állapot |
| --- | --- |
| `native-register-desktop.png`, `native-register-mobile-ru.png` | Magyar asztali és orosz 320 px regisztráció; közös játékaccount, GM-jog hiánya, jelszóhatárok és az e-mail-megerősítés hiánya olvasható. |
| `native-login-success.png`, `native-login-error-ru.png` | Sikeres regisztráció utáni magyar visszajelzés és orosz hitelesítési hiba; account/jelszó/TOTP mezők. A sikerüzenet a regisztrációt igazolja, nem önmagában a belépést. |
| `native-player.png` | Belépés utáni, teljesen betöltött Dalaran játékos-áttekintés: hitelesített WotLK account, realm- és nyelvválasztó, saját karakterek/Armory/státusz linkek, valamint az üres lista tájékoztatása arról, hogy új karakter a játékban készíthető. A nem bekötött SHARD-, Store-, Trade- és karaktermódosító szolgáltatások korlátja is olvasható; nincs admin- vagy commerce-menü. |
| `native-status.png` | Lady Vajs'ir elérhető, a két parkolt realm offline; natív adatforrás és a státuszpróba határa megnevezve. |
| `native-admin-search.png` | Pontosan kiválasztott valós karakter, GM-olvasási nézet, realm/account/GUID és publikus Armory-link; végrehajtó művelet nélkül. |
| `native-armory.png`, `native-armory-mobile.png` | Frissített valós publikus karakterlista, „Növekvő” rendezési irány és lapozás asztalon, illetve 390 px-en; mobilon helyileg görgethető széles tábla, a felirat a görgetési régión kívül marad. A képen szereplő 353 karakter az adott rögzítés állapota. |
| `native-character.png` | Valódi felszerelt tárgyak a paper-doll körül, iLvl, mentettadat-jelzés, hiányzó helyi média és hiányzó részletes statadat. |

A natív lokalizációs teszt mind az öt regisztráló nézetet 320 px-en, az Armoryt 390 px-en is ellenőrzi dokumentumszintű vízszintes túlfutásra. A képek és a tesztek a felsorolt állapotokra adnak bizonyítékot; nem teljes útvonal-/eszközlefedettség, WCAG-, képernyőolvasó-, biztonsági vagy teljes médiaprofil-tanúsítás. A külön finish-review eredményét ez a jegyzet nem előlegezi meg. A képek helyi, ignorált ellenőrzési anyagok, nem shipping assetek.

## Armory és payment folytatás — 2026-12-15

Az ellenőrzött kód és a jelenlegi Monster-runtime forrása `40c55983c7cf0f3f8b9ce03c089fb4cff27189f2`, image-címkéje `foundations-40c55983c7cf`. A konkrét image-digeszteket a helyi capture receipt és a deployment lock rögzíti. A [folytatási brief](plan/ARMORY-PAYMENTS-FOLLOWUP.md) Operate + Read kiterjesztés: a Dalaran, Icecrown és Chronicle megmarad, új vizuális világ, generált kép vagy shipping raster nem készült. A korábbi „Monsteren nincs média”, „csak olvasó admin” és „nincs natív wallet” megállapítások a korábbi mérföldkőre vonatkoznak.

### Armory és karakterlap

Az első nézetben a cím, a Karakterek/Ranglista váltó, a név/guild kereső, a realm, a rendezési mérőszám és az eredménylista eleje látható. Az `ArmoryFilters` `.armory-searchbar` része asztalon 2:1 osztású, 760 px alatt egy oszlop. A `.armory-advanced` natív disclosure tartalmazza a Class/Faction/Level szűrést, a rendezési irányt és a 10/25/50 oldalméretet; az aktív finomszűrők száma külön jelölést kap. A keresés és a query kezelése továbbra a lap és a Functions feladata.

A szemantikus, 900 px minimális szélességű datagrid megmaradt helyi vízszintes görgetéssel. A felirat a görgethető részen kívül van; a karakternevek linkje ténylegesen legalább 44 × 44 px kattintási területet kap. Az admin `ArmoryPolicySettings` botkapcsolója alapból kikapcsolt, és a backend a listát, darabszámot, keresést, rangsort és közvetlen karakterlapot egyformán szűri. A Bot jelölés csak az engedélyezett publikus vetületben jelenhet meg; az admin saját botcélját külön kezelheti.

A `CharacterSheet` Equipment nézettel nyílik. Az azonosító és az Equipment/Stats/Talents/Professions/Achievements szakaszválasztó a modell előtt áll; a gombok `aria-pressed` állapotot adnak. A 19 slot és a valódi helyi modell asztalon két equipmentoszlop közé rendeződik. 1100 px alatt a modell az oszlopok fölé kerül; mobilon a két tömör equipmentoszlop megmarad, a három weapon slot alattuk egymás alá törik. A mobil modellvászon 240 px magas. A forgatás/reset/pause/Helmet/Cloak/Dance a külön, 44 px magas „3D beállítások” disclosure mögött van. Az itemtooltip és a külön itemoldal megmaradt; az aktuális tooltip `box-shadow:none` értéke felülírja a korábbi kör itt leírt árnyékát. A hiányzó natív Stats/Talents adat külön szöveges állapot, nem szintetikus helyettesítés.

### Karakterállapot és profilárak

A közös `CharacterActionRules` a látható tiltást és a friss céladaton végzett backendellenőrzést is meghatározza. Az admin kijelölt célja 5 másodpercenként frissül; ismeretlen állapotban a művelet tiltott. Azonos realm/karakter frissítése megőrzi az indokot és a kompatibilis draftot, revisionváltozáskor az ajánlatot érvényteleníti. Új cél inicializálja az alapértékeket. Apply a tényleges tulajdonost mutatja és küldi; Prepare szerkeszthető accountot használ. A Class/Spec vezérlők és a beadott érték összhangja a `40c5598` korrekció része.

A játékos saját Unstuckja ingyenes, offline előfeltétellel és cooldownnal; a halott offline cél revive-jelzője a következő játékbeli belépéskor teljesül. Ez nem igazol teljes játékvilágba lépést. A `PriceSettings` a nyolc külön level × gear mezőt `FastForwardPriceEditor` komponensre bízza; 60/Heroic kifejezetten nem támogatott. A mezők rejtett hozzáférhető címkéje szintet, geart és SHARD-egységet tartalmaz, a 440 px minimális szélességű mátrix mobilon helyben görgethető. Race Change, Faction Change, Character Transfer és Account Merge külön ára konfigurálható; ez nem kapcsolja be fizetős natív játékosteljesítésüket. Az adminakció ingyenes. Részletes feltételek: [NATIVE-ADMINISTRATION.md](NATIVE-ADMINISTRATION.md).

### Providerbeállítások és wallet

A natív admin Dummy/PayPal/Stripe módot konfigurálhat; a jelen telepítésben merchantkulcs és valódi vásárolható csomag nélkül a külső providerek nem aktívak. A `PaymentSettings` providerenként Sandbox/Live környezetet, azonosítókat és titoktárolási metaadatot kezel. Üres titokmező megtart, új érték cserél, explicit clear töröl; visszaolvasott secret nincs. A `PaymentCatalogEditor` külön EUR/HUF/USD és legfeljebb 40 csomag draftját kezeli; nincs automatikus árfolyamváltás, a meglévő rendelés adatai befagyasztottak.

A `NativeWallet` elérhető/foglalt/összes SHARD-ot, tesztként jelölt Dummy feltöltést, rendelési állapotot, folytatási linket és ledgert mutat. Első betöltéskor a loading, hiba + retry és betöltött állapot külön ág. Bizonytalan hálózati/5xx vásárlásnál megőrzi ugyanazt a kérésazonosítót és letiltja az új vásárlást; retry ugyanazt a kérést folytatja. Újratöltés után a backend a mentett rendelést az előzményből is folytathatja. Az alap `/wallet` nem keres kitalált rendelést; a tényleges `?order=` érték `@Order` paraméterként jut a komponenshez. A publikus `/wallet/return` semleges visszalink, önmagában nem jóváírás.

A Web csak típusos HTTP-hívást végez, SQL/SOAP és payment SDK kizárólag a Functions oldala. A portál saját MySQL payment journalja és egyedi ledgerkulcsa egyszeri jóváírást biztosít; refund/dispute `review` és foglalt wallet állapotot eredményez. Natív Store/Trade és fizetős játékosszolgáltatás továbbra nem teljesít. Részletek: [PAYMENTS.md](PAYMENTS.md), [PORTAL-DATA.md](PORTAL-DATA.md).

### Nyelvek, megőrzés és bizonyíték

Mind az öt katalógus jelenleg 925 szövegkulcsot tartalmaz. A portál utasításai fordíthatók, a WoW class/race/spec/item/profession/stat/skill/slot/rarity/socket/binding nevek és a Race Change/Faction Change játékakciók minden nyelven kanonikus angol értékek. A korábbi szakaszok megengedő lokalizációs mondatait ez a jelenlegi repository-szabály felülírja. Anyanyelvi lektorálás és teljes hozzáférhetőségi tanúsítás nem következik a kulcs-/glosszáriumtesztekből.

A forrás-, komponens- és képellenőrzés a jelenlegi extensiont a megtartott palettához és komponensnyelvhez illeszti. A `DESIGN.md` SHA256-ja `DDFF66A42A9CD43C5CD1B82B55A1B2D85553D3468C92EAAED37CD8B96D62656A`; a `.impeccable/design.json` SHA256-ja `2D4D0FA8010AB6F49F3B31A169A22DF84FF8751E43E8F1FAC08C327D922B4AD9`, változatlan. A történeti shell-, arány-, token- és narratívaeltéréseket ez a kör nem rendezi. Az egyszeri finish detector 34 advisory és 0 primary találata meglévő `app.css` szín/type/radius eltéréseket és a megtartott méretskála használatát jelzi; korrekció után nem futott újra.

Az ellenőrzött helyi képek a `.impeccable/review/armory-payments/` alatt vannak: tíz `selfcheck` kép helyi Dummy-adattal és valódi lokális modellel, natív publikus/admin képek és kontaktlapok 1440/390 px-en, valamint a hivatalos `first-viewport/desktop.png` és `mobile.png`. A mért selfcheck/natív minták dokumentumszintű overflow értéke false. Az eredeti natív képek kész Armory sort, valódi item/3D nézetet és őszinte Stats/Talents-hiányt mutatnak. A `wallet-initial-error`, `wallet-initial-recovered`, `wallet-provider-503` és `wallet-explicit-return` kontrollált helyi HTTP-stub bizonyíték; nem merchanttranzakciók. A friss natív FF Apply/Prepare és alapwallet képek valódi, saját ideiglenes tesztaccountot használnak. A képen szereplő összegek és karakterszámok az adott fixture/rögzítés értékei.

Az aktuális `40c5598` forrás **114 .NET/MySQL + 38 UI/API + 30 natív + 1 olvasó explorer** ellenőrzése sikeres; [CI 49492763467](https://github.com/mortoize/wotlk-realm-portal/actions/runs/49492763467) zöld. A tiszta, egymás után futtatott natív kör `artifacts/followup-native-tests.log` nyugtája 30 passed (5.8m), a JSON expected/skipped/unexpected/flaky értéke 30/0/0/0, a folyamat kilépési kódja 0. Az előző fixture-ütközéses kísérlet nem számít sikernek; ezt a végső futást nem a korábbi `a9dd5c5` eredményéből állítjuk. Ugyanazon friss reviewer **scoped Verdict Pass: ship** eredménye az F1–F6 findingot mind resolved állapottal lezárta; a Spec-korrekcióban sem talált lényeges regressziót. Ez a javítások minősítése, nem új teljes felületi review. A részletes futási nyugta a [VERIFICATION.md](VERIFICATION.md) feladata.

A végső megőrzési ellenőrzés sikeres: öt meglévő natív szolgáltatás változatlan, ebben a fázisban natív restart nem volt; 124 konfiguráció, 37 eredeti account identitása, valamint 74 korábbi nyugta és 74 audit megmaradt. Az összes fixture-cleanup befejeződött, ideiglenes account nem maradt. A megszakadt fixture által érintett három globális mező a fázis előtti saját SQL-mentés pontos értékére, revisionellenőrzött admin API-val visszaállt. A portál saját SQL-fiókja továbbra csak a saját adatbázis CRUD-jogait használja; a natív core és modulok nem módosultak.

Merchantkulcs, külső Sandbox/Live vásárlás, teljes játékbeli login, minden útvonal/sablon/szélesség képi újraminősítése és teljes médiakatalógus-tanúsítás nincs igazolva. A 320/390/768/1440 px, 44 px célok, loading/error/empty/disabled és öt nyelv a brief minőségi kapui; a 1440/390 képek önmagukban nem bizonyítanak minden kaput. Az itt rögzített review-megfigyelés Dalaranra vonatkozik; Icecrown/Chronicle megőrzése nem új teljes vizuális minősítés.
