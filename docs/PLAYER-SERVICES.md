# Native játékos-szolgáltatások

A portálfiók a WotLK account. A Web kizárólag Functions HTTP-hívásokat végez; a Functions ellenőrzi az aktuális accountot, a saját karaktert, a realm- és szolgáltatásbeállításokat, az ajánlatot és az elérhető SHARD-ot.

| Szolgáltatás | Teljesítés |
|---|---|
| Rename / Customize / Race Change / Faction Change | Saját, offline, nem bot karakter. A megfelelő `at_login` jelző SOAP-on kérhető; SQL-visszaolvasással igazoljuk az engedélyezést. A játékos a következő belépéskor fejezi be a változtatást. Már függő változtatás mellett nem rendelhető újabb. |
| FastForward Apply | Saját offline karakter, engedélyezett class/spec, 60/70/80 és gear kombináció; szintcsökkentés nélkül. Előnézeti plan hash, majd tartós natív request ID. A SHARD a natív `completed` állapotig foglalásban marad. |
| FastForward Prepare | A saját accounthoz és kiválasztott class-hoz tartozó foglalás a következő megfelelő új karakterhez. A natív modul köti a karakterhez az első belépéskor. A foglalás létrejötte még nem teljesítés. |
| Dungeon Master / Playerbots hozzáférés | Realmhez kötött accountjog, a meglévő `access` parancsok tartós műveleti nyugtájával. Aktív modul szükséges; meglévő hozzáférés, GM bypass vagy explicit helyi tiltás mellett nem indítunk vásárlást. A változatlan grant nem számlázható. |
| Saját Unstuck | Meglévő ingyenes folyamat, homebind/nagyváros és szükség esetén revive. Függő fizetős karakterművelettel nem ütközhet. |

A profession és recipe csomag az API1 natív modulhoz kapcsolódik, külön admin opt-innel. Fix450/450, trainer/all és specialization választható; online is kérhető, a következő normál játékosbelépéskor teljesül. A recipe csomag meglévő450/450 professionhöz ad hiányzó kompatibilis recepteket. [Pontos parancs- és bizonyítási szerződés](PROFESSION-EXECUTOR-CONTRACT.md). Trade, account-összevonás és karaktertranszfer továbbra nincs bekötve; natív kód nem változik.

## Árazás, ajánlat és pénztárca

- A szolgáltatások meglévő admin kapcsolói és árai érvényesek; nem engedélyezünk vagy árazunk át automatikusan semmit. A FastForward árát a level/gear mátrix adja.
- Az ajánlat öt percig él, saját accounthoz, karakterállapothoz, csomaghoz és beállításrevízióhoz kötött. Száz egyidejű, még érvényes ajánlat felett új ajánlat csak lejárat után kérhető. A régi, rendeléshez nem használt ajánlatok takaríthatók; a rendelésekhez tartozók megmaradnak.
- Az ajánlat egyszer használható. Ugyanaz a request ID és tartalom az eredeti rendelést adja vissza; eltérő tartalom 409. A felület szolgáltatás-, realm- vagy karakterváltás után eldobja a korábbi kérés későn érkező ajánlatát is.
- A SHARD egész számot ábrázoló decimális string, a számítás `BigInteger`. Foglaláskor a teljes egyenleg nem változik. A foglalás nem költhető el újra, és egy célkarakteren egyszerre egy portálrendelés lehet aktív.
- A fizetés jóváírása és a szolgáltatás levonása ugyanazt a pénztárcasort zárolja. `completed` állapot, negatív ledger és a foglalás feloldása egyetlen saját MySQL-tranzakcióban történik. Csak műveletspecifikus, igazolt fel nem használási nyugta oldhatja fel a foglalást; FF failed/expired önmagában nem ilyen bizonyíték. Profession no_changes esetén nincs levonás.
- SOAP-timeout, hiányzó/eltérő nyugta vagy folyamatmegszakadás nem siker és nem biztos hiba: a foglalás megmarad, vak újraküldés nélkül. A natív FF-foglalás visszavonása is natív nyugtát igényel; nem keverjük a még el nem indított helyi SHARD-foglalással.

