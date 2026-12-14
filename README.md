# RealmPortal · WotLK Web UI skeleton

Futtatható, magyar nyelvű Blazor portál és külön **Azure Functions dummy backend**, a Mortoize WotLK Web tervei alapján. Két saját Docker image, saját gépen is; Azure-előfizetés, Service Bus, Azurite és adatbázis nélkül.

**Minden játékadat szintetikus.** Nincs AzerothCore-, SOAP-, SQL-, valódi fizetési vagy valódi hitelesítési kapcsolat. A megadott realmhostok kizárólag szerkeszthető mintaadatok. A WotLK core, Playerbots és egyéb natív modulok nem részei ennek a repositorynak.

## Indítás Dockerrel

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

A dummy állapot a Functions folyamat memóriájában él; újraindításkor elvész. A játékos az Áttekintés → Világba lépés szimulálása alatt a saját dummy állapotát külön is visszaállíthatja. A `web-keys` volume csak a helyi cookie titkosítási kulcsait őrzi.

## Mit lehet kattintani?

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

A `/health` a Web folyamat életjelzése; a `/health/ready` a Functions elérhetőségét is ellenőrzi, és kieséskor 503-at ad. A Docker Web healthcheck ezt a készenléti végpontot használja. Backend nélkül a publikus státusz és a belépés hibát jelez. Az admin realmpróba backendoldali formátumellenőrzés, a supportmegjegyzés a Functions memóriában élő auditjába kerül. Mindkettő továbbra is dummy.

```text
src/RealmPortal.Web        Blazor Web App, server interactivity, cookie scope, UI
src/RealmPortal.Functions  HTTP-triggeres isolated Functions host
src/RealmPortal.Contracts  típusos DTO-k és cserélhető backendhatár
src/RealmPortal.Dummy      szintetikus állapot, katalógus, ledger és szabályok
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
