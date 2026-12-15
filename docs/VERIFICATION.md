# RealmPortal ellenőrzési jegyzőkönyv

A natív adminisztráció és Armory aktuális ellenőrzése a fájl végén található; az előző fázisok eredményei történeti bizonyítékok.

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

## Natív alapfunkciók · Monster · 2026-12-14

A telepített image-pár runtime forrása `9f01cfb2fca8f0f6944dbcc6c07384365a45678f`, címkéje `foundations-9f01cfb2fca8`. A későbbi dokumentációs/üzemeltetési commit nem új runtime-build. A két image a meglévő ProGet `eu-ronique-docker/acore` feedbe került; a registryből visszaolvasott immutable digest, a helyi image config ID és a Monsteren futó image egyezik. A `latest` aliasok ugyanazokra a manifestekre mutatnak. A teljes pin/nyugta a privát deployment repository `profiles/monster/portal.images.lock.json` fájljában van.

- `dotnet test RealmPortal.slnx -c Release`: **9/9**, 0 hiba, 0 kihagyás; `artifacts/native-unit-final/native-final.trx` ellenőrzött eredményekkel. Az SRP6 független little-endian vektor, a 32 bájtos padding, RFC TOTP, AES-GCM IV/tag és nem nulla master-key bájtsorrend, valamint a WDBC pontmező és hibás formátum külön vizsgált.
- `PLAYWRIGHT_CHANNEL=chrome npx playwright test --config playwright.native.config.mjs`: **10/10**, 0 hiba, 0 kihagyás, 0 flaky; `artifacts/native-integration-reviewed.log` és a strukturálisan ellenőrzött `artifacts/native-playwright-results.json`. A futás a javított Monster image-páron történt, valódi HTTPS-validálással.
- A `3625d4a` CI-kör 9 unit és 28 dummy UI/API teszttel sikeres volt. A későbbi image ugyanennek a natív adapternek a célzott UI-korrekcióját viszi; az aktuális forrásellenőrzések a [feature ág CI-futásaiban](https://github.com/mortoize/wotlk-realm-portal/actions/workflows/ci.yml?query=branch%3Afeature%2Fwotlk-foundations) követhetők. A privát Monster-kör nem fut CI-ből és nem kap CI-titkokat.
- Release build sikeres, a javítás utáni build 0 warning/0 error. Egy korábbi teljes újraépítéskor a Functions SDK ismert AZFW0108 restore-during-build figyelmeztetése jelent meg; nem hallgattuk el és nem állítottuk azt a futást warningmentesnek.
- Öt nyelv × **630 kulcs**; `npm run check:locales` egyező kulcsokat/helyőrzőket igazol. A magyar/angol/német/spanyol/orosz új regisztráló űrlap 320 px-en, az Armory 390 px-en is túlfutás nélkül vizsgált; ez nem anyanyelvi lektorálás.

| Requirement | Evidence |
| --- | --- |
| Valódi státusz | `NativeStatusReportsActualRealmAvailability`: SQL realmlist és TCP-elérés; aktív realm online, a két parkolt offline. |
| Regisztráció és közös játékaccount | `NativeRegistrationCreatesOnlyACompatiblePlayerAccount`, `NativeRegisteredAccountAuthenticatesWithTheRealGameAuthserver`: valódi account, 32/32 bájt salt/verifier, expansion 2, realmcharacters, GM-jog nélkül; az authserver kölcsönös SRP6 bizonyítéka és realmlistája elfogadva. |
| Belépés és adathatár | `NativeLoginRequiresCredentialsAndKeepsPlayerDataPrivate`, `NativeBanAndTotpChangesInvalidateSessions`: helyes/hibás account, service key, bearer/session revokálás, player/admin határ, tiltás és TOTP; nincs X-Demo impersonation vagy token a bootstrapban. |
| GM az admin | `NativeGmAuthorityIsRealmScopedAndRevokedImmediately`, `NativeGmUiSearchUsesTheActualReadOnlyCharacter`: élő account_access, realmhatár, visszavonás, legfeljebb 12 célzott találat, módosítás nélküli adminnézet. |
| Karakter és felszerelés | `NativeArmoryPagesAndEquipmentMatchStoredCharacters`: keresés/lapozás, 19 slot, minden felszerelt slot/ItemID és iLvl közvetlen összevetése a tárolt SQL-lel, publikus adathatár. |
| Kattintható valódi UI | `NativeHttpsUiRegistersLogsInAndHidesUnconnectedActions`, `NativeLocalizedFormsAndPublicDataFitDesktopAndMobile`: regisztráció/belépés, Secure+HttpOnly+Strict cookie, pozitív shell/üresállapot-ellenőrzés az adminmenü-hiány előtt, rendezési irány false→true→false. |
| Meglévő stack és publikálás | `profiles/monster/verify-portal.py`, `portal.images.lock.json` és `portal.verification.json` a privát deployment repóban; az alábbi megőrzési kapuk sikeresek. |

A friss végellenőrzés **3 eredeti konténer** ID-jét/image-ét/indítási idejét/restartszámát, **124 natív konfiguráció** hashét, **37 meglévő account** identitásmezőinek hashét és a GM-jogosultságok hashét találta változatlannak. Ugyanaz a `wotlk` Docker-hálózat és IPAM maradt; mindkét új konténer `com.docker.compose.project=wotlk`, a `.20/.21` címeken, új hostport nélkül. A natív Compose, `.env`, docker.sh és source/image lockok változatlanok. A portál SELECT és a két regisztrációs táblára INSERT joggal fut; a privát konfigurációk owner/mode ellenőrzése sikeres. A teszt ideiglenes accountjai törlődtek; meglévő karakter nem módosult.

UI-finish: az első review `fix` eredménye az üres irányválasztót és a túl korai játékosképet érintette. Egy célzott javítási kör után a három új képet újranyitó **scoped Verdict Pass: `ship`**, nyitott megállapítás nélkül ebben a két korrekcióban. Ez nem teljes felületre szóló hozzáférhetőségi vagy biztonsági tanúsítás. A dokumenter a Dalaran rendszerhez való illeszkedést rögzítette; DESIGN és sidecar hash alapján változatlan. Egy statikus detektorfutás `[]` eredményt adott; a végső korrekció után nem futott második detektor. A képek ignorált helyi bizonyítékok.

A játékprotokoll-próba **nem lépett világba**. Meglévő valódi felhasználó jelszavát nem állítottuk át/nem használtuk tesztelésre. Natív Store/Trade/SHARD/FastForward/Unstuck/adminmódosítás, talentlekérés és teljes kliensmédia nem része ennek a körnek. A Monster a hiányzó helyi médiát és mentett részletes statot jelzi. A Functions újraindítása új belépést igényel. Lejárati/kapacitási szélsőérték, élő DB-kiesés, TOTP-s játékkliens és teljes médiakatalógus nincs tanúsítva; a natív szervert nem állítottuk le hibaág előidézéséhez.
## Natív adminisztráció és Armory-javítások — 2026-12-14

Ez a szakasz felülírja az előző, kezdeti natív alapfunkciókról szóló szakasz jelen idejű korlátait; a korábbi eredmények történeti bizonyítékok. A tesztelt és Monsterre telepített runtime-forrás `b4ef824e58093a443c6764e9dc20437fcc9485ad`, immutable image-címke `foundations-b4ef824e5809`. A dokumentáció későbbi commitja nem változtatja meg a runtime-forrást.

- **24 unit**, **28 dummy/API/UI**, **22 natív** teszt sikeres, 0 hiba/kihagyás/flaky. Natív: `artifacts/admin-review-fix2-native-tests.log` és az ellenőrzött Playwright JSON; dummy/unit: a runtime-commit [CI-futása](https://github.com/mortoize/wotlk-realm-portal/actions/runs/49389162777). Öt nyelv × **780 kulcs**, egyező helyőrzőkkel. A CI-build sikeres; a teljes újraépítésben a Functions SDK ismert AZFW0108 restore-during-build figyelmeztetése megmarad.
- A privát deployment-verifier 37 eredeti account identitását, GM-jogokat, 124 konfigurációt, a hálózat/IPAM-ot, valamint az eredeti játékoskarakterek sorait/felszerelését változatlannak találta. Az egyszer, kifejezetten jóváhagyott worldserver-újraindítás betöltötte a korábban beállított SOAP-címet; ugyanaz a world konténer/image maradt. Auth/SQL nem indult újra, parkolt realm nem indult el, tesztaccount nem maradt.
- Valódi, saját kliensből exportált privát karakter/item modellek és ikonok működnek. A kliens nem módosult; játékadat nincs Gitben vagy image-ben. A standard ellenőrzés a médiamanifest hashét/méreteit ellenőrzi, és a böngésző a ténylegesen használt modelleket/ikonokat bizonyítja. Az opcionális teljes távoli fájlonkénti SHA-ellenőrzés időtúllépett; nem állítjuk sikeresnek.

| Requirement | Evidence |
| --- | --- |
| Helyes portálnév, valódi 3D és ikonok, belső bannerek nélkül | `NativePublicUiShowsPortalIdentityRealMediaAndNoImplementationBanners`: kész karakter/item modell, több mint 10 ikon, nulla hibás médiarequest, forgatás utáni eltérő canvas-pixelek. |
| Botmentes nyilvános Armory | `NativeArmoryBotClassificationCoversListRankSearchAndDirectDetail`, `NativeArmoryPagesExcludeBotsAndMatchStoredEquipment`: lista/szám/rang/keresés és direkt 404, tényleges playerbots-besorolás. |
| GM-hatókör, beállítások és megőrzés | `NativeRealmGmCannotEditGlobalSettingsOrActOutsideItsRealm`, `NativeAdminSettingsPersistWithRevisionConflictsAndPrivateCredentials`, `NativeAdminJournalSurvivesFunctionsRestart`: élő jogellenőrzés, verzióütközés, rejtett titkok, napló/nyugta/config megmarad, lejárt munkamenetből új belépés. |
| Előnézett karaktermódosítás | `NativeCharacterFlagsUseFrozenPreviewAndIdempotentReceipts`: pontos cél, megváltozott célállapotú előnézet, egyszeri használat, kérésazonosító, külön ellenőrzött natív flag-hatás. |
| LVL és Unstuck | `NativeLevelAndUnstuckChangeOnlyTheSelectedDisposableCharacter`, `NativeUnstuckWithoutHomebindUsesTheStartingCapital`: saját másolaton tényleges szint, HS- és kezdőfőváros-koordináták SQL-ből megvárva. |
| FastForward Prepare/Apply | `NativeFastForwardPreviewApplyAndPrepareReturnTrackableNativeJobs`: natív profil és követhető job, queue/reservation elkülönítve a completiontől. |
| Menthető, olvasható admin UI | `NativeAdminUiOffersScopedSettingsPreviewAndOperationHistory`, `NativeRewardAndAppearanceFormsShowAndPersistSavedValues`: 320/390 px, célváltás, mentés/visszatöltés, automatikus/kézi mód, 10-es lapozás, konkrét angol karakterakciók és változatlan felhasználói indok. |

UI-finish: a friss teljes review F1–F4 javítást kért. Az első korrekció F1/F2/F4-et rendezte, F3-ban még maradt három hiányzó fordítás; a második kör az összes beépített natív akciónév HU/EN/DE/ES/RU katalógusbejegyzését és konkrét böngészős ellenőrzését pótolta. **Végső scoped Verdict Pass: `ship` az F1–F4 korrekcióra**, nyitott megállapítás nélkül ebben a körben. Ez nem új teljes felületi vagy biztonsági tanúsítás. Friss dokumenter ellenőrizte az illeszkedést; DESIGN.md és sidecar hash szerint változatlan. A detektor egyszer futott, 32 advisory eredménnyel; korrekció után nem futott újra. Képek: ignorált `.impeccable/review/native-admin-final/`.

Korlátok: a játékos Store/Trade, valódi fizetés, SHARD-jóváírás, recept/szakma és account-transfer teljesítés még nincs bekötve. A mentett szabályok előkészítő konfigurációk. A generic SOAP-nyugta realm általi elfogadás, az offline FastForward queue/foglalás nem befejezett karakterhúzás. Az online Kick/Revive valódi játékhatása nem kapott klienses próbát; típusos parancsa és offline elutasítása ellenőrzött. A saját theme-manifest metaadata menthető/ellenőrizhető, tetszőleges külső sablonkód betöltése nem aktív. Részletes hiányzó natív stat/talent nem helyettesítődik dummy adattal.


## Saját MySQL, adminnavigáció és terminológia — 2026-12-15

Ez a kör a meglévő, még el nem fogadott feature fejlesztés folytatása. A Monsterre telepített runtime-forrás `7c0bebf0894f52f292aff05de544448c5ef74e49`; az image-ek változatlan tartalmú, digestre rögzített példányait a privát deployment receipt azonosítja. A későbbi tesztkimeneti/dokumentációs commit nem módosítja az alkalmazás forrását. Saját PR 2/6 továbbra felhasználói elfogadásra vár; nincs main-merge vagy Release.

A Functions EF Core DAL-ja a meglévő MySQL 8.4.13 külön `realmportal` adatbázisába ír, saját, kizárólag erre jogosult CRUD-fiókkal. Nyolc típusos portáltábla és EF migrációtörténet készült; nem egyetlen JSON-blob tárolása. A provider/connection/serverversion/migráció/import Dockerből konfigurálható, részletek: [PORTAL-DATA.md](PORTAL-DATA.md). Az egyszeri import megőrizte a régi titkosított értékeket, kéréslenyomatokat és pontos UTC időpontokat. A JSON kötet most csak olvasható; újraindításkor az SQL az irányadó.

A reprodukált menühiba URL-váltás mellett régi formot hagyott a képernyőn. Az explicit Section route-paraméter frissíti a tartalmat és a historyt. A natív bejárás további valódi hibát talált: Store/Trade mentése után a paraméter nélküli profession-editor régi revisionnel mentett. Az aktuális AdminSettings immár explicit paraméterként jut minden konfigurációs editorhoz és a beágyazott profession-csoporthoz. Új snapshot frissíti a mezőket; busy/hibás validálás azonos snapshot mellett megőrzi a draftot.

Bővített adminszabályok: reward időzóna/napváltási óra, Store/Trade kategóriák, profession skill/secondary/discovery policy, játékos Unstuck cooldown, payment provider környezet/clientID és titkosított secret csere/törlés. A titok visszaolvasás helyett csak tárolt állapotot ad; az üres mező megtartja. Valódi checkout és szolgáltatásteljesítés ettől nem aktiválódik. A WoW adatmezők canonical English értékeket renderelnek; a HU aliasok Class/Stats/Achievement Points/Item Level/Requires Level. Az öt katalógus 813 kulcsa/placeholderje egyezik,85 védett terminus és külön aliasguard ellenőrzött; a Docker build ugyanezt futtatja.

| Requirement | Evidence |
| --- | --- |
| Menüváltás és history, egymást követő mentések | `AdminSettingsMenuChangesContentWithoutReloadAndSupportsHistory`, `AdminSettingsSequentialSavesKeepOtherGroupsAndRefreshTheSnapshot`: pontos oldalcím/vezérlő, változatlan dokumentummarker, két csoport és ismételt mentés utáni visszaolvasás. |
| Magyar UI, angol játékadatok | `HungarianItemAndCharacterDataPreserveCanonicalWowTerms`: Strength/Head/binding/socket és az Achievement Points, Item Level 213, Requires Level 80 konkrét renderelése; a meglévő öt nyelvi eset is sikeres. |
| Valódi EF/MySQL-adattárolás | `MySqlPortalStateImportsLegacyJournalOnceAndPreservesEncryptedSecrets`, `MySqlPortalStateSerializesWritersAndRejectsStaleSettings`, `MySqlPortalStateUniqueReceiptFailureRollsBackEntireTransaction`: import/újranyitás, egyedi nyugta, konkurencia és teljes rollback. További esetek: aliasizoláció, case-sensitive ID, azonos auditduplikátum és DB-hibánál nincs JSON-fallback. |
| Bővített adminszabályok és védett provider-konfiguráció | `NativeAdditionalPoliciesAndEncryptedProviderCredentialsPersistPrivately`, `NativeAdditionalAdminFormsSaveAndReloadTheirOwnPolicies`: natív mentés/visszaolvasás, elutasítások/redakció, két reward-mentés újratöltés nélkül, megmaradó hibás draft, egymást követő market/profession mentés, providersecret reload után üres mező és explicit clear. |
| Külön kézi, olvasó bejárás | `ExploreAdminMenuHistoryFormsAndPublicGameTerminology`: adminlinkek, Enter/history, tényleges oldalkontrollok,1440/390 szélesség, Armory→karakter→item és valós média ready; böngészőkivétel/HTTP 5xx nélkül. [Indítás](PLAYWRIGHT-EXPLORATION.md). |

**Tiszta végső eredmények:** runtime [CI 49473648608](https://github.com/mortoize/wotlk-realm-portal/actions/runs/49473648608) sikeres,41 .NET/MySQL + 31 UI/API; helyben `artifacts/mysql-review-ui-clean.log` 31/31 és `artifacts/mysql-review-native-tests.log` 24/24; külön natív explorer `artifacts/exploration-native-final.log` 1/1. A JSON riportok összes tesztazonossága egyedi, expected 31/24/1, unexpected/skipped/flaky 0. A helyi korábbi közös outputdir ütközés nem termékassertion volt; a tiszta UI-futás külön outputtal ment, a natív konfiguráció végleg külön artifacts/native-playwright könyvtárat kapott. A CI build 1 meglévő AZFW0108 SDK-warning mellett 0 hibás; nem warningmentes állítás.

A privát megőrzési verifier sikeres: a 74 korábbi nyugta és 74 audit eredeti tényei/hash/időpont/sorrend, titkosított titkai és a JSON SHA változatlanok. Mind az 5 natív konténer ID/image/start/restart/status mezője az e kör előtti checkpointtal egyezik, ebben a körben natív restart nem volt. A 124 konfiguráció, 37 korábbi account identitás/GM-jog és az eredeti emberi karakterek/felszerelés megmaradtak; ugyanaz a wotlk network/project, csak a két portálservice kapott új image-et. Ideiglenes account 0. A történeti receiptben szereplő engedélyezett world-restart az előző, december 14-i köré.

UI-finish: az első friss teljes review settings-snapshot és három HU játékmező javítását kérte, kisebb validation/error CSS-specificitással. Egy korrekciós batch készült; **ugyanazon reviewer scoped Verdict Pass: ship**, mindhárom eredeti megállapítás resolved, nyitott eredeti hiba nélkül. Ez a korrekciók ellenőrzése, nem új teljes felületi tanúsítás. A friss dokumenter elkészült, a régi DESIGN.md és sidecar hash változatlan. Egy detector futott,7 advisory mind a változatlan ReconnectModal CSS-ben; javítás után nem futott újra. A first-viewport harness mobil Armory-tábla fold-próbája nem teljesült a meglévő szűrőhalmaz miatt; a kereső click-only ellenőrzése nem modellezi a gépelést. Ez nem új adminblokkoló; a valódi keresést külön teszt igazolja. A screenshotok/riportok ignorált helyi bizonyítékok.

Korlátok: natív Store/Trade/SHARD/recipe/profession/transfer teljesítés és valódi fizetés továbbra nincs bekötve. Az admin metaadatok mentése működik, nem checkout/webhook tanúsítás. Online Kick/Revive klienses játékhatás és a teljes médiakatalógus fájlonkénti újrahash továbbra nem igazolt. Nem állítunk teljes hozzáférhetőségi vagy biztonsági tanúsítást.


## Karakterállapot, payment és Armory — 2026-12-15

Ez a kör a meglévő, még el nem fogadott feature folytatása; a jelenlegi fizetési/SHARD-lehetőségeket ez a szakasz pontosítja. A Monsterre telepített és ellenőrzött runtime-forrás `40c55983c7cf0f3f8b9ce03c089fb4cff27189f2`, immutable címke `foundations-40c55983c7cf`. A dokumentáció későbbi commitja nem módosítja az alkalmazás forrását. Saját PR2/6 továbbra nyitott és nem merge-elt, felhasználói elfogadásra vár; nincs main-integrálás vagy Release.

**114 .NET/MySQL**, **38 UI/API**, **30 natív** és **1 külön bejáró teszt** sikeres; az ellenőrzött TRX/JSON jelentésekben nulla hiba, kihagyás vagy flaky eredmény. Runtime [CI49492763467](https://github.com/mortoize/wotlk-realm-portal/actions/runs/49492763467) sikeres Release-builddel, valódi izolált MySQL-lel és mindkét Docker-image buildjével. Öt nyelv ×925 kulcs, egyező helyőrzők és95 védett WoW-kifejezés. Helyi bizonyítékok: artifacts/followup-core-tests.log, followup-unit/followup-core.trx, followup-ui-tests.log, playwright-results.json, followup-native-tests.log, native-playwright-results.json és exploration/results.json.

| Requirement | Evidence |
| --- | --- |
| Online/offline/dead feltétel és friss célállapot | `CharacterOperationStateRulesRejectOnlyUnmetPrerequisites`, `NativeAdminUiOffersScopedSettingsPreviewAndOperationHistory`: közös szabályok és letiltott gombok; a backend újraellenőriz. |
| Admin botláthatóság, alapérték false | `NativeArmoryBotPolicyIncludesSearchRankingCountsAndDirectDetail`: mentett kapcsoló, lista/szám/rang/keresés és direkt részlet együtt változik. |
| Case-insensitive autocomplete | `NativeCharacterAutocompleteIsCaseInsensitiveForNamesAndAccounts`: tényleges account- és karakternév-keresések. |
| Saját Unstuck, HS/fallback és halott cél | `NativePlayerUnstuckChecksOwnershipRevisionCooldownAndResurrectsDeadClone`, `NativeUnstuckWithoutHomebindUsesTheStartingCapital`: jogosultság/revision/cooldown, tényleges koordináták, corpse törlés és AT_LOGIN_RESURRECT=0x800. A teljesülés a következő játékbeli belépéskor történik; ez nem klienses login-próba. |
| FF level×gear ármátrix és hiányzó tarifák | `FastForwardPricesAreIndependentByLevelAndGear`, `AdditionalServiceRatesAreKnownAndValidated`, `AdminFastForwardMatrixAndMissingServicePricesPersistIndependently`: nyolc támogatott kombináció, Race Change/Faction Change/Character Transfer/Account Merge; nincs önkényes éles ár. |
| Adminból választható currency és adat nélküli Dummy | `AdminPaymentCatalogOffersCurrencyChoiceWithoutEnablingRealPayments`, `NativeDummyPaymentCreditsExactlyOnceAndCurrencyIsAdminSelectable`: EUR/HUF/USD és nagy egész SHARD-érték, egyszeri SQL-jóváírás. |
| PayPal/Stripe pontos összeg és hitelesítés | `PayPalSdkCapturesApprovedOrderWithStableKeyAndVerifiesCapture`, `PayPalWebhookDelegatesSignatureVerificationOnlyToPayPal`, `StripeSdkCreatesHostedCheckoutWithFrozenPriceAndStableIdempotency`, `StripeWebhookRequiresFreshUntamperedSignatureAndMatchingEnvironment`: hivatalos SDK-k, kontrollált HTTP és saját MySQL; nem valódi merchant-elfogadás. |
| Megszakadt fizetés, refund és egyszeri credit | `PaymentWebhookAndReturnRaceCreditExactlyOnce`, `StripeInspectionMarksAlreadyRefundedOrDisputedCapturesForReview`, `PaymentRefreshResumesFrozenCreatingOrderAfterReload`, `PaymentDummyResumesBoundOrderAfterCreditWriteInterruption`: tranzakciós ledger, befagyasztott order, refund/dispute review és reload utáni folytatás. |
| Áttekinthető Armory és megőrzött draft | `ArmoryEquipmentAndStatsAreSeparateAndFiltersAreProgressive`, `NativeCharacterRefreshPreservesAdminAndFastForwardDrafts`: szűrés/grid/részlet, tényleges 44×44 karakterlink, külön Equipment/Stats; revision csak az előnézetet érvényteleníti, classváltáskor a Spec is egyezik a látható alapértékkel. |
| Wallet return és hiba utáni folytatás | `NativeWalletRetainsRequestAfterProvider503`, `NativeWalletInitialFailureOffersRetryWithoutPerpetualLoading`, `NativeWalletResumesCreatingDummyOrderAfterReloadWithoutNewPurchase`: explicit saját return, kezdeti hiba+retry és befagyasztott kérés. Ezek HTTP-stubos UI-próbák. |

A saját adatbázis additív második migrációja a külön privát portalDB-mentés után került fel:13 portáltábla és EF-history, két migráció. Új payment/package/wallet/ledger/event táblák, változatlan játékadatbázis-jogok; a runtime továbbra csak saját CRUD-jogú, automatikus migráció nélkül. A private profile Payments.PublicBaseUrl fix HTTPS origin. A payment-secret/webhooksecret write-only, AES-védett; a csomagár/currency a szerveroldali orderben befagyasztott. Részletek: [PAYMENTS.md](PAYMENTS.md), [PORTAL-DATA.md](PORTAL-DATA.md), [NATIVE-ADMINISTRATION.md](NATIVE-ADMINISTRATION.md).

A friss teljes UI-review hat hibát jelzett: string-paraméterek kötése, Apply account-cél, refresh miatti draftvesztés, kanonikus akciónevek, kezdeti wallet-hiba és karakterlink-célméret. Egy összefüggő korrekció és a Spec-default megerősítése után **scoped Verdict Pass: ship az F1–F6 javításokra**, nyitott eredeti megállapítás nélkül. Nem egész felületre szóló tanúsítás. Friss dokumenter elkészült; DESIGN.md és .impeccable/design.json hash szerint változatlan. Egy finish-detektor futott34 advisory/0primary eredménnyel, korrekció után nem ismétlődött. Hivatalos first-viewport ellenőrzés és390/1440 képek a végleges runtime-ról; a többi sablon/nyelv/szélesség a normál UI-regresszió része. Képek: ignorált .impeccable/review/armory-payments.

Az első végső natív kísérlet29/30 lett: a bejáró folyamat tesztaccount-takarítása még futott az új natív fixture létrehozásakor, a guard helyesen elutasította az eltűnt ideiglenes accountot. Nem számított sikernek; archivált JSON/log után teljes, folyamatkilépést is megváró elkülönített futás30/30. A guard és az elvárt eredmények nem lettek gyengítve. A megszakadt takarítás előtt átírt három globális tesztmezőt (automaticRewards, legacy prices.ff, realm3.username) a privát pre-phase saját SQL-mentés pontos értékeire, verzióellenőrzött admin API-val állítottuk vissza; minden más beállítás azonosságát és a végső fixture-takarítást külön ellenőriztük.

A végső privát megőrzési ellenőrzés5 natív konténer pontos állapotát/indulását változatlannak találta, e körben natív restart nem volt. Megmaradt124 config,37 eredeti identitás/GM-jog, a játékosadatok/felszerelés,74 importált receipt és74 audit, titkosított értékek/pontos időpontok és a read-only legacy JSON SHA. Ideiglenes account0; ugyanaz a wotlk projekt/hálózat és kizárólag a két portálkonténer frissült. Core/mod forrásmódosítás vagy rebuild nem történt.

Korlátok: nincs megadott merchant-kulcs és nincs külső PayPal/Stripe Sandbox/Live vásárlási elfogadás; a valódi providerek kikapcsolva maradnak. Native fizetős Store/Trade/szolgáltatás/szakma/transfer és napi reward teljesítés továbbra nincs aktiválva. Refund/dispute review wallet-holdot ad, admin feloldási/refund workflow még nincs. Natív hiányzó stat/talent nem kap kitalált adatot. Nem teljes WCAG/biztonsági vagy összes útvonal/eszköz tanúsítás.


## Teljes Armory, valódi napló és opcionális indok — 2026-12-15

Ez a szakasz pontosítja a korábbi fázisokat. Ellenőrzött runtime: `2b0631dc8cec26d6dc5746f4500571390d9ddb8a`, immutable `foundations-2b0631dc8cec`; [CI49512561268](https://github.com/mortoize/wotlk-realm-portal/actions/runs/49512561268) sikeres Release-builddel, mindkét Docker-image-dzsel és **121 .NET/MySQL +42 UI/API** esettel, kihagyás nélkül. A tényleges TRX/JSON minden esetét és eredményét ellenőriztük; a helyi teljes UI/API-futás is42/42. Öt katalógus ×982 kulcs, egyező helyőrzők és95 védett WoW-kifejezés.

A natív teljes futás33 sikeres/1 hibás teszttel zárult: az angol napló három azonos Appearance change sorát egyetlen elemnek váró tesztkijelölés volt kétértelmű. Pontos első egyezésre szűkítés után az érintett `NativeRewardAndAppearanceFormsShowAndPersistSavedValues` külön1/1 sikeres. A34 egyedi natív eset utolsó eredménye így sikeres, **nem egyetlen34/34-es futást állítunk**. A korábbi hibás jelentés megmaradt. A F1–F4 korrekció után további öt célzott natív eset5/5 sikeres (FF, gombok, reward/napló, valódi receipt, részletek +390/768/1440 pointer/keyboard geometria). Külön `ExploreAdminMenuHistoryFormsAndPublicGameTerminology`1/1 sikeres. A teszt, a natív képellenőrző és a bejáró teljes folyamatkilépése/takarítása egymást követte; nem volt párhuzamos fixture-tulajdonos.

Bizonyítékok (ignorált helyi artifacts): armory-journal-review-unit/armory-journal-review.trx, armory-journal-reviewed-ui-results.json, armory-journal-reviewed-native-results.json, armory-journal-native-confirmed-results.json, armory-journal-native-selector-results.json, armory-journal-validation-index.json és exploration/results.json. Az index megőrzi a külön futások eredetét és az egyedi esetek utolsó állapotát.

| Requirement | Evidence |
| --- | --- |
| Minden karakterművelet online/offline feltétele, opcionális/üres/rövid indok, Race Change | `NativeAllCharacterButtonsFollowOnlineStateWithOptionalAndShortReasons`: offline→online→offline minden akcióra, üres/kétkarakteres Race Change előnézet, FF Apply/Prepare, elavult quote törlése. A feltételes SQL-flag fixture nem valódi world-login. `CharacterOperationStateRulesRejectOnlyUnmetPrerequisites` a közös szabályt külön ellenőrzi. |
| Realmre szűkített karakterkeresés | `NativeCharacterRealmFilterClearsTargetAndScopesSearch`: aktív realm alapérték, cél/előnézet törlése, másik realmen üres keresés, visszaváltás után saját találat. `NativeCharacterAutocompleteIsCaseInsensitiveForNamesAndAccounts` tényleges kis/nagybetűs név/account lekérdezés. |
| Időzóna dropdown és mentés | `RewardTimezoneChoicesArePortableUniqueAndIncludeTheExistingDefaults`, `NativeAdditionalAdminFormsSaveAndReloadTheirOwnPolicies`: IANA-lista, UTC/Budapest, valódi SELECT, mentett timezone/reset óra és invalid API-érték elutasítása. |
| Valódi, teljes műveleti napló | `MySqlOperationLogRetainsHistoryAndPagesBeyondBootstrapLimit`: valódi MySQL,2505+ audit/130 receipt, szűrés/idősáv/rendezés/lapozás/jogosultság és írás utáni megőrzés. `NativeOperationLogUsesPersistentReceiptsFiltersAndFreshRealmAuthority`: tényleges üres indokú Race Change receipt, request/actor/állapot, UI-részletek, újraellenőrzött scope. `NativeAdminJournalSurvivesFunctionsRestart`: tartós saját SQL-adat. |
| Statmentés és csoportosított Stats | `NativeArmoryDetailsShowStoredStatsBothTalentBuildsRecipesAndAchievements` kontrollált mentett értékeket ellenőriz. A privát `verify-portal.py` emellett igazolja a két engedélyezett configértéket, reload/saveall bizonyítékot és az öt natív konténer változatlan indulását. |
| Talentek, aktív Spec/dual build/glyph, profession/recipe, achievements | `NativeTalentsUseSpecMasksHighestRanksActiveGroupAndGlyphTypes`, `ProfessionMetadataCountsCraftSpellsWithoutIncludingPassiveSkills`, `NativeAchievementCatalogFiltersStatisticsFactionAndHiddenUnearnedRecords`, `ArmoryMetadataRejectsForeignFieldsAndOutOfBoundsStrings`: független DBC fixture-várakozások. A natív részletteszt két buildet, valódi skill maximumot, First Aid nevet, recipe2663-at és achievement6 pontos dátumát, valamint mind a négy UI-szakaszt ellenőrzi. |
| Szűrés/rendezés a tartós gridfejlécben, külön panel nélkül | `ArmoryGridHeaderFiltersSurviveEmptyResultsAndSortEveryColumn`: üres keresés után megmaradó fejléc/fókusz/visszaállítás, minden rendezhető oszlop és online-szűrés. `ArmoryEquipmentAndStatsAreSeparateAndFiltersStayInTheGrid`: külön szakaszok és használható karakterlink. |

A szerver csak ezt a két beállítást kapta: `PlayerSave.Stats.MinLevel=1`, `PlayerSave.Stats.SaveOnlyOnLogout=0`. A saját core mindkettőt reloadolja; `reload config` és `saveall` után0-ról100-ra nőtt a mentett stat-sorok száma. Nem indult natív konténer újra. Korábban offline, mentett sor nélküli játékos következő tényleges játékbeli mentése szükséges; a portál nem gyárt helyette adatot. A megjelenítés mentett állapot, az aktuális buffok eltérhetnek.

A Functions meglévő natív olvasó/regisztráló SQL-fiókja három character sémában pontosan kilenc SELECT-táblajogot kapott (character_talent, character_spell, character_glyphs). Játékadat UPDATE/DELETE jog nem került hozzá. Saját MySQL-séma:14 tábla EF-historyval együtt, továbbra két migráció és ApplyMigrations=false. A napló szerveroldali, stabilan rendezett, repeatable-read count/page lekérdezés; nincs bootstrap-last100 vagy csendes SQL-audit-last2000 csonkítás. Titok/hash nem kerül a DTO-ba.

A privát megőrzési ellenőrzés sikeres:5 natív konténer változatlan/no restart,123 változatlan config +1 kizárólag két sorban engedélyezett módosítás,37 eredeti identitás/GM-jog/játékosfelszerelés,74 importált receipt és74 audit/titkosított érték/pontos időpont, read-only legacy JSON SHA. Ideiglenes account0, ugyanaz a wotlk projekt/hálózat; csak két portálkonténer frissült. Core/mod forrásmódosítás vagy rebuild nem történt. A történeti `authorized_world_restart=true` a december14-i külön engedélyre utal; ebben a fázisban restart nem volt.

A teljes UI-review négy P2 megállapítást adott (talent-részletek közelsége, teljes/terminális naplóállapotok, debounced keresés, hibás query utáni régi sorok). A közös korrekció elkészült; `NativeJournalFiltersExposeEveryPersistedState`, `NativeJournalDebouncedSearchCannotUndoNewerResetOrFilter`, `NativeJournalFailedQueryHidesPreviousRowsAndRetryUsesCurrentContext`, `FastForwardTerminalResultsNeverReportOngoingProcessing` és a natív részletteszt geometriai/fókusz-állításai sikeresek. A scoped Verdict Pass **ship az eredeti F1–F4 javításokra**, nyitott megállapítás nélkül; nem egész felületre szóló tanúsítás. Ugyanazon fájlnevekre készült33 natív recapture három sablon/390/768/1440 méretben, valamint hat pointer/keyboard viewportkép; mind túlcsordulásmentes. Egy finish-detektor futott36 advisory/0primary eredménnyel, korrekció után nem ismétlődött. DESIGN.md és .impeccable/design.json hash szerint változatlan. A friss dokumenter elkészült: UI-IMPLEMENTATION.md és COMPONENTS.md az aktuális működést és bizonyítékhatárokat írja le.

További működési és adatforrás-részletek: [ARMORY-DATA.md](ARMORY-DATA.md), [OPERATION-LOG.md](OPERATION-LOG.md), [NATIVE-ADMINISTRATION.md](NATIVE-ADMINISTRATION.md). Ez továbbra a megnyitott saját feature folytatása; a saját PR2/6 elfogadás előtt nem merge-elt, nincs verziózott Release. Külső merchant-elfogadás, teljes game-client world-login és teljes hozzáférhetőségi/biztonsági tanúsítás nem része a bizonyítéknak. Native fizetős commerce/szakma/transfer és napi reward teljesítés változatlanul későbbi munka.