## Állapot és egyeztetés

A játékos a **Műveleteim** oldalon ellenőrzi a saját rendeléseit. FF esetén a modul engedélyezett állapotai visszavonhatók; egy megkezdett karakterváltoztatás vagy moduleljárás nem kap hamis „visszavonva” visszajelzést. A lekérdezés akkor is elérhető marad, ha közben a szolgáltatás értékesítése szünetel.

Az **Admin → Szolgáltatásrendelések** csak az aktuális GM-joggal elérhető realmeket mutatja. Bizonytalan rendelés kézi lezárásához a teljesítést ellenőrizni kell; a felület külön visszaigazolást kér. A kézi egyeztetés legalább három perccel az utolsó állapotváltozás után lehetséges, és kizárólag a pénzügyi állapotot rendezi. Nem ismétel natív műveletet. A tényleges GM neve és az opcionális indok a műveleti naplóba kerül.

## Saját EF-adatok és telepítés

A hatodik migráció, `20261215141817_PlayerServiceOrders`, kizárólag a saját `realmportal` sémában hozza létre a `portal_service_quotes` és `portal_service_orders` táblát. A meglévő `portal_wallets`, `portal_ledger`, `portal_receipts` és `portal_audit` közös, tranzakciós használatban marad. A portálkonfiguráció gyökérsorán sorosítunk a meglévő dokumentumtár íróival. Nincs új natív SQL-írási jog, core-/modul- vagy új konténerigény.

Az operátor az ötödik migrációról készített EF SQL-t futtatja, meglévő mentés és sémarevízió-ellenőrzés után. A futó saját adatfelhasználónak továbbra is CRUD jog elegendő; DDL-jog nem szükséges. A két portálimage az eredeti stackben és hálózatban cserélhető, a natív szolgáltatások újraindítása nélkül.

A tesztek izolált MySQL-ben vizsgálják a foglalási/levonási versenyeket, az ismétlést, a tulajdonost, a lejáratot, a nyugták célhoz kötését és az adminhatókört. A böngészős native-shaped HTTP fixture a Web működését bizonyítja; nem bizonyít élő játékbeli teljesítést. Az élő elfogadás külön, a felhasználó saját tesztje marad.


## Egyszerűsített választás és natív foglalások

A játékos kiválasztja a szolgáltatást és a szükséges konfigurációt. A Web késleltetve, automatikusan készít lejáró, szerveroldalon ellenőrzött ajánlatot; nincs külön ajánlatkérő gomb. A teljes ár és a cél után egyetlen Megerősítés művelet indítja a foglalást. A konfiguráció változása, az online állapot vagy az ellenőrzés hibája érvényteleníti a korábbi árat. Későn érkező válasz nem írhatja felül az újabb választást; lejárt ár újraszámolódik.

A GET /api/v1/services?realm=... külön, hitelesített, realmenkénti katalógus. Az elérhető account-hozzáférést a saját core dm/playerbots access status parancsával ellenőrzi. Az ownAccess, GM-bypass vagy local grant miatt már érvényes DM/PB nem jelenik meg. Más account vagy realm válasza érvénytelen; hiba esetén nem kínálunk ellenőrizetlen vásárlást. A megrendelés továbbra újra ellenőrzi a jogosultságot.

A GET /api/v1/services/reservations?realm=...&before=... a bejelentkezett WotLK account saját ff list --kind reservation --state all eredményét vetíti ki, tízes lapokkal (a natív maximum50). A parancs accountját a szerver oldali session adja; a böngésző nem adhat meg másik accountot. Csak a megjelenítéshez szükséges profil, állapot, karakter és időpont jut el a Webhez; natív request ID, hibaadat és accountazonosító nem. Ez a lista a portálon kívül készített FF-foglalásokat is tartalmazhatja, és nem azonos a SHARD-rendelésekkel.

A háttéregyeztetés a meglévő Functions hostban fut, nem új konténerben. Tartós rendelési lease, egyszeri ledger és natív nyugta alapján helyreáll restart után is; műveletet nem küld újra.
