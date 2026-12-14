# UI skeleton ellenőrzése

Ellenőrzési cél: a szintetikus Web + Functions stack futtathatósága és a kattintható UI szerződése. Natív szervert, adatbázist, valódi accountot vagy fizetési providert nem érintünk.

## Reprodukálás

A pontos parancsok a [README-ben](../README.md) szerepelnek. A `.github/workflows/ci.yml` a Release build után mindkét Docker image-et felépíti, megvárja az egészséges állapotot, majd a két folyamaton keresztül futtatja a Playwright ellenőrzéseket. Az API-tesztek a `compose.test.yaml` által kizárólag loopbackre nyitott Functions portot használják.

## Vizsgált viselkedések

| Ellenőrzés | Megfigyelt szerződés |
| --- | --- |
| Build | .NET 10 célkeretrendszer; Web, Functions, Contracts és Dummy projektek Release buildje |
| Konténerek | két nem root folyamat; HTTP-only Functions, Azure/Azurite/DB nélkül; healthcheck és Web → Functions kapcsolat |
| Jogosultság | belső kulcs nélkül 401, játékos adminműveletre 403; admin payload hiányzik a játékos bootstrapból; külön admin login/cookie; publikus Armory csak szűk projekció |
| SHARD | 2^53 fölötti egész feltöltés pontosan; nulla/negatív érték tiltása; eredeti kérés ismétlése egyszeri jóváírással, eltérő payload 409 |
| Napi jutalom | emberi világba lépés kell, bot nem elegendő; egyszeri 1 SHARD; karakter/realm váltás nem dupláz |
| Ajánlat/rendelés | profilváltás érvényteleníti az ajánlatot; kötelező megerősítés; foglalás; unknown eredmény nem oldja fel önkényesen a pénzt; indokolt admin-egyeztetés |
| Szolgáltatások | FF 60/70/80 és négy Druid spec; 60 Heroic tiltása; idegen célkarakter tiltása; harmadik főszakma és rank feletti receptcsomag tiltása |
| Receptek | csak hiányzó tanulás díjazása; párhuzamos szakmacsomag második foglalásának tiltása; siker egyszeri terheléssel és frissített minta-ismertséggel; üres haszonra nincs új rendelés |
| Unstuck | online karakter tiltása; homebind hiányában Exodar tartalék cél; díjmentesség |
| Store / Trade | Store ICC/bag minta kizárása; Trade Rare/kötött Epic kizárása, átadható ICC Epic engedése; Store kategóriák; teljes karakter hat elemű manifestje |
| Admin | pontos autocomplete cél billentyűzettel; kereső átírása törli az előnézetet; FF dummy job indokkal; elavult célverzió 409; rossz theme mezőtípus 400 |
| Reszponzivitás | Store Dalaran/Icecrown/Chronicle sablonban, 320/390/768/1024/1440 szélességen; nincs dokumentumszintű vízszintes túlfutás; asztali és mobil képi ellenőrzés |

A tesztek elvárt eredményeket ellenőriznek a nyilvános UI/API határon: pontos walletértékeket, projekciót, állapotot, tanulást és egyszeri ledger-bejegyzést. A szimulátor belső metódusait nem mockolják. Fix késleltetés helyett megjelenő állapotra várnak.

## Határok

Ez célzott skeleton-ellenőrzés, nem éles környezetre vonatkozó biztonsági tanúsítás vagy teljes sorlefedettség. Valódi SRP6/MFA, provider/webhook, tartós idempotencia, éjfél/időzóna-integráció, natív SOAP/SQL teljesítés és médiaszolgáltatás nincs tesztelve, mert még nincs megvalósítva. A skeleton szervernapja UTC.

A történeti terv és a megvalósított UI közti eltéréseket a [README](../README.md) és [UI implementációs jegyzet](UI-IMPLEMENTATION.md) részletezi. A szándékosan előnézetként jelölt accountmerge/transzfer, hirdetésfeladás és RCL-template betöltés nem kapott valótlan sikerigazolást.

## Eredmény

Helyi eredmény (2026-12-14): **12 Playwright ellenőrzés sikeres, 0 hiba, 0 kihagyás**, a Web és Functions konténereken keresztül; **Release build 0 warning / 0 error**. Az Impeccable detector egyszeri futása üres találati listát adott. A képi finish review külön jelzi a vizsgált felületeket.

Az ellenőrzött jelölt pontos teszteredményét és GitHub CI futását a hozzá tartozó pull request rögzíti. A helyi naplók és képek az ignorált `artifacts/` könyvtárban maradnak; tesztmunkafájl és helyi secret nem része a commitnak.
