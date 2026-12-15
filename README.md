# RealmPortal · WotLK portál

Futtatható, ötnyelvű Blazor portál és külön **Azure Functions backend**, két saját Docker image-ben. Saját szerveren fut, kötelező Azure-előfizetés, Service Bus vagy Azurite nélkül. A natív AzerothCore és moduljai külön projektek, itt nem építjük vagy módosítjuk őket.

Két explicit backendmód van:

- **Dummy** (helyi alapbeállítás): minden játékadat szintetikus, nincs SOAP/SQL/fizetési kapcsolat. A teljes korábbi szolgáltatásváz kattintható.
- **Native**: valódi szerverstátusz, WotLK account regisztráció és SRP6/TOTP belépés, GM-alapú adminbelépés, saját karakterek és publikus Armory/felszerelés lekérése a meglévő SQL-ből. Nincs külön portálfiók vagy portáljelszó. Külön MySQL-adatbázisban, EF Core-on tárolt, hatókörhöz kötött adminbeállítások, előnézett SOAP-karakterműveletek és FastForward Prepare/Apply is elérhető. Játékosként saját Unstuck, karakterváltoztatások, FastForward és Dungeon Master/Playerbots hozzáférés is kérhető, saját MySQL-ben tárolt SHARD-foglalással és nyugtával. [Natív játékos-szolgáltatások, korlátok és egyeztetés](docs/PLAYER-SERVICES.md). Store/Trade és a recipe/profession csomagok natív teljesítése még nincs bekötve.

Monster tesztpéldány: **https://wotlk.ovinet.hu/**; admin: **https://wotlk.ovinet.hu/admin/login**. Natív módban a meglévő játékaccountot kell használni; a dummy account és mintakód nem használható. [Natív működés és korlátok](docs/NATIVE-FOUNDATIONS.md), [adminisztráció és Armory-javítások](docs/NATIVE-ADMINISTRATION.md), [Monster overlay és célzott telepítés](deploy/monster/README.md).

## Accountbiztonság és levélküldés

Közös játék-/portál-TOTP, egyszer használatos recovery kódok, e-mail-igazolás és jelszó-helyreállítás, Microsoft 365/Gmail/SMTP levélküldés, öt nyelvű sablonok és védett telepítési varázsló: [beállítás és helyreállítás](docs/SECURITY-SETUP.md). A csomag saját MySQL-t és tartós Functions security volume-ot használ Native módban.

## Helyi dummy indítása Dockerrel

Előfeltétel: Docker Engine/Desktop és Docker Compose v2.

```sh
docker compose up --build -d --wait
```

- Játékos: **http://localhost:17810/login**
- Admin: **http://localhost:17810/admin/login**
- Publikus Armory: **http://localhost:17810/armory**
- Állapot: **http://localhost:17810/status**

Játékosként `TESTACCOUNT` vagy `FAMILYTEST`, adminként `SERVERADMIN`; **mintakód: `123456`**. Valódi jelszót ne adj meg. A kód nem SRP6-hitelesítés vagy valódi MFA. Ez a skeleton helyi kipróbálásra készült; a port alapból csak loopback interfészen figyel.

Az alapbeállítás módosítható a [.env.example](.env.example) alapján létrehozott `.env` fájlban. A Functions alapból csak a belső Docker-hálózaton érhető el. A belső service key a Web → Functions hívásokhoz kell, és nem kerül a böngészőbe. A két image nem root felhasználóval fut.

```sh
docker compose ps
docker compose logs --tail=80 web functions
docker compose stop
```

A dummy állapot a Functions folyamat memóriájában él; újraindításkor elvész. A játékos az Áttekintés → Világba lépés szimulálása alatt a saját dummy állapotát külön is visszaállíthatja. A `web-keys` volume a cookie titkosítási kulcsait, a `functions-security` a privát telepítési kulcsokat őrzi. A Dummy TOTP-oldalak tesztjelszava `DemoPass123!`; valódi hitelesítő adatot itt ne használj.

## Mit lehet kattintani dummy módban?

| Felület | Működő dummy folyamat |
| --- | --- |
| Áttekintés | emberi világba lépés / bot / nincs bizonyíték; napi 1 SHARD egyszer, kézi vagy automatikus módban |
| Karakterek | saját karakterlap, szakmák, ingyenes offline Unstuck HS-re, különben kezdő nagyvárosba |
| Szolgáltatások | FastForward LVLUP Prepare/Apply, 60/70/80 és gear/spec profilok; receptek; szakmahúzás receptekkel; név/kinézet és modul-hozzáférés mintarendelések |
| Store | aukciósház jellegű keresés, szűrés és lapozás; weapon/armor/pet/mount; forrásalapú Pre-ICC szabály mintakatalógussal |
| Trade | átadható Epic itemek minden osztályból, gold, teljes karakter részletes manifesttel; vételi ajánlat és dummy rendelés |
| Wallet, rendelések | tetszőleges pozitív egész SHARD Dummy feltöltéssel; ajánlat → foglalás → siker/hiba/bizonytalan eredmény |
| Fiókok | a portálfiók egyben WotLK account; karaktertranszfer és accountösszevonás követelményeinek előnézete |
| Admin | külön login/cookie/layout és védett útvonalak; autocomplete karakterkereső, FF és GM-szintbeállítás előnézettel/indokkal, árak, szolgáltatások, realm-minták, providerek, jutalom, napló, arculat |
| Sablonok | Dalaran alapértelmezés, Icecrown és Chronicle; theme-manifest validálás és mintamentés |

