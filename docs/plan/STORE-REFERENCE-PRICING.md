# Store-árazás: iLvl-referencia és Heroic felár

Állapot: 2026-12-16-án elfogadott terv, megvalósítva a0.5.0-RC2 jelöltben. Ellenőrzések: [verification](../STORE-REFERENCE-PRICING-VERIFICATION.md). A natív szerverkód változatlan.

## Ellenőrzött kiindulás

Forrás: a Monsteren telepített portal `858eaa1a744ed0ce56f09e6b21f9d16c1d6300ab`; az elemzett checkout `d8adccd07f54831d1e9ae1433fd42209b3b02e97` csak tesztszinkronizálásban tér el. Natív forrásreferencia: `2a359c8313577044307c9e878c759552a2c30cb1`.

Az olvasó SQL-ellenőrzések időpontja: 2026-12-16 11:42–11:49 UTC. Realm1 mentett Store policy revision25:

- Egy aktív, bevételi `Pre-ICC Epic+` szabály, `PriceMode=inherit`, alapár10, EoT-egységár1, EoF-egységár2. A referencia200 és a lépcső13 tárolva van, de az inherit mód nem használja ezeket.
- 5604 bevett, engedélyezett és árazott sor; 11 különböző ár, 10–190 SHARD; nincs kézi itemár-felülírás.
- Az iLvl200/213/226 Armor és Weapon minták egyaránt10 SHARD-osak. A különbségek jelenleg főként az emblemköltségből erednek.
- `StoreRuleEngine`: az inherit emblémaárat vagy alapárat választ. A régi ilvl mód egész SHARD/iLvl szorzót vár, ezért például10/200 arány nem adható meg természetesen. Az ilvl-step képlet `Base + ceil(max(0,iLvl-reference)/step)*value`, tehát lefelé nem skáláz, és közvetlenül a referencia felett egész lépcsőt ugrik. Heroic felár egyikben sincs.

Az elemzés bizonyítéka a checkout figyelmen kívül hagyott `artifacts/store-pricing-analysis/live-pricing.json` és `examples.json` fájlja. Kizárólag SELECT lekérdezések futottak.

## Javasolt ármodell

Az új, referencia szerinti arányos mód ajánlott alapértékei:

| Paraméter | Alapjavaslat |
|---|---|
| Referencia iLvl | 200 |
| Normal referenciaár | 10 SHARD, a mostani alapárból; szabályonként állítható |
| Heroic felár | 20%, szabályonként állítható, 0 kikapcsolja |
| Kerekítés | Legközelebbi egész; pontos félértéknél felfelé |
| Minimum | 1 SHARD |

`Ár = max(1, round(Referenciaár × ItemLevel / ReferenciaItemLevel × HeroicSzorzó))`

Normal esetén HeroicSzorzó1; igazolt Heroic itemnél1,20. Előbb az iLvl-arány és a felár kerül alkalmazásra, utána egyetlen kerekítés történik. Például10 × 258/200 ×1,20 =15,48 →15 SHARD. A köztes iLvl-ár kerekítése eltérő eredményt okozhatna.

Ez a választott lineáris modell: iLvl150 a referenciaár75%-a, iLvl250 a125%-a. Nem játékbeli statszámítás vagy drop rate becslés. Azonos szabály, iLvl és Heroic állapot mellett azonos ár keletkezik; a Vendor/Raid/World Drop eredet önmagában nem téríti el az árat ebben a módban.

| iLvl | Normal, SHARD | Heroic, SHARD |
|---:|---:|---:|
| 100 | 5 | 6 |
| 150 | 8 | 9 |
| 187 | 9 | 11 |
| 200 | 10 | 12 |
| 213 | 11 | 13 |
| 226 | 11 | 14 |
| 232 | 12 | 14 |
| 245 | 12 | 15 |
| 258 | 13 | 15 |

