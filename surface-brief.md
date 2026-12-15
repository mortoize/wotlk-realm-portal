# Játékosportál és realm admin prototípus

Mode: Operate. Code-led, képalkotás nélkül. Terv és bemutatható minta, nem termékkód. A prototípus egyetlen scoped felület; nem használja a környező addon-prototípusok arculatát.

## Direction contract

THESIS: A játékos a karakterét és a szolgáltatását választja; az admin külön URL-en és külön navigációval kezeli a családi szervert. A napi jutalom állapota a jogosultságot és az átvételt külön mutatja.

OWN-WORLD: Dalaran lilás-arany szolgáltatási felület, bal oldali navigációval. Törtfehér munkafelület, szilvalila navigáció és elsődleges műveletek, arany a SHARD-hoz; olvasható rendszerbetű. A sablonváltó a szerkezetet is váltja.

STORY: Mai világba lépés nélkül nincs jutalom; claim módban megjelenik az átvételi gomb. A Dummy tetszőleges egész mennyiséget jóváír a helyi demóban. Az admin realmet és SOAP-címet állít, az adatlap próbaeredményt jelez.

A második UI-kör a meglévő Dalaran világ kiterjesztése. Külön játékos- és adminprototípus készül, közös adminváltó nélkül. A játékos a pénztárcától az ajánlaton és SHARD-foglaláson át a teljesítésig jut el; a bizonytalan eredmény nem indítható újra vakon. Az admin a szolgáltatásárat, providerállapotot, realmkapcsolatot, napi jutalmat és arculatot szerkeszti mintaállapotban. A felhasználó 2026-12-14-i döntése szerint a claim az adott szervernap végéig él. Minden ár és karakter szemléltető adat; nincs valódi hitelesítés, fizetés vagy hálózati végrehajtás.

A következő kiterjesztés: saját karaktereknél ingyenes Unstuck célhely-előnézettel, offline/online és hiányzó homebind állapotokkal; az adminban külön Karakterkezelés, indok és megerősítés; az Arculat alatt saját theme-manifest ellenőrzése és mintaaktiválása. Teljes saját Template RCLként a Web image-be épülne. Nem változik a vizuális világ, üzleti szolgáltatás vagy szerveradat; minden itt végrehajtható művelet helyi minta.

A negyedik kör pontosítása: a termék neve Karakter LVLUP, a FastForward Prepare (új karakter) és Apply (meglévő karakter) útjaival. Több szint, gearmód és a teljes ellenőrzött kaszt/spec-mátrix jelenik meg a játékosnál és adminnál is. Külön receptcsomag és szakmahúzás, Store, Trade és fiók/transzfer nézet készül mintaadatokkal. Az admin célválasztója dropdown helyett autocomplete; begépelés után újra kell választani pontos találatot. Új kép vagy vizuális világ nem készül.

Accountmodell-pontosítás: a portálfiók maga a WotLK account, közös accountnévvel és jelszóval. A webes profil, SHARD és rendelések az AccountRef kiegészítései. Realmváltás nem vált accountot. Karaktertranszfer és accountösszevonás van, külön portálidentitás-egyesítés nincs; a webes adatokat is az összevonás részeként kell rendezni.

FIRST VIEWPORT: Bal oldali Dalaran navigáció, jobb oldalon realm- és sablonválasztó. Fő tartalom: üdvözlés és a mai jutalom állapota, mellette SHARD-egyenleg. Alatta karakterlista szolgáltatási belépővel. A fő művelet a világba lépés után a SHARD átvétele.

FORM: seed: none (pinned). A felhasználó választása: „Dalaran – lilás-arany szolgáltatási felület”; a korábbi terv „bal oldali navigáció, szolgáltatási központ” elrendezését visszük tovább. Icecrown felső navigáció, Chronicle világos táblázatos elrendezés.

FINISH: "unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance"

A Store/Trade kiterjesztés a Dalaran arculatot őrzi. Aukciósház jellegű kategórialista és tömör eredménytábla, mobilon címkézett sorok. Store: teljes Pre-ICC weapon/armor/pet/mount katalógus, korábbi raidekkel és a 3.3-as ötfős dungeonökkel; Trade: eladható Epic item, gold, teljes karakter minden tartalommal. Keresés, célkarakter, minőség, slot, iLvl, rendezés és lapozás; a mintaszámok nem teljes adatbázis-méretek. A Store nézet első képernyőjén a négy kategória, a kereső és a találati lista eleje látszik, az ajánlat külön megerősítésre visz. A Trade első képernyője kategóriát, keresőt, eladót és SHARD csomagárat mutat.