Az Armory most 76 dummy karaktert, szűrhető/lapozható táblázatot, ranglistát és részletes karakterlapot tartalmaz. Öt nyelv választható: magyar, angol, német, spanyol és orosz; új nyelv JSON-fájllal, PR-ban adható hozzá. A karakterlap és az itemoldal tényleges helyi 3D renderert használhat. Részletek és a médiacsomag beállítása: [Armory és nyelvek](docs/ARMORY-LOCALIZATION.md).

A Store-lista **nem teljes valódi ItemID-adatbázis**: 17 szintetikus termék szemlélteti a teljes későbbi katalógus szabályait. A Trade-feladás, accounttranszfer/merge, natív inventory és egyedi RCL-template telepítés előnézetként szerepel. A saját theme manifestje menthető, de tetszőleges CSS/JS vagy assembly feltöltése nincs bekötve. A képernyők ezt külön jelzik.

A PayPal a terv kötelező későbbi integrációja. A providerlista további jelöltjei: Stripe, Mollie, Barion, SimplePay, Revolut, Viva.com és Adyen. A skeletonban kizárólag Dummy aktiválható; itt még egyik valódi provider sem hajt végre vásárlást.

## Fejlesztői indítás

.NET 10 SDK szükséges; a `global.json` újabb telepített stabil SDK-val is engedi a buildet. A Functions SDK verziója rögzített.

```sh
npm ci
npm run build:client
dotnet build RealmPortal.slnx
docker compose -f compose.yaml -f compose.test.yaml up --build -d --wait functions
dotnet run --project src/RealmPortal.Web --no-launch-profile --urls http://localhost:17812
```

Fejlesztéskor is kötelező a külön Functions host: **böngésző → Web → HTTP Functions → dummy engine**. A fenti parancs csak a Functions konténert indítja el a teszt override loopback 17811 portjával; a Web alapbeállítása ezt használja. A Web nem tartalmaz dummy motort és nincs helyi fallback. A belépés ellenőrzése, publikus státusz, Armory, wallet, ajánlatok, rendelések és adminműveletek mind a Functions API-jára mennek. A böngésző nem kap service key-t és nem hív közvetlenül Functions adminvégpontot.

A `/health` a Web folyamat életjelzése; a `/health/ready` a Functions elérhetőségét is ellenőrzi, és kieséskor 503-at ad. A Docker Web healthcheck ezt a készenléti végpontot használja. Backend nélkül a publikus státusz és a belépés hibát jelez. Dummy módban a realmpróba formátumellenőrzés, a supportmegjegyzés memóriabeli. Native módban a mentett SOAP-kapcsolat próbálható, a beállítások és az audit privát köteten maradnak meg.

```text
src/RealmPortal.Web        Blazor Web App, server interactivity, cookie scope, UI
src/RealmPortal.Functions  HTTP-triggeres isolated Functions host
src/RealmPortal.Contracts  típusos DTO-k és cserélhető backendhatár
src/RealmPortal.Dummy      szintetikus állapot, katalógus, ledger és szabályok
src/RealmPortal.Native     meglévő WotLK SQL, SRP6/TOTP, munkamenet és valós lekérések
```

A pénzértékek decimális egész sztringként utaznak, a motor `BigInteger`-t használ. A kérésazonosító szerinti ismétlés nem duplázza a jóváírást; az eltérő tartalmú ismétlés hibát kap. A bizonytalan rendelés megtartja a foglalást, és indokolt admin-egyeztetést igényel. A napi szervernap a jelenlegi dummyban **UTC**, a későbbi realm adapter szervernapja még nincs bekötve.

## Ellenőrzések

Node.js 22+ és Playwright Chromium szükséges a böngészős ellenőrzéshez.

```sh
npm ci
npx playwright install chromium
npm run test:ui
```

Valódi Functions konténeren futó szerződésellenőrzéshez a külön **teszt override** loopback 17811 portot nyit:

```sh
docker compose -f compose.yaml -f compose.test.yaml up --build -d --wait
```

PowerShell:

```powershell
$env:BASE_URL='http://127.0.0.1:17810'
$env:FUNCTIONS_URL='http://127.0.0.1:17811/api/v1'
npm test
```

