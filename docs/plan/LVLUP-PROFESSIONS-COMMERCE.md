# LVLUP, szakmák, Store, Trade és fiókműveletek

Tervezési pontosítás, 2026-12-14. Minden prototípusadat helyi minta; natív fejlesztés, SQL-írás, SOAP-hívás vagy accountáthelyezés nem történt.

## Karakter LVLUP a FastForward modullal

A játékosoldali terméknév **Karakter LVLUP**. Két külön célfolyamat tartozik hozzá:

- **Prepare — új karakter:** saját, igazolt játékfiók + kaszt + csomag; az első megfelelő új karakterbelépésnél kötődik. Nem hozunk létre titokban karaktert, és nem célzunk vele egy már meglévő karakterre.
- **Apply — meglévő karakter:** RealmId + GUID + tulajdonosi verzió + csomag. Szintcsökkentés nem támogatott; azonos szinten felszerelés-/specváltás is lehet.

A felületi Prepare megnevezés a rögzített verzióban az `ff reserve` natív útjára képeződik le. A régi `ff prep/prepfor` magyarázó helyettesítő; a felhasználói fogalmakat nem kell a belső parancsnévhez igazítani. Apply az `ff apply`. Előnézet és tartós jobkövetés mindkettőnél kell.

| Célszint | Normal | Heroic | Pre-raid cél |
| --- | --- | --- | --- |
| 60 | Vanilla dungeon | Nem támogatott | Molten Core |
| 70 | TBC dungeon | TBC heroic dungeon | Karazhan |
| 80 | WotLK dungeon | WotLK heroic dungeon | ICC |

A Normal/Heroic eltérő lootforrás-készlet, nem pusztán iLvl-korlát. Pre-raidnél a natív policy szerinti nem raid loot, quest, crafting és PvE embléma-források jöhetnek szóba. A célraid nem jelenti azt, hogy abból a raidből osztunk lootot. Az ICC-kínálati korlát és a realm natív policyje megmarad.

Spec-mátrix: Warrior Arms/Fury/Protection; Paladin Holy/Protection/Retribution; Hunter Beast Mastery/Marksmanship/Survival; Rogue Assassination/Combat/Subtlety; Priest Discipline/Holy/Shadow; Death Knight Blood tank/Frost és Unholy damage; Shaman Elemental/Enhancement/Restoration; Mage Arcane/Fire/Frost; Warlock Affliction/Demonology/Destruction; Druid Balance/Cat/Bear/Restoration. A Druid Cat és Bear külön opció; a szerepkör a specből és a realm katalógusából adódik.

Képernyő: Prepare/Apply → játékfiók vagy karakter → kaszt → támogatott célszint → gearmód → specializáció → szerepkör/raidcél és kiegészítő policy → natív előnézet → tételes ajánlat. Gems/enchants/travel csak a natív modul támogatott, befagyasztott profilja szerint szerepel; nem találunk ki új SOAP-flageket.

Az admin Karakterkezelésében külön **FastForward LVLUP** művelet van. Ugyanezt a katalógust és validációt használja; saját realmhatókörrel, indokkal és auditálva. Az egyszerű GM-szintbeállítás külön művelet. A sikeres jobfelvétel nem teljesítés: queued/reserved → megfelelő belépés/biztonságos állapot → commit → teljesítési nyugta. Az admin nem vásárol kényszerűen SHARD-os csomagot a saját kezelőműveletéhez.

Az elfogadott Prepare-foglalás tartós; az ajánlat lejárata nem azonos a natív foglalás élettartamával. Megszakításkor a foglalás és a wallet egyeztetett állapota dönt. Régi gear megőrzése, második spec, mail és kiegészítő policy a natív FF blueprint szerint működik.