## Constraints

Magyar feliratok; mobilon reflow; látható fókusz, 44 px gombok; valós fizetés nélkül. Minden mintaösszeg demonstráció. A prototípus határain belül minden megjelenített navigáció és művelet működjön.

## Runnable skeleton
The approved Dalaran world is ported into native Blazor components. This is an implementation extension, not a new visual world. Web and Functions run separately; all domain data is synthetic and mutable in memory.

## Armory and localization extension

Preserve Dalaran tokens and the existing Operate mode. Add a public dense Armory table with search/filter/page/ranking controls; use a locally scrollable table on small screens. Character detail follows the familiar equipment paper-doll structure, with real optional local model at center and separate item tooltip/detail. A persistent language form appears in public and authenticated headers. English game names remain data, never locale keys. No generated or redistributed game raster; fallback category SVGs are functional icons.

## Native foundations extension

Mode: Operate; extension of the incumbent Dalaran system. No new visual world, assets, tokens or DESIGN.md replacement. Native login uses the existing WotLK account and optional configured TOTP; registration clearly creates a game account without GM rights. The authenticated first viewport shows actual realm/character data and links to characters/Armory/status. Unsupported commerce and mutations have explicit unavailable states. GM character search is read-only and realm scoped; normal player navigation contains no admin entry. Real character detail keeps the familiar paper-doll while labeling stored data and missing stats/talents honestly. Preserve the existing five-language catalog and English game proper names.

## Native administration and user-facing corrections

Mode: Operate; extension/refinement of the approved Dalaran world. THESIS: actual human characters and safe, explicit administration are the work; internal component labels never occupy the user's interface. OWN-WORLD: preserve purple/gold and the existing light tool surfaces, repair shared header/sidebar/form/table geometry. STORY: visitor sees Mortoize's WotLK teszt szervere, chooses a realm, inspects a real rendered human character; a GM selects an exact target, previews and confirms an audited action. FIRST VIEWPORT: compact portal identity/navigation, realm selection in authenticated context, primary character task visible; equipment surrounds the actual model, not an infrastructure notice. FORM: seed: none (pinned), “Dalaran – lilás-arany szolgáltatási felület”. FINISH: "unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance".

Portal title is independent from realm names. Public/player views omit Functions/SQL/SOAP/debug and implementation banners, while actionable errors remain. Armory listing/count/ranking/search/direct detail exclude module-owned bots and configured auction bots. Private own-client media is actually deployed for models/icons. Admin uses persistent settings and audit, native SOAP preview/execute, realm scope and duplicate/stale request checks. No native core/module edit, replacement visual world or extra container/network.

## MySQL, reliable settings navigation and terminology (2026-12-15)

Operate extension, same pinned Dalaran contract above. Settings routes carry explicit section parameters; switching pages and browser history must update actual form content without document reload. Field groups remain small: RewardSettings owns daily mode/day boundary, CommerceSettings owns Store/Trade categories and fees, ProfessionPolicySettings owns skill/recipe policy, PaymentSettings owns provider metadata and secret replacement/clear. Each form copies the current session snapshot; a saved revision reloads fields, failed validation retains entered values. Controls show current state and busy/success/error feedback, work at390px and by keyboard. Game names, skills/stats, slots, sockets and binding text remain canonical English. Portal data is persisted through the Functions EF Core DAL in a separate MySQL database; connection details never enter player UI. A standalone read-only Playwright explorer drives actual menu links/history and captures both viewports. Preserve DESIGN.md and sidecar, no new world or shipping raster. Native commerce/reward fulfillment remains explicitly unavailable.


## Character rules, Armory and payments (2026-12-15)
Operate extension of existing approved templates; no replacement visual world or DESIGN change. List task path: identify character by search/realm, optionally narrow class/faction/level, compare a paginated semantic table or ranking, open exact detail. Search/realm lead and advanced filters are native details, table/list tools remain compact; localized controls fit390px without pushing all data belowfold. Character identity leads, then immediately visible section navigation; Equipment default retains real3D and19slots in a compact responsive composition, Stats/Talents/Professions/Achievements remain accessible without scrolling past gear. DOM model->equipment order matches mobile order. No new shipping raster. Admin action buttons explain unmet state requirements and automatically recheck selected target. Explicit profile-price matrix and payment form groups remain operable under current templates. Payment success means verified provider and committed ledger, never browser return. Confirmation and unavailable/needs-review states use the same accessible feedback grammar. Existing pinned Dalaran contract/FINISH above remains in force.