Bash:

```sh
BASE_URL=http://127.0.0.1:17810 FUNCTIONS_URL=http://127.0.0.1:17811/api/v1 npm test
```

Az API-tesztek `FUNCTIONS_URL` nélkül jelzetten kimaradnak. CI-ben a két konténeren fut a teljes suite. A tesztkörnyezet mintáit a tesztek módosítják; élő szolgáltatásra nem használhatók. Részletek: [ellenőrzési jegyzőkönyv](docs/VERIFICATION.md).

## Tervek és következő csatlakozási pontok

[Termékkövetelmények](PRODUCT.md), [designrendszer](DESIGN.md), [komponensek](docs/COMPONENTS.md), [részletes elfogadott terv](docs/plan/PRODUCT.md).

Későbbi munka a valódi WotLK account-hitelesítés, jogosultság/aktivitás adapter, verziózott natív SOAP-parancstérkép, engedélyezett SQL projekciók, teljes katalógus/ItemID-médiaprofil, tartós ledger/job-tár, valódi provider webhookok és a natív teljesítési nyugták. Ezeket a skeleton nem helyettesíti demo sikerválasszal.

Új fejlesztés feature ágon történik. A kész skeleton felhasználói elfogadása után következik az integrálás és verziózott Release; a kiadás nem telepítés. Saját új kód: [MIT](LICENSE); a WotLK játékadatok és médiák nem tartoznak a csomaghoz.

## Natív image-ek publikálása

Registry: `proget.ovinet.hu/eu-ronique-docker/acore`. Külön image-ek: `ac-wotlk-portal-functions` és `ac-wotlk-portal-web`. A `scripts/publish-portal-images.py` tiszta Git-állapotból, forráscommit-alapú immutable címkével épít/publikál, és a registryből visszaolvasott digestet külön nyugtába menti. Meglévő címkét más image-tartalommal nem ír felül. A `--latest` csak a natív ellenőrzés után használandó. A két Dockerfile runtime revision címkéje is a forráscommitot tartalmazza.

```sh
python3 scripts/publish-portal-images.py
```

Windows worktree WSL Dockerrel: `PORTAL_GIT` mutasson a Windows Git executable-re; a Docker a már beállított WSL registry-hitelesítést használja. Titok nem kerül image-be vagy repositoryba. A Functions natív SQL-fiókja csak szükséges SELECT és account-regisztrációhoz INSERT jogot kap; nincs UPDATE/DELETE vagy root-jog.

## Natív ellenőrzés

A natív tesztkör külön konfigurációban fut, nem része a hálózat nélküli CI dummy körnek. A `tests/native/control.py` a meglévő, jogosult WSL deployment checkouton keresztül éri el a Monstert. Nem kell hozzá publikus Functions-port vagy SSH portforward. Az operátori tesztmód csak a saját `RP` + 12 hex nevű, alapállapotban nem létező ideiglenes accountjait módosítja és törli, a saját másolt tesztkarakter takarítása után. A core `pdump copy` parancsa külön másolatot készít a tesztaccountra; a módosítások csak ezt célozzák. A testek végén a saját FF-jobokat megszakítjuk és a másolatot töröljük. Eredeti karaktert nem mozgat és nem módosít. A trace mentése ki van kapcsolva; jelszó/service key nem kerül riportba.

```sh
dotnet test RealmPortal.slnx -c Release
PLAYWRIGHT_CHANNEL=chrome npx playwright test --config playwright.native.config.mjs
```

A játékprotokoll-próba valódi authserver SRP6 challenge/proof és realm list választ ellenőriz, világba nem lép be. Ez nem helyettesít egy teljes klienses játéktesztet.

## Portáladatok és kézi UI-ellenőrzés

A portál saját adatainak konfigurációja: [EF Core/MySQL DAL, séma és import](docs/PORTAL-DATA.md). Monster a meglévő SQL-szerver külön `realmportal` adatbázisát használja, új SQL-konténer nélkül. A `PortalData` provider/connection/migration beállításai a Docker-konfiguráció részei; a titkok privát konfigurációban maradnak.

Külön kézzel indítható bejárás: `npm run explore:ui` vagy `npm run explore`. Valódi menükattintás, billentyűzet, vissza/előre, asztali/mobil formok és WoW-terminológia, mentés/végrehajtás nélkül. [Indítás, célcím és jelentés](docs/PLAYWRIGHT-EXPLORATION.md).

Payment első kör: [Dummy, PayPal, Stripe; pénznem, csomagok és webhookok](docs/PAYMENTS.md). A botláthatóság Admin → Armory alatt állítható, alapból kikapcsolt. A karakter- és árazási szabályok részletei: [Natív adminisztráció](docs/NATIVE-ADMINISTRATION.md).
