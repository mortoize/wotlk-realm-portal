<div align="center">

# Mortoize's RealmPortal

[![Release](https://img.shields.io/github/v/release/mortoize/wotlk-realm-portal?include_prereleases&style=flat&color=d7b56d)](https://github.com/mortoize/wotlk-realm-portal/releases) [![WoW 3.3.5a](https://img.shields.io/badge/WoW-3.3.5a%20%2F%2012340-76b8e7?style=flat)](docs/COMPATIBILITY.md) [![Docker](https://img.shields.io/badge/Docker-two%20images-76b8e7?style=flat)](docs/CONTAINER-IMAGES.md) [![Licenc](https://img.shields.io/badge/license-MIT-d7b56d?style=flat)](LICENSE)

[![Ellenőrzések](https://github.com/mortoize/wotlk-realm-portal/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/mortoize/wotlk-realm-portal/actions/workflows/ci.yml) [![Hibajelzés](https://img.shields.io/badge/issues-report%20a%20bug-76b8e7?style=flat)](https://github.com/mortoize/wotlk-realm-portal/issues) [![Buy Me a Coffee](https://img.shields.io/badge/Buy_Me_a_Coffee-support-ffdd00?style=flat&logo=buymeacoffee&logoColor=000)](https://buymeacoffee.com/mortoize)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/branding/logo-dark.png">
  <source media="(prefers-color-scheme: light)" srcset="docs/branding/logo-light.png">
  <img src="docs/branding/logo-light.png" alt="Mortoize's RealmPortal: nyitott arany kapu, kék portállal" width="720">
</picture>

**A WotLK realmed, karaktereid és játékos-szolgáltatásaid egy saját szerveren futó portálon.**

[Gyors kezdés](#gyors-kezdés) · [Telepítés](docs/INSTALLATION.md) · [Dokumentáció](docs/README.md) · [Segítség](SUPPORT.md)

[Funkciók](#funkciók) · [Kompatibilitás](#kompatibilitás-és-állapot) · [Letöltések](#letöltések) · [English](README.md)

</div>

## Funkciók

- **Egyetlen WotLK account.** Meglévő játékfiók, realm szerinti GM-jogok, szerkeszthető profil, TOTP/recovery és konfigurálható levelezés.
- **Publikus Armory és szerverstátusz.** Keresés, ranglista, felszerelés, mentett Stats, Talents/Specs, Professions és Achievements a rendelkezésre álló adatokból. Alapból csak emberi karakterek látszanak.
- **Játékos- és adminszolgáltatások.** Unstuck, karaktermódosítások, FastForward Prepare/Apply, profession/recipe szolgáltatások és realm-hozzáférések, natív feltételekkel és naplózott eredménnyel.
- **Konfigurálható Store.** AH-kategóriák, forrás/quality/iLvl szabályok, referencia-iLvl/Heroic árazás, itemszettek és ellenőrzött natív mail-kézbesítés. Az árakat, providereket és aktiválást az admin kezeli.
- **Játékosfolyamatok.** Trade, account merge/karakterátadás és Warmane intake tartós portálelőkészítéssel, külön natív végrehajtási kapukkal; lásd az [aktuális állapotot](docs/STATUS.md).
- **Javasolt addonok.** Saját és karbantartott fork repositoryk legutóbbi publikált Stable/RC csomagjainak nyilvános letöltése.
- **Saját megjelenés.** Öt UI-nyelv, Dalaran/Icecrown/Chronicle sablonok, szerkeszthető welcome/realmlist útmutató. A WoW-nevek angolul maradnak.

A portál **két Docker image-ből** áll: Blazor Web és privát Functions API. Mindkettő saját szerveren fut; Azure, Service Bus és Azurite nem szükséges. A portál saját beállításait, walletjeit, rendeléseit és naplóját külön MySQL-adatbázis tárolja EF Core segítségével. SQL/SOAP elérése csak a Functionsnek van.

## Gyors kezdés

Docker Engine/Desktop és Compose v2 mellett indítsd el a kifejezetten Dummy bemutatót:

```sh
git clone https://github.com/mortoize/wotlk-realm-portal.git
cd wotlk-realm-portal
docker compose up --build -d --wait
```

| Cím | Tartalom |
|---|---|
| [localhost:17810](http://localhost:17810/) | Kezdőlap és csatlakozási útmutató |
| [/login](http://localhost:17810/login) | Játékosbelépés |
| [/admin/login](http://localhost:17810/admin/login) | Külön adminbelépés |
| [/armory](http://localhost:17810/armory) | Publikus Armory |
| [/status](http://localhost:17810/status) | Realmstátusz |

Mintajátékos: `TESTACCOUNT` vagy `FAMILYTEST`; admin: `SERVERADMIN`; kód: **123456**. A bemutató szintetikus adatokat, szimulált teljesítést és memóriabeli walletet használ. Valódi hitelesítő adatot ne adj meg. A Functions újraindítása törli a mintaállapotot. Leállítás: `docker compose stop`.

## Telepítés

A [Docker/Compose HOWTO](docs/INSTALLATION.md) új családi/teszt környezetre és meglévő WotLK stack két szolgáltatásos bővítésére is ad útmutatót. A [példafájlok](examples/selfhost/README.md) konfigurációt, SQL-előkészítést és URL-eket tartalmaznak.

Használd a meglévő kompatibilis AzerothCore/modul image-eket. Ez a repository csak a két portál-image-et építi. Meglévő telepítésen megmaradnak a játékadatbázisok, a stack/hálózat, a kulcsok és a natív konfiguráció. A védett `/setup` varázsló végigvezet a hiányzó konfiguráción és az első admin beállításán; az SQL-jogokat az operátor készíti elő.

## Kompatibilitás és állapot

A [kompatibilitási mátrix](docs/COMPATIBILITY.md) elválasztja a portál támogatását, a natív képességeket és a tényleges játékbeli elfogadást. Az [aktuális funkcióállapot](docs/STATUS.md) és az [ellenőrzési útmutató](docs/TESTING.md) a verzióhoz tartozó kiadásra és CI-bizonyítékra hivatkozik.

A natív Trade-teljesítés és accountmozgatás még tiltott. Az account merge további feltétele a forrásaccount tartós natív lezárása. A Warmane intake nem hoz létre karaktert, a megőrzött törlések előnézete nem állít vissza karaktert. A natív napi world-entry jutalomfeldolgozás is hátravan. A beállított payment/mail adapter és az automatikus teszt önmagában nem igazol valódi provideres teljesítést.

## Letöltések

A [kiadások](https://github.com/mortoize/wotlk-realm-portal/releases) verziózott forrást, ellenőrzési adatokat és immutable image-hivatkozásokat adnak. Mindkét image-et ugyanabból a kiadási manifestből válaszd:

```text
proget.ovinet.hu/eu-ronique-docker/acore/ac-wotlk-portal-web
proget.ovinet.hu/eu-ronique-docker/acore/ac-wotlk-portal-functions
```

Az image-ek belső útmutatója a `/usr/share/doc/realmportal` alatt található; lásd a [konténerdokumentációt](docs/CONTAINER-IMAGES.md). RC nem frissíti a stabil `latest` aliasokat. A publikálás és a telepítés külön művelet.

## Dokumentáció

[Telepítés](docs/INSTALLATION.md) · [Konfiguráció](docs/CONFIGURATION.md) · [Üzemeltetés](docs/OPERATIONS.md) · [Integráció](docs/COMPATIBILITY.md) · [Funkcióleírások](docs/README.md#feature-reference)

<details>
<summary>Fejlesztőknek: forrásszerkezet és ellenőrzés</summary>

| Könyvtár | Feladat |
|---|---|
| `src/RealmPortal.Web` | Játékos/admin UI, kizárólag típusos HTTP-klienssel |
| `src/RealmPortal.Functions` | Privát API és a hoston belüli workerek |
| `src/RealmPortal.Native` | Hatókörös SQL/SOAP adapterek és saját EF/MySQL tárolás |
| `src/RealmPortal.Dummy` | Kifejezetten szintetikus bemutató |
| `tests/` | .NET, izolált MySQL, HTTP/böngészős és karbantartói eszköztesztek |
| `docs/`, `examples/`, `docker/` | Útmutatók, saját szerveres példák és image-szerződések |

A [global.json](global.json) SDK-ja, Node.js22+, Python3.11+, Docker Compose v2 és Playwright Chromium szükséges. [Fejlesztés](docs/DEVELOPMENT.md), [Tesztelés](docs/TESTING.md), [Kiadások](docs/RELEASING.md), [Hozzájárulás/fordítás](CONTRIBUTING.md). Fejlesztéskor is külön Functions host kell. Játékbeli média, valódi hitelesítő adatok és helyi tesztmunkafájlok nem kerülnek a forráscsomagba.

</details>

## Segítség és támogatás

[Reprodukálható hibajelzéshez](https://github.com/mortoize/wotlk-realm-portal/issues) add meg a portál verzióját, módját és a szanitizált reprodukciót. Érzékeny adat küldése előtt olvasd el a [Support](SUPPORT.md) és [Security](SECURITY.md) útmutatót.

Ha hasznosak ezek az eszközök, a [Buy Me a Coffee](https://buymeacoffee.com/mortoize) oldalon támogathatod a fejlesztést. A támogatás önkéntes.

## Kreditek és licenc

Fejlesztő és karbantartó: **Mortoize**. A RealmPortal saját kódja és új repóarculata [MIT](LICENSE) licencű. A külső könyvtárak, az AzerothCore és a natív modulok megtartják szerzőiket és feltételeiket; [külső komponensek](THIRD-PARTY-NOTICES.md). Az [arculati leírás](docs/branding/README.md) rögzíti az eredeti grafikát és a light/dark exportokat. A játékkliens adatait az operátor külön biztosítja.