Ezek képletpéldák, nem minden cellához tartozik elérhető valódi itemváltozat. Az egész SHARD miatt közeli iLvl-ek ára egyezhet. A Heroic felár az iLvl-különbségen felül érvényesül: a két hatás szándékosan összeadódik szorzással. Ugyanazon itemcsalád Normal245/Heroic258 változata ezzel12/15 SHARD lenne.

Pontos számolás: a SHARD-összegek továbbra is egész számot tartalmazó stringek. A Functions BigInteger számláló/nevező párral számol, nem lebegőpontos pénzösszeggel. Pozitív adatoknál `n=B×L×(100+h)`, `d=R×100`, eredmény `max(1,floor((2n+d)/(2d)))`. A Web a backend számítását jeleníti meg.

## Heroic meghatározása és alkalmazási kör

Az elsődleges jel a natív `item_template.Flags & 0x8`, azaz `ITEM_FLAG_HEROIC_TOOLTIP`. A jelenlegi StoreTemplate már eltárolja a Flags mezőt; natív schema- vagy modulváltoztatás nem kell. A vizsgált bevett soroknál a portálban tárolt bit és a natív érték egyezik. Ellenőrzött ToC példa: Solace of the Defeated47041 Normal245, Flags0;47059 Heroic258, Flags8.

