# Natív alapfunkciók — Monster

Az első natív kör: realmstátusz, meglévő WotLK accounttal belépés, új játékaccount regisztrációja, GM-alapú adminbelépés, saját karakterek és a publikus Armory/karakter/felszerelés lekérése. A Web továbbra csak HTTP Functions API-t hív. A dummy mód külön, a korábbi 28 regresszióval megmarad.

A natív adapter közvetlenül a meglévő MySQL 8.4-et használja. Az auth domain közös, realmenként külön character/world séma van. A regisztráció random 32 bájtos saltot és a core SRP6 verifierét tárolja, valamint inicializálja a realmcharacters sorokat egy tranzakcióban. Nincs külön portáljelszó vagy automatikus GM-jog. A belépés a natív jelszóformátumot, tiltást és a már beállított TOTP-t ellenőrzi. Az accountnév 1–17 ASCII betű/szám/aláhúzás; a regisztrációs jelszó 8–16 nyomtatható ASCII karakter, a meglévő jelszavak belépéskor 1–16 karakteresek lehetnek. A WotLK saját formátuma szerint a jelszó nem különbözteti meg a kis- és nagybetűt.

A Functions véletlen, lejáró munkamenet-tokent ad a Webnek. A Web titkosított, HttpOnly cookie-t készít; a backend token nem kerül bootstrap-adatba vagy kliensoldali JavaScriptbe. Natív módban a Functions figyelmen kívül hagyja az X-Demo szerepfejléceket, és minden védett kéréskor a tokenből, valamint az aktuális account-/GM-adatból ellenőriz jogosultságot. A globális vagy konfigurált realmre szóló GM-szint adminbelépést enged; a normál és admincookie külön marad. A Functions újraindítása új belépést igényel. Regisztráció és accountadat tartósan a meglévő SQL-ben él.

A karakter- és itemprojekciók valós SQL-adatot adnak. A publikus Armory nem kap accountazonosítót, goldot, bankot, inventoryt vagy hitelesítési adatot. A hiányzó mentett stat/spec/DBC-adat jelölt hiány marad; nem használunk szintetikus helyettesítést. Az achievement pontadat opcionális, a szerver meglévő Achievement.dbc fájljából olvasható; játékfájl nem kerül a repositoryba vagy image-be.

Az adminisztráció második köre külön leírást kapott: [NATIVE-ADMINISTRATION.md](NATIVE-ADMINISTRATION.md). Tartós portálbeállítások, GM-hatókörű karakterműveletek és FastForward Prepare/Apply már valódi SOAP-parancsúton futnak. A játékos Store/Trade/SHARD/jutalom és saját Unstuck vásárlási folyamata továbbra sincs natívan bekötve; nem kap dummy sikernyugtát.

Monster: eredeti `/root/wotlk` Compose-projekt és `wotlk` external hálózat. A meglévő MySQL `.2`, world `.3`, auth `.4` címe és konténere változatlan. Az új Functions `.20`, Web `.21`; IPv6 ugyanennek a hálózatnak a címei. Nincs új stack/network, natív image-build vagy importerfuttatás. A SOAP-admin körben külön felhasználói engedéllyel csak az aktív worldserver indult újra a már előkészített SOAP-bind betöltéséhez; az auth/SQL és parkolt realmek nem. A két új szolgáltatás célzott `up --no-deps` művelettel indul. Az SQL-felhasználó regisztrációhoz INSERT, a szükséges natív táblákra SELECT jogot kap; nincs root-jelszó a portálban.

A publikálás a meglévő `proget.ovinet.hu/eu-ronique-docker/acore` registrybe történik, két külön portál-image-dzsel, immutable verzióval és visszaellenőrzött digesttel. A meglévő native image-tagek és source lockok nem változnak. Az éles Web HTTPS mögé kerül, a Functions és SQL belső marad. A telepítés előtti/utáni nyugta megőrzi az eredeti konténerek, hálózat és konfigurációk azonosságát.

Forrás: a saját rögzített core `AccountMgr.cpp`, `SRP6.cpp`, `LoginDatabase.cpp` és DBC-struktúrái; [AzerothCore account séma](https://www.azerothcore.org/wiki/account). A MySQL-kliens [MySqlConnector 3.0.0](https://www.nuget.org/packages/MySqlConnector/3.0.0), MIT. A portál nem az AzerothCore GPL-forrását másolja be; a protokollt és az adatbázisszerződést önálló adapterrel valósítja meg.

## Üzemeltetési részletek

A Functions `Native.TotpMasterSecret` beállítása egyezzen a meglévő core `TOTPMasterSecret` értékével. Üres értéknél a natív tárolt TOTP secretet használjuk; konfigurált master esetén a core AES-128-GCM formátuma (ciphertext + 12 bájtos IV + 12 bájtos tag) érvényes. Hibás vagy üres, de nem NULL secret nem kerülhető meg kód nélküli belépéssel. A master titok kizárólag a szerver privát konfigurációjába való.

A mentett `character_stats` sorok a jelenlegi Monsteren hiányoznak, ezért a részletes statfül ezt jelzi. A talent/spec kiolvasás ebben a körben még nincs bekötve. Az iLvl a felszerelt item_template adatok átlaga, Shirt és Tabard nélkül; nem GearScore. A nézet nem élő inspect, és nem számolja újra a core statjait. Receptszám és üzleti szolgáltatások nem kapnak kitalált natív értékeket.

A `/health` csak folyamat-életjel, a `/health/ready` a Functions valós SQL/TCP státuszát ellenőrzi. Az aktív realm online jelzéséhez a realmlist állapota és a world port elérhetősége is kell. A parkolt realmek nem indulnak el a portáltól. Az admin SOAP-kapcsolat külön kapcsolati accountot használ, és csak az előkészített címek/portok engedélyezettek.

A célzott telepítés külön `portal.sh` helpert kap, a korábbi `docker.sh` és a natív indítási sorrend megőrzésével. Az image-env külön `local/portal.images.env`, így a meglévő `.env`, natív Compose és image/source lockok változatlanok. A publikált jelölt verzióját és digestjét a privát deployment repository `profiles/monster/portal.images.lock.json` fájlja rögzíti.
