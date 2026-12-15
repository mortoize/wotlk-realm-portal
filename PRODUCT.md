# RealmPortal

<!-- impeccable:product-schema 1 -->

## Platform

web

## Stack

.NET alkalmazás, Blazor Web App; két saját Docker image: App Service-kompatibilis közös játékos/admin Web és Azure Functions host. Kommunikáció: Web → Functions → meglévő WotLK SOAP, illetve realmenként célzott SQL-adapter. A realm adatbázisához is kizárólag a Functions fér hozzá. Mindkét image saját szerveren, kötelező Azure vagy más külső szolgáltatás nélkül fusson. A natív szerver és image-ei adottságok, itt nem foglalkozunk velük. A tervezésből futtatható portál és külön dummy/natív Functions adapter készült; az aktuális natív kör a lent rögzített alapfunkciókra terjed ki.

## Users

Családi és teszt WotLK szervert saját gépen futtató adminok, valamint a szerver emberi játékosai.

## Product Purpose

A publikált Mortoize AzerothCore/Playerbots/FF/DM és további modulok mellé egyszerűen telepíthető, konfigurálható webportál és adminisztráció.

## Capabilities and Constraints

- Több adminból konfigurálható realm, az egyes worldserverek saját SOAP interfészével.
- Egyetlen webes valuta: egész SHARD. Gold oda-vissza váltható, az itemek EoT/EoF alapú árazása megtartandó.
- Játékosnavigáció: Store, Trade, szolgáltatások, fiókok és transzfer külön elérhető. Store: aukciósház jellegű, teljes Pre-ICC weapon/armor/pet/mount katalógus, korábbi raidekkel és a 3.3-as ötfős dungeonökkel együtt; forrásalapú, nem puszta iLvl-plafon.
- Trade: natívan eladható Epic tárgypéldány bármely tárgyosztályból, gold vagy teljes karakter minden karaktertartalommal. Nincs Pre-ICC plafon; az Epic feltétel nem szűri a teljes karakter tartalmát. Részletek: [Store és Trade](docs/plan/STORE-TRADE.md).
- Karakter LVLUP a FastForward modullal: Prepare új karakter első belépéséhez, Apply meglévő karakterhez; támogatott 60/70/80, Normal/Heroic/Pre-raid, kaszt/spec/role katalógus. Az admin is ugyanezt használja, külön az egyszerű GM-szintbeállítástól.
- Külön termék a minden hiányzó recept csomagja és a szakmahúzás minden recepttel. Tételes ismert/új/kizárt receptlista és szakmahely-/előfeltétel-ellenőrzés szükséges.
- Admin karakterválasztás nagy katalógushoz szerveroldali autocomplete: név/GUID/account, realmhatókör, kis találati oldal, billentyűzet és stabil célazonosító. Szabadon begépelt név nem indíthat műveletet.
- Portálfiók = WotLK account: közös accountnév és jelszó, egy AccountRef (AuthDomainId + AccountId). A webes profil, wallet és rendelések ennek kiegészítései; realmváltás nem vált accountot. Részletek: [accountmodell](docs/plan/ACCOUNT-MODEL.md).
- Egykarakteres transzfer és teljes accountösszevonás külön folyamat. Előbbi a walletet a forrásnál hagyja; utóbbi a karaktereket és webes adatokat együtt rendezi, mindkét WotLK account igazolásával és tartós állapotgéppel.
- Állítható mennyiségű napi SHARD (alapérték: 1) kizárólag igazolt emberi világba lépés esetén. Automatikus vagy kézi claim adminbeállítás; a claim nem helyettesíti a belépést. Elfogadott alapérték: a kézi claim az adott szervernap végéig él.
- Dummy: tetszőleges pozitív egész SHARD, valódi fizetés és fizetési adat nélkül. PayPal kötelező integráció. További providerekről később választ a felhasználó.
- Valóban eltérő elrendezési sablonok. A felhasználó Dalarant választotta kezdőnek; Icecrown és Chronicle választható marad.
- Saját megjelenés: runtime arculati csomag meglévő layouttal, vagy teljes saját Template Razor Class Libraryként a Web image-be építve. Előnézet, kompatibilitásvizsgálat, aktiválás és Dalaran tartalék szükséges.
- A játékos saját karakterhez ingyenes Unstuckot kap: érvényes homebind, különben realm/faj/aktuális frakció szerinti kezdő nagyváros. Nem változtatja a HS-kötést. Az offline első változat és a javasolt 30 perces cooldown tervezési javaslat; natív előfeltétel- és eredményellenőrzés szükséges.
- Az admin karakterlistát és részleteket, célzott karakterparancsokat, opcionális indokot és valódi műveleti naplót kap. A botadmin és az emberi karakterkezelés határa megmarad.
- Armory, karakterek, szolgáltatások, piac, TOTP, szerverstatisztika, support; kliensletöltés nélkül.
- Az admin külön /admin/login és /admin/* URL-terület, saját layouttal és hitelesítéssel; a játékos adminmenüt vagy adminadatot nem kap. Az admin az összes webes funkcióterületet kezeli, beleértve a szolgáltatáskatalógust, árazást és provider-konfigurációkat.
- A szolgáltatásokat telepített, típusos végrehajtások paraméterezett definícióiból állítjuk össze; natív capability nélkül nem aktiválhatóak.
- Armory képei: realm szerinti ItemID → displayId → ItemDisplayInfo → helyi ikon-/médiacsomag. 3D külön réteg, verziózott 3.3.5a/HD profilhoz kötve; jelölt a wotlk-viewer frameworkfüggetlen core, saját Node/DB szervere nélkül.
- A történeti HTML-tervek és a Dummy adapter szintetikusak. A Native adapter valódi SQL/SOAP- és saját EF/MySQL-adatkezelést használ; az aktuális hatókört a README és a feature-dokumentáció rögzíti.

## Brand Commitments

RealmPortal a munkanév. Lady Vajs'ir minta realm; az installáló átnevezheti és saját arculattal használhatja.

## Evidence on Hand

2026-12-13-i terv: https://chatgpt.com/space/page_9fed6c4767e88191aa4203878debc70e . A 2026-12-14-i felhasználói pontosítások az irányadók. Saját core ACSoap.cpp, mod-fastforward/docs/PREPARATION.md és wotlk-deployment/README.md olvasva.

A preview.html a régi, közös menüs vázlat. A második körben a player-preview.html és admin-preview.html külön felület; ezekben is minden adat helyi minta. A ui/ könyvtár a kattintható terv forrása, nem Blazor-termékkód. A SOAP/SQL felmérés alapja a wotlk-deployment sources.lock.json fájljával egyező, 2026.12.13-Mortoize-RC1 forráskészlet.

## Open Decisions

További payment providerek kiválasztása; tarifák és árfolyamok; szervernap időzónája és a késve érkező belépési bizonyíték kezelése; végleges terméknév. A claim alaplejárata eldőlt: szervernap vége. Az architektúrában jelölt további részletek döntésjavaslatok.

## Current implementation
Runnable .NET 10 Blazor Web App and separate Functions host, with explicit Dummy and Native modes. Native identity/security, Armory, audited GM actions, profiles, mail adapters, payment adapters and durable player services use the existing WotLK stack plus a separate EF/MySQL portal database. Current behavior and limits: [README](README.md), [architecture](docs/ARCHITECTURE.md), [operations](docs/OPERATIONS.md#limitations). The native core/modules remain outside this repository.

## UI skeleton follow-up: languages and Armory

The user requested hu/en/de/es/ru UI catalogs, extensible by translation PR, with English WoW proper names preserved. Public Armory includes all dummy characters with server-side search/filter/sort/page and ranking, public detail and shared private character-sheet embedding. Equipment and item views include tooltips, stat/spec/profession tabs, separate item pages and locally bundled wotlk-viewer-core M2/BLP rendering. Client media is an optional read-only local volume, never public repository payload. The Dummy catalog remains synthetic; the Native adapter reads actual character data without synthetic fallback. Shared character sheets now separate identity, gear, saved Stats and detail tabs. Implementation and limits: docs/ARMORY-LOCALIZATION.md and docs/ARMORY-DATA.md.

## Native foundations · 2026-12-14

A felhasználó kérésére a működő skeleton alapfunkciói a Monster meglévő WotLK stackjéhez kapcsolódnak. A Web továbbra csak Functions API-t hív. Valódi státusz, közös játékaccount-regisztráció/belépés, GM-alapú adminjog, saját karakterek és publikus Armory/itemlekérés készül. A natív mód nem használ szintetikus helyettesítő adatot; a hiányzó stat/talent adat látható hiány. Az első kör akkori korlátai történetiek: azóta a saját Unstuck, auditált adminműveletek, FastForward és realm modulhozzáférés, valamint a tartós SHARD payment/service ledger elkészült. A Store/Trade és a profession/recipe teljesítés, valamint a natív napi belépésfeldolgozás továbbra külön feladat. A dummy mód teljes korábbi vázlata megmarad. A natív szervert és modulokat nem módosítjuk; két új konténer kerül ugyanabba a Compose-projektbe/hálózatba. A jelen szakasz megvalósítás, nem pusztán terv.
