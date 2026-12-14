# Store és Trade — aukciósház jellegű SHARD-piacok

Felhasználói pontosítás és elfogadott Pre-ICC-értelmezés, 2026-12-14. Tervezési dokumentum; a UI helyi mintaadatokat használ. Nincs valódi itemkatalógus-import, fizetés, letét vagy szervermódosítás.

| Szempont | Store | Trade |
| --- | --- | --- |
| Eladó | A szerver | Másik játékos |
| Tartalom | Weapon, armor, pet és mount | Eladható Epic item bármely tárgyosztályból; gold; teljes karakter |
| Tartalmi határ | Minden ICC-belépés előtt megszerezhető tartalom, korábbi raidekkel és a 3.3-as ötfős dungeonökkel együtt | Nincs Pre-ICC plafon; az Epic és natív átadhatósági feltétel az önálló itemekre vonatkozik |
| Ár | Fix egész SHARD, EoT/EoF referencia és adminárszabály | Eladói egész SHARD csomagár; előre látható díj |
| Készlet | A teljes engedélyezett realm-katalógus | Ténylegesen ellenőrzött, letétbe foglalható játékos-eszköz |
| Közös UI | Kategóriák, keresés, soros lista, rarity, rendezés és tételes előnézet | Ugyanez, eladóval, mennyiséggel, díjjal és lejárattal |

## Store: a teljes Pre-ICC kínálat

Az elfogadott határ: **minden ICC-n kívüli, ICC-belépés előtt megszerezhető tartalom, korábbi raidekkel együtt**. A korábbi dungeonök és raidek, ToC/ToGC, a 3.3-as Forge of Souls/Pit of Saron/Halls of Reflection, valamint a megfelelő crafting-, quest-, vendor-, PvP-, esemény- és gyűjteményi források is katalogizálandók a realm tényleges hozzáférhetősége szerint. Ez nem a FastForward szűkebb dungeon/pre-raid gearkészletének másolata.

Nem puszta iLvl-korlát. Az ItemID-hoz legalább egy engedélyezett beszerzési út kell, ICC-ből származó kötelező token/drop/questelőfeltétel nélkül. Több forrásnál az engedélyezett alternatíva is számít. ICC-n kívüli vendor helye önmagában nem elég, ha a vásárlás ICC-tokent követel. Az EoF-ért ICC-belépés nélkül megvehető felszerelés viszont nem esik ki pusztán magas iLvl vagy raidhez hasonló neve miatt. A realm progressziós fázisa és forrásadatai külön, verziózott policy részei. Ismeretlen eredet nem állítható biztos Pre-ICC-ként; katalógusfelülvizsgálati ügyként látszik, nem csendes hiányként.

Weapon és armor az itemkatalógus tényleges kategóriái: fegyverek, távolsági fegyverek, páncélok, pajzs, offhand/relic, köpeny, gyűrű, nyak és trinket. A besorolás a realm itemadataiból jön. **Nem csak Epic:** minden engedélyezett, játékos számára megszerezhető minőség böngészhető; a Legendary/Heirloom sem kap automatikus, kitalált minőségtiltást. Teszt-, GM- és forrás nélküli rejtett tételek nem válnak kínálattá attól, hogy van template-jük.

Pet és mount külön katalógus: tárgyból tanult és natívan támogatott közvetlen spell-grant is lehet, pontos ItemID/SpellID-val. Már ismert állapot, riding/szint, faj/frakció, profession, egyediség és natív előfeltételek ellenőrzendők. A Store átvállalja a beszerzési utat; nem állítja, hogy a játékos teljesítette az eredeti bosskillt, reputációt vagy questet. A használati feltételek és az esetleges külön szolgáltatások világosan látszanak.

Táska, gem, enchant, glyph, consumable, alapanyag és receptitem nem Store-kategória. A korábban elfogadott LVLUP, recepttanulás és szakmahúzás külön Szolgáltatások nézetben marad; az FF csomag belső gem/enchant tartalma saját natív profiljához tartozik.

### Böngészés és vásárlás

Asztalon bal kategórialista, mellette kereső és tömör eredménytábla. Oszlopok: ikon/tárgynév és rarity, forrás/slot, szükséges szint és iLvl, SHARD-ár, ajánlat. Mobilon a kategóriák tördelődnek, a sorok címkézett mezőkké alakulnak. A valódi ikon a helyi ItemPresentation/médiacsomagból jönne; a jelenlegi minta nem használ kitalált ItemID-t vagy tárgyképet.

Név/forrás keresés, kategória, minőség, slot, iLvl-tartomány, célkarakter és szint/kaszt szerinti használhatóság, név/ár/iLvl rendezés és lapozás. Az éles listázás szerveroldali, indexelt és kurzoros; a teljes adatbázis nem kerül a böngészőbe. A minta helyi listán szemlélteti ezt, nem terheléspróba.

Az ajánlat befagyasztja az AccountRef-et, RealmId/GUID/tulajdonosi verziót, ItemID/SpellID-t, mennyiséget, kötést, egyediséget, katalógus-/forrás-/policyverziót, árat és árverziót. Célváltás új megerősítést igényel. A Store-ban BoP raidfelszerelés is adható, ha a katalógus engedélyezi: ez új bolti teljesítés, nem egy játékos kötött tárgyának kereskedése. A natív kézbesítés és nyugta külön adapterkövetelmény.

## Trade: Epic item, gold, teljes karakter

