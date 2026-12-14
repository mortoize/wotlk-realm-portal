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

## Armory és nyelvek bővítés — 2026-12-14

A bővített, review után javított jelölt helyi eredménye: **23/23 Playwright UI/API teszt, 0 hiba, 0 kihagyás**, a tényleges Web → Functions konténereken. Release build: **0 warning / 0 error**. Öt JSON-katalógus, **541 kulcs nyelvenként**, egyező helyőrzőkkel. A detector új célokra végzett egyszeri futása `[]`; a review-javítás után nem futott újra.

| Requirement | Evidence |
| --- | --- |
| Öt nyelv és tulajdonnevek | `language hu persists and preserves WoW names`, valamint en/de/es/ru megfelelői; sütis fennmaradás és `html lang` |
| Globális Armory és ranglista | `Armory searches all characters, pages and ranks by selected metric`; `public Armory pages, filters and ranks globally without private fields` |
| Karakterlap, item és fallback | `character equipment, keyboard tooltip and item details work without a media pack`; `own character sheet and Russian mobile view retain item names`; `public character and item projections include equipment and resolve unknown targets` |
| Review-javítás: lokalizált stat/socketszín/itemmagyarázat és olvasható mobil tábla | Az öt `language … persists and preserves WoW names` eset konkrét stat-, szín- és magyarázatszöveget is ellenőriz; `Russian Armory keeps its caption and rank heading readable on mobile` 320/390 px-en ellenőrzi a felirat teljes láthatóságát, az egy soros fejlécet és a helyi görgetést. |

Valódi helyi kliensmédiával külön ellenőrizve: felszerelt M2 karakter, önálló fegyver és nyolc natív BLP ikon, forgatás/animációvezérlés. A médiaolvasó előkészítés mindkét gender/tíz race mintáját fel tudta építeni; ez a helyi médiapakk mintáinak technikai próbája, nem minden modell általános megfelelőségi igazolása. A CI játékfájlok nélkül a jól jelzett hiányzó-média ágat is ellenőrzi.

Friss képek: `.impeccable/review/expansion/` — magyar lista, angol ranglista és karakterlap, orosz mobil lista/karakterlap, német item, spanyol mobil armor, média nélküli mobil karakterlap. A képek és kliensfájlok ignoráltak, nem publikus csomagpayloadok. Részletek: [Armory és nyelvek](ARMORY-LOCALIZATION.md).

A külön képi review végső dispositionje **ship** a dummy UI bővítésére: a korrekciós Verdict Pass az F1–F3 stat-/socketfordítás, itemmagyarázat és orosz mobil táblázatfelirat hibáit lezárta. Mind a nyolc friss képet ellenőrizte. Ez nem teljes akadálymentességi, anyanyelvi vagy éles integrációs tanúsítás, és nem merge-/release-elfogadás.

## Functions-bekötés folytatása — 2026-12-14

Helyi eredmény: **28/28 UI/API teszt, 0 hiba, 0 kihagyás, 0 flaky**, az exportált Playwright JSON riporttal is ellenőrizve. Release build: **0 warning / 0 error**. Mindkét konténer egészséges; a Web runtime-ban nincs `RealmPortal.Dummy.dll`. Öt katalógus, **551 egyező kulcs/nyelv**, azonos helyőrzőkkel. Az előző szakaszok eredményei történeti bizonyítékok.

| Requirement | Evidence |
| --- | --- |
| Backend által ellenőrzött dummy identitás | `Functions owns dummy login identities and rejects invalid credentials` — három account, rossz kód/terület/szerep, hiányzó service key és hibás payload |
| Státusz és admin realmpróba | `Functions status follows realm settings and probes never save or connect` — mentett státusz, szűk projekció, csak admin, hibás port/duplikáció/null és változatlan mentett konfiguráció |
| Supportmegjegyzés | `support notes are admin-only and retained once in the Functions audit` — jogosultság, üres/túl hosszú adat, egyszeri naplózás, nincs játékosadat-szivárgás |
| Kétfolyamatos UI | `public status and admin previews use the Functions backend` — readiness, frissítés, realmpróba és megjegyzésből megjelenő audit |
| Backendkiesés | `missing Functions shows an error and never creates a local dummy session` — külön, valós Web folyamat elérhetetlen API-címmel; readiness 503, üres státusztábla, retry, játékos/admin hibajelzés és cookie hiánya |

A kiesést a Web konfigurált HTTP célcímének elérhetetlensége hozza létre; nem böngészős route-mock és nem a futó közös stack leállítása. A 23 korábbi viselkedési ellenőrzés továbbra sikeres. A 3D és ikonút nem változott, új médiatanúsítás nem készült.

Helyi képi ellenőrzés, mind megnyitva: `artifacts/functions-status-desktop.png`, `functions-status-mobile.png`, `functions-unavailable-mobile.png`, `functions-wiring-admin.png`. A publikus státusz desktop/390 px, az elérhetetlenség 390 px és az adminaudit desktop állapota a meglévő Dalaran rendszerben működik. A publikus tábla keskeny nézetben helyileg görgethető. Kizárólag célzott hardening/polish ellenőrzés, új arculat és új teljes finish review nélkül. Részletek: [Functions-bekötés](FUNCTIONS-WIRING.md).