Forrás: [FastForward PREPARATION](https://github.com/mortoize/mod-fastforward/blob/1239791c0d7a55322200c3d9a40d3a577dcaef9b/docs/PREPARATION.md), [spec-mátrix](https://github.com/mortoize/mod-fastforward/blob/1239791c0d7a55322200c3d9a40d3a577dcaef9b/src/FFPreparationPolicy.h).

## Profession / recipes: implemented native boundary

The earlier intermediate-rank proposal is superseded by the deployed API1 module: fixed450/450, trainer/all for boost, recipes-all for existing450/450, native specialization and compatibility checks. No discovery switch, material package or automatic profession removal. Existing base + newly planned recipe unit prices apply; empty plans cannot be sold. Online requests queue for next human login. See [the implemented contract](../PROFESSION-EXECUTOR-CONTRACT.md).

## Store és Trade a játékosnavigációban

A Store aukciósház jellegű szerverbolt: **weapon, armor, pet és mount**, a teljes engedélyezett Pre-ICC kínálattal. A felhasználó elfogadta a korábbi raideket és a 3.3-as ötfős dungeonöket is magában foglaló, ICC-belépés előtti beszerzési utakat. Nem a FastForward szűkebb gearlistája vagy egyetlen iLvl-plafon dönt. Az EoT/EoF árreferencia és az adminfelülbírálat megmarad. A LVLUP, recepttanulás és szakmahúzás külön Szolgáltatások nézetben marad, nem bővíti ki a Store négy kategóriáját.

A Trade bármely natívan eladható **Epic item**, gold és teljes karakter SHARD-os játékospiaca. A Store Pre-ICC korlátja nem vonatkozik rá. Teljes karakternél minden karaktertartalom megmarad, minőségtől és kötéstől függetlenül; az account és wallet a forrásnál marad. A részletes tartalomjegyzék, letéti és zárolási követelmények: [Store és Trade](STORE-TRADE.md).

A prototípusban a Store szűrhető/lapozható mintakatalógust és helyi SHARD-mintarendelést, a Trade kereshető hirdetéseket és részletes vételi folyamatelőnézetet ad. Az adatok nem teljes WotLK-katalógust vagy valódi ItemID-ket képviselnek. Valódi hirdetésfeladás, letét vagy piaci átadás nincs.

## Admin autocomplete 1000+ karakterhez

A nagy dropdown helyett manuális találatválasztású combobox. Név/GUID/játékfiók keresés, realmhatókör, kaszt/szint/online jelölés, stabil RealmId + GUID + accountazonosító. Legalább két névkarakter, kb. 200 ms debounce, legfeljebb 12 találat oldalanként; pontos GUID-keresés külön támogatott. Az éles kérés szerveroldali, paraméterezett és kurzorral lapozott; nem küldjük le az egész karaktertáblát.

Régi keresés megszakítható és kérésverzióval védett a késői válasz ellen. A nevet szerkesztve a korábbi cél érvénytelenné válik és a művelet/megerősítés zárolt, amíg újra pontos találatot nem választanak. Enter az aktív találatot fogadja el, Escape bezár, nyilak navigálnak. Üres, betöltődő, hibás és túl sok találatos állapot külön látszik. Az admin API minden keresésnél és mutációnál ellenőrzi a realmhatókört.

A helyi UI három mintakarakteren szimulálja a keresést, nem 1000 karakteres backendterhelést igazol. A combobox szerkezete a [WAI-ARIA mintára](https://www.w3.org/WAI/ARIA/apg/patterns/combobox/) épül. Ugyanez a keresőminta használható adminban játékfiók és transzfercél kiválasztására is.

## Közös WotLK/portálaccount, transzfer és összevonás

A portálfiók maga a WotLK account, közös accountnévvel és jelszóval. A webes profil és wallet az AccountRef (AuthDomainId + AccountId) kiegészítése. Részletes követelmények: [accountmodell](ACCOUNT-MODEL.md). Realmváltás nem vált accountot; külön authadatbázisok azonos numerikus AccountId-ja nem ugyanaz a fiók.

| Folyamat | Jelentés |
| --- | --- |
| Karakter → másik saját WotLK account | Azonos realmű, egyetlen GUID ellenőrzött tulajdonosváltása; a célaccount friss igazolásával |
| Karakter → másik játékos WotLK accountja | A forrás és a fogadó külön elfogadása szükséges |
| Accountösszevonás | Karakterek és webes profil/wallet/rendelési jogutódlás rendezése egy megmaradó WotLK accountba |

A két egykarakteres UI-folyamat saját, látható forráskarakter-választót használ az aktuális WotLK account és realm szerint. A forrás a munkamenet accountja; a második saját account külön igazolandó transzfercél, nem egy szülő webes identitás gyermeke. Másik játékosnál külön RECEIVER WotLK account szerepel mintaként, tervezett meghívásos elfogadással. Az összevonási előnézet minden érintett mintakaraktert realmmel azonosít, és felsorolja a webes adatok egyeztetését. Paraméterváltás érvényteleníti az előnézetet; realmimport/export külön szolgáltatás.

Transzfer előtt ellenőrzendő: mindkét fél aktuális tulajdonjoga, MFA vagy egyenértékű megerősítés, karakter és botkontroll offline állapota, natív loginzár, célkapacitás, realm/frakció/DK-szabályok, büntetés és privilegizált account, piaci letét és függő rendelés. A pontos célaccountot nem szabad nyilvános kereséssel kiszivárogtatni. Másik játékosnál egyszer használatos, lejáró átadási meghívás és külön elfogadás szükséges; a mostani tervezés nem küld meghívást.

Az FF Prepare account+kaszt foglalás nem mozdul automatikusan: aktív foglalás blokkol vagy külön, egyeztetett megszüntetés/újrafelvétel történik. GUID-hoz kötött Apply és más függő művelet tulajdonosi verziót ellenőriz; nem futhat le utólag a régi tulajdonos jogán. Account-jogosultság, büntetés, jelszó, email, TOTP és addonbeállítás nem olvad össze automatikusan. A karakter GUID-hoz kötött adatait a natív átviteli szerződés őrzi meg.

Több karakteres összevonás először teljes kapacitás- és konfliktusellenőrzést készít. A végrehajtás karakterenkénti tartós fázissal, tulajdonosi verzióval és cache-frissítéssel naplózott. Félbeszakadás után nem mozgatja újra a már átadott karaktert. A forrásaccount nem törlődik automatikusan. A core egyszerű `character changeaccount` parancsa fontos alap, de önmagában nem teljes többoldali összevonási/trade-protokoll.

A korábbi fix10-es transfer/restoration korlátot a telepített core (`2a359c8313577044307c9e878c759552a2c30cb1`) már a konfigurált characters-per-realm értékből veszi. A későbbi portálfolyamatnak ezt kell lekérdeznie/érvényesítenie; nem vezetünk be saját fix limitet. A transfer továbbra sincs bekötve. A végrehajtáshoz célaccount-igazolás, offline állapot, tényleges tulajdonos-visszaolvasás és a natív/auth/PB/FF adatok egyeztetése szükséges. A SOAP/HTTP siker önmagában nem teljesítési nyugta.

Forrás: a telepített core [cs_character.cpp](https://github.com/mortoize/azerothcore-wotlk/blob/2a359c8313577044307c9e878c759552a2c30cb1/src/server/scripts/Commands/cs_character.cpp). Ez forrásellenőrzés, nem végrehajtott accountművelet.

Az accountösszevonás a webes kiegészítéseket is rendezi: walletnapló, függő fizetés/piaci művelet, rendelési jogutódlás és egyedi napi jogosultság. A meglévő ledger történet megmarad; nem nyers balance-felülírás történik, és az összevonás nem hoz létre új napi SHARD-ot. Adminjogok nem uniózódnak automatikusan. Az egykarakteres transzfer a webes profilt és a walletet a forrásaccountnál hagyja. Nincs külön portálidentitás-egyesítési szolgáltatás.

A Fiókok és transzfer UI jelenleg a folyamatot és ellenőrzési listát mutatja. Nem költöztet és nem von össze tényleges accountot.
