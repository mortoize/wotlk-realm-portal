# RealmPortal · WotLK portál

[Elkészült funkciók és hátralévő feladatok](docs/STATUS.md)
Saját szerveren futtatható játékos- és adminportál, Mortoize fejlesztése. Két Linux Docker image: Blazor Web és privát Azure Functions host. Azure, Service Bus és Azurite nem szükséges. A portálfiók a meglévő WotLK account; nincs külön jelszó. A kiegészítő portáladatokat külön MySQL-adatbázisban, EF Core DAL tárolja.

[English README](README.md) · [Dokumentációs tartalomjegyzék](docs/README.md) · [Teljes telepítési HOWTO](docs/INSTALLATION.md)

[Karakterek áthozásának és visszaállításának előkészítése](docs/CHARACTER-LIFECYCLE.md): Warmane-adatok lekérése, mentett kérelmek és a megőrzött törlések GM-keresője. A hiteles forrásellenőrzés és a natív létrehozás/visszaállítás még külön végrehajtási kapu; az előnézet nem ad és nem ír felül karaktert.

[Titkosított csomagfeltöltés és adminvizsgálat](docs/MIGRATION-EVIDENCE.md): rögzített előnézet, kézi forrásazonosító-elfogadás és egyedi forrásfoglalás. Az [Exporter Addon terve](docs/plan/TRANSFER-ADDON-HANDOFF.md) külön, későbbi feladat; a játékbeli létrehozás továbbra is a natív importerre vár.

[Accountösszevonás és karakterátadás](docs/ACCOUNT-MOVEMENTS.md): privát meghívás, mindkét WotLK account külön jóváhagyása és teljes Dummy-folyamat. A natív karaktermozgatás és a tartós accountlezárás még külön végrehajtási kapu.

## Gyors helyi próba

```sh
git clone https://github.com/mortoize/wotlk-realm-portal.git
cd wotlk-realm-portal
docker compose up --build -d --wait
```

Kezdőlap: http://localhost:17810/ · játékos: http://localhost:17810/login · admin: http://localhost:17810/admin/login · Armory: http://localhost:17810/armory.

Dummy játékos: TESTACCOUNT vagy FAMILYTEST; admin: SERVERADMIN; mintakód:123456. Valódi jelszót ne adj meg. A Dummy nem valódi vásárlás, SOAP vagy játékállapot; újraindításkor a mintaadatok elvesznek. Leállítás: `docker compose stop`.

## Natív használat

A [HOWTO](docs/INSTALLATION.md) külön kezeli az új családi/teszt környezetet és a portál hozzáadását egy meglévő WotLK stackhez. A [Compose-példák](examples/selfhost/README.md) kész natív image-eket használnak; ebben a repository-ban nem építjük vagy módosítjuk az AzerothCore-t és moduljait. A portál is ugyanabba a stackbe/hálózatba kerülhet. A védett `/setup` varázsló végigvezet a hiányzó konfiguráción és az első emberi globális GM létrehozásán; az SQL-jogokat az operátor készíti elő.

Natívan működik a közös WotLK-belépés/regisztráció, TOTP/recovery és levélküldés, szerverstátusz, saját karakterek és publikus Armory, karakteradmin/Unstuck, a bekötött karakterváltoztatások, FastForward Prepare/Apply és DM/Playerbots hozzáférés. A szolgáltatásválasztás automatikusan árat számol, egyszeri megerősítéssel, tartós SHARD-foglalással és nyugtaellenőrzéssel. A már meglévő hozzáférés eltűnik a kínálatból; a saját, portálon kívül készített FF-foglalások is listázhatók.

A [Store](docs/STORE.md) realm szerinti AH-kategóriákkal, konfigurálható minőség/iLvl/forrásszabályokkal, referencia-iLvl és Heroic árazással, FF-ből importálható vagy kézzel összeállítható itemszettekkel és igazolt játékbeli mail-kézbesítéssel vásárlásra kész tesztjelölt; adminaktiválásig szünetel. A [profession/recipe API1](docs/PROFESSION-EXECUTOR-CONTRACT.md) bekötve: fix450 boost, trainer/all, specialization és következő normál játékosbelépéskor teljesítés; külön admin opt-in szükséges. A [Trade](docs/TRADE.md) saját EF/MySQL letétkezelése, közös SHARD-foglalása és Functions API-ja elkészült; a játékos/admin felület dummy módban végigjárható. A natív jószágátadás a külön igazolandó belépési/mentési/cache feltételek teljesüléséig nem aktív. A napi jutalom beállításai nem jelentenek kész natív world-entry jutalomfeldolgozást. Hiányzó statlapot nem helyettesítünk kitalált adattal.

Öt UI-nyelv és egyszerű JSON-os bővítés; a WoW class/race/spec/skill/stat/item/spell/profession nevek angolul maradnak. Három megjelenési sablon, szerkeszthető profil és adminból állítható többnyelvű welcome/realmlist útmutató érhető el.

[Biztonság és levélküldés](docs/SECURITY-SETUP.md) · [Portáladatok/EF](docs/PORTAL-DATA.md) · [Játékos-szolgáltatások](docs/PLAYER-SERVICES.md) · [Docker image-ek](docs/CONTAINER-IMAGES.md) · [Üzemeltetés](docs/OPERATIONS.md)

Copyright ©2026 Mortoize · [MIT](LICENSE) · [Külső függőségek és kreditek](THIRD-PARTY-NOTICES.md).

## Javasolt addonok

A `/addons` belépés nélkül is elérhető: kereshető, lapozható lista a saját publikus WotLK addonok és karbantartott forkok legújabb Stable/RC ZIP-csomagjaival és telepítési útmutatóval. A GM a külön `/admin/addons` oldalon kezeli a forrásokat és a frissítést. Az EF/MySQL-adatokat és a frissítő workert a meglévő Functions konténer kezeli; nincs új szolgáltatás vagy szervermódosítás. [Beállítás és frissítés](docs/ADDONS.md), [ellenőrzés](docs/ADDONS-VERIFICATION.md), [Docker-jelölt és telepítési bizonyíték](docs/ADDONS-DEPLOYMENT.md). A natív Trade külön sessionre marad: [modulterv](docs/plan/NATIVE-TRADE-MODULE.md).