**Önálló item:** pontosan Epic minőség, nem „Epic vagy jobb”. Bármely tárgyosztály — weapon, armor, gem, recept, alapanyag, mount/pet tárgy stb. — jöhet, ha a realmben ténylegesen Epic és a konkrét példány eladható. A Store kategória- és Pre-ICC-szűrője nem vonatkozik rá. ICC eredetű Epic BoE is hirdethető, ha natívan átadható.

A Quality=4 szükséges, de nem elég. Tárgypéldány-GUID, jelenlegi tulajdonos, mennyiség, kötés, ideiglenes enchant, egyediség, enchant/gem/random-property állapot, loot/trade/mail/AH/escrow zár és natív átadhatóság ellenőrzendő. A template bonding mezője önmagában nem bizonyít eladhatóságot. A rövid raid-BoP átadási ablak nem jogosít tetszőleges webes vevőnek értékesítésre. A natív mail/trade flag-ek nem használhatók accountbound/soulbound korlát megkerülésére.

**Gold:** pontos, pozitív egész copper mennyiség, olvasható gold/silver/copper megjelenítéssel. A hirdetés teljes csomagára SHARD; ez nem a szerver külön Gold↔SHARD váltójának árfolyama. Natív eladói fedezetfoglalás és pénzmaximum-ellenőrzés kell.

**Teljes karakter:** egy GUID azonos realmű tulajdonosváltása, minden karakterhez tartozó tartalommal. Nem kell és nem szabad kiszűrni a nem Epic vagy soulbound tárgyakat a teljes karakterből.

### A teljes karakter tartalomjegyzéke

- Szint, kaszt/faj, talentek/spec-ek, glyph-ek, spellek és tanulási állapotok.
- Felszerelés, táskák és tartalmuk, saját bank, minden minőségű és kötött tárgy, gem/enchant, durability és random property.
- Karaktergold és karakterhez kötött valuták.
- Szakmák, skill/rank, szakmaágak és ismert receptek.
- Tanult mountok, companion petek és karakterhez tartozó combat petek.
- Quest/reputation/achievement és egyéb natív, GUID-hoz kötött progresszió.
- Rendezett levelezés és mellékletek; minden személyes asset tételesen azonosítható.

Az account, jelszó, email, MFA, SHARD-wallet, webes adminjog, más karakter és guildbank nem része a vételnek. Accountszintű PB/DM/FF jogosultság nem válik automatikusan karaktertartalommá. Guild leader, aktív guildjogok, arena/team és további tagságok külön, előre látható native policy szerint kezelendők; guildbanktartalom nem adható el saját karakterassetként.

Függő aukció, bid, COD, letét, rendelés és FF-feladat előbb rendezendő vagy blokkol. Levelezési melléklet nem veszhet el csendben. A listing snapshot után érkező mail, gold, tanult spell vagy más változás érvényteleníti az előnézetet, vagy a natív zárolásnak kell megakadályoznia. Karakterlogin és botkontroll zárolása, tulajdonosi verzió és a teljes manifest ellenőrzése szükséges. Ha a natív adapter ezt nem tudja igazolni, a karaktereladás nem aktiválható.

### Közös piaci elszámolás

Hirdetés → natív eladói letét → hiteles listing → vevői SHARD-hold → kétoldali/vevői megerősítés → egyszeri assetátadás → teljesítési nyugta → díj és eladói SHARD jóváírás. Ismeretlen eredménynél egyeztetés, nem vak ismétlés/refund. Saját hirdetés vétele tiltott; az asset nem foglalható két helyre. Gold- és karakterhirdetés nem kap Epic-követelményt.

A hirdetés áránál a teljes vevői fizetendő, díj és eladói nettó külön ismert. A mostani minta 0 SHARD szemléltető díjjal mutat folyamatot. A hirdetési idő és díj adminbeállítás; a két külön UI-minta mentései nem szinkronizálnak egymásba.

## Admin és adatforrások

Realmhez rendelt katalógusprofil, forráscsoportok és ItemID/SpellID kivételek; hiányzó eredet és ár jelentése; EoT/EoF referencia, fix ár és indokolt felülbírálat; karakterfeltételek, stock/limit, előnézet és publikálás. A teljes Pre-ICC alapkövetelményt nem helyettesíti egy néhány elemű kézi showcase. Trade oldalon kategóriák, Epic/native-validáció, díj, lejárat, listing/letét, felfüggesztés, vita, eredeti manifest és egyeztetés kezelendő. Minden policy verziózott és auditált.

Adatút: Web → Functions → world/characters/auth SQL-olvasás és típusos natív SOAP-adapter. A teljes forráskatalógus több adatból áll: item_template, loot/vendor/quest/crafting/discovery táblák, DBC spell- és skilladatok, realm progresszió és egyedi modulok. Nem követel új szolgáltatást, image-et, Service Bust vagy külső internetes item API-t.

Források: [AzerothCore item_template — kategóriák és Quality](https://www.azerothcore.org/wiki/item_template), [saját Item::CanBeTraded](https://github.com/mortoize/azerothcore-wotlk/blob/627ae8595ca9d72ba6113e699161c976e2e506af/src/server/game/Entities/Item/Item.cpp), [item_instance](https://github.com/azerothcore/wiki/blob/master/docs/item_instance.md), [character_inventory](https://www.azerothcore.org/wiki/character_inventory), [mail](https://www.azerothcore.org/wiki/mail). Az adatbáziskapcsolat és SQL-olvasás nem kész letéti vagy teljes karakterátadási protokoll.