Referencia: [AzerothCore ItemTemplate.h](https://www.azerothcore.org/doxygen/db/d8b/ItemTemplate_8h.html). A saját szerver aktuális adata az irányadó.

- A Heroic itemváltozatot árazzuk fel. Nem lesz automatikusan Heroic minden olyan item, amely Heroic dungeonben is esik.
- iLvl vagy név alapján nem találunk ki Heroic jelölést. Hard Mode nem kap külön Heroic felárat pusztán a nehézség neve miatt; az iLvl már skálázza az árát.
- Alapértelmezésben Weapon és Armor kap arányos iLvl-árazást. Mount, Companion és Container külön, meglevő fix/emblem szabályt kap; ezeknél az iLvl általában nem használható közös értékmérőként.
- Eltérő Weapon/Armor/slot/quality referenciaárak a meglevő kategória- és szabályrendszerrel kezelhetők; nem kell itemenkénti árazás.
- Egy FF-importált vagy kézzel összeállított set alapértelmezett ára a már kiszámolt, kerekített item-egységárak × mennyiség összege. A setre nem kerül másodszor Heroic felár. Egy szándékos fix setár külön beállítás marad.

## Kapcsolódó forráshibák: az új árazás elfogadási kapui

Két konkrét eltérés került elő az elemzésben:

1. Muradin's Spyglass50340/50345 jelenleg bekerül, mert a Gunship loot a672/673 transportmapről `world` forrást örököl. Az origin label maga is Icecrown Citadel Raid. A631-es ICC kizárása önmagában nem fedi le ezt a kontextust. Az importernek a transport loot tényleges instance-környezetét is figyelembe kell vennie; ezen két ICC-eredetű item nem kerülhet a Pre-ICC kínálatba.
2. A vizsgált Solace of the Defeated47041/47059 és Solace of the Fallen47271/47432 változatok a natív adatbázisban léteznek, de a portálban Origins üres és Included0. A ToC scriptből létrehozott NPC- és cache/instance-forrásait is kezelni kell. Konkrét natív példa: Lord Jaraxxus34780 lootid34780, difficulty entry35216/35268/35269, statikus creature spawn0. A jelenlegi natív `instance_trial_of_the_crusader.cpp`604-es és1340-es sora SummonCreature-rel hozza létre. Az importer jelenleg a statikus creature/gameobject spawnokból indul, ezért az ilyen forrásokhoz hiányzik a feloldási út. A forrásreferencia ugyanitt külön10/25 Normal/Heroic cache-ID-ket is definiál.

A megoldás portáloldali forrásadapter és a meglévő natív SQL/DBC/script-szerződés olvasása. A cél instance/NPC/cache/difficulty szintű, verziózott forrásleírás, nem kézi ItemID-engedélylista. Scriptelt lootból sem válhat minden nem spawnolt NPC vagy chest automatikusan gyökérforrássá. Új forrás csak bizonyított, a natív verzióval egyező kontextussal vehető be; ismeretlen eset kimarad. AzerothCore/modul kódot itt továbbra sem módosítunk.

A megvalósítás éles ellenőrzése feltárta a ToC reference-loot lánc faction-feltételeit is: a35216/35269 creature loot1/2 referenciáján type6, player target0, team469/67 szerepel. E pontos pozitív team-feltétel teljesíthető, ezért a portal fel tudja oldani; az ElseGroup ágak VAGY, egy ág sorai ÉS kapcsolatot jelentenek. Ellentmondó team, ismeretlen/reference/negatív vagy összetett feltétel továbbra sem igazolt. Ez nem eredetforrás: a scriptelt instance/difficulty/loot lánc és az ICC-kizárás továbbra is szükséges, az item race/class korlátozása is megmarad. A javítás külön0.5.0-RC2 image-jelöltet kapott.

Az iLvl-ár és a Heroic felár kizárólag a bevételi szabályok után alkalmazható. Jó ár nem tesz engedélyezetté tiltott ICC/TEST/internal itemet. A forráskorrekció hatása külön szerepel az előnézetben, hogy az árváltozás és a kínálatváltozás elkülönüljön.

## Admin és player UI terve

A plan-ui-change skill komponens- és adatfolyam-szabályai alapján, a meglévő admin felületet bővítve:

| Elem | Felelősség |
|---|---|
| Meglevő admin Store oldal / szabálylista | Realm, mentett policy/revision és az API-hívások tulajdonosa |
| Meglevő StoreRuleEditor + kis PriceFields rész | Új arányos mód; Normal referenciaár, referencia iLvl, Heroic felár; szerkesztett másolat, esemény vissza a tulajdonosnak |
| PricePreview | Csak olvasó előnézet: régi/új ár, iLvl, Normal/Heroic és szabály; összesített olcsóbb/drágább/változatlan darabszám |

A beállítások módosításával az előnézet automatikusan, rövid késleltetéssel frissül. A késői válasz nem írhatja felül az újabb draftot. Csak az egyértelmű mentés ír policyt; a gépelés nem. Az API kis összesítést és lapozott példákat ad vissza, nem teljes katalógust a böngészőnek. Az előnézet ugyanazt a Functions árfüggvényt használja, mint a mentés és vásárlás.

A player gridben a végár és a Heroic jelölés látható, az item tooltip szintén feltünteti a változatot. A beállítások és a számítás technikai részletei az adminra tartoznak. Az öt locale portálszövege bővül; ItemName, iLvl, Normal, Heroic, Weapon/Armor és más WoW-kifejezések változatlanul angolok maradnak.

## Megvalósítás és kompatibilitás terve

1. Új, egyértelmű referenciaarányos PriceMode; referencia iLvl a meglévő mezőből, referenciaár az adott mód Value mezőjéből, új HeroicBonusPercent. Értelmes kontextusfüggő validáció: referencia>0, pozitív alapár, nemnegatív és korlátozott felár, a támogatott árméretbe férő teljes számítás.
2. Közös, pontos árfüggvény és admin ármagyarázat. Hiányzó/0 iLvl esetén referenciaár az alap, ismert Heroic bitnél a felár alkalmazható; forráskorlátozás ettől nem oldódik fel. Hibás konfigurációt elutasítunk.
3. DTO/UI bővítés a Heroic változattal, backendből származtatva. A meglévő Flags adat és PolicyJson tárolás elegendőnek látszik; új EF migráció előreláthatóan nem kell, ezt a megvalósításkor ellenőrizni kell.
4. Régi ilvl/ilvl-step/fixed/emblem módok jelentése megmarad. Az új arányos mód kiválasztása gearre kifejezett beállítás; az emblemár nem írja felül. A jelenlegi egyetlen közös szabályból gear és egyéb kategória szabály készülhet a meglévő kínálati feltételek megtartásával. A mostani rendszerben nincs kézi itemár; régi telepítések explicit override-jait az előnézet külön számlálja, nem tünteti el.
5. Az elfogadott policy minden érintett sort automatikusan újraáraz a saját MySQL-ben. Atomi policy/revision + materializált árfrissítés, mentett audit; a SQL rendezés és lapozás a végárat használja. Nincs böngészőoldali teljes katalógusszámolás.
6. Quote és dispatch a policy/catalog revisiont ellenőrzi. A még el nem indított régi ajánlatot a szabályváltás érvényteleníti; a már elküldött/függő kézbesítés a fagyasztott régi összeg és bizonyíték szerint rendeződik, utólagos átárazás vagy újraküldés nélkül.
7. Portal importer forráskorrekció, verziózott újraindexelés, ár- és kínálati hatáselőnézet. A végleges, elfogadott beállítás után célzott kétkonténeres Monster-telepítés és ellenőrzés, saját adatmentéssel. Natív kód/image/schema változás nélkül.

## Tervezett ellenőrzések

- Pontos referenciaár200-on; mindkét irány;150=8,200=10,245=12 és258 Heroic=15 a javasolt paraméterekkel.
- Kerekítés egyszer, pontos félérték, minimum1; azonos paraméterekkel az ár nem csökken növekvő iLvl mellett. A kerekítés miatti egyezés megengedett.
- Heroic felár0 és20%, natív bit0/8; Heroic dungeonben is eső, nem Heroic jelölésű item nem kap felárat.
- EoT/EoF eredet nem váltja fel a választott referencia-módot; azonos gearadat azonos árat ad. Régi módok és explicit fix kivételek kompatibilitása.
- Hiányzó/0 iLvl, hibás referencia és százalék, nagy egész összegek, API és Web közötti veszteségmentes adatátvitel.
- Set a kerekített unitárakból számol, Heroic szorzó egyszer; változott policy mellett régi quote nem teljesül eltérő összeggel.
- ICC Gunship50340/50345 kizárt a672/673 kontextus feloldásával is; a ToC Solace párok csak igazolt NPC/cache/instance-forrással kerülnek be; TEST/internal feltételek változatlanok.
- Előnézet és mentett ár egyezik, teljes bulk újraárazás, mentésütközés, régi válasz eldobása; admin/player lapozás és árrendezés; tooltip, öt locale, asztali és mobil elrendezés, kis válaszméret.

A felsorolt ellenőrzések a megvalósítás elfogadási terve; a konkrét bizonyítékot a verification dokumentum rögzíti.

## UI direction contract

Mode: Operate; extension, seed: none (pinned). THESIS: the admin can see the exact effect of reference-based prices before saving. OWN-WORLD: incumbent Dalaran/Icecrown/Chronicle surfaces, controls and tables. STORY: choose realm/rule, edit reference and Heroic surcharge, inspect bounded automatic before/after preview, save once. FIRST VIEWPORT: compact focused rule editing with pricing first; rule selection/global settings return through a back action. FORM: small price-fields and price-preview components, stable input state and backend-owned calculations. No new visual system or assets.

A felhasználó pontosítása alapján az Alliance/Horde korlátozás a meglévő StoreItemLink sorban, szett-tagoknál és ItemTooltipban jelenik meg; külön grid-oszlop és szűrő nem kell. A Functions a natív FlagsExtra és AllowableRace metszetét érvényesíti minden itemkategóriánál, ajánlatnál és kiküldés előtt. A karakterváltás a meglévő szülőkomponensben törli az előző ajánlatot; a megjelenítő komponensek továbbra is csak paramétert kapnak.
