# TOTP, levélküldés és telepítés

## Hatókör

A portál identitása továbbra is a WotLK account. A Native backend az auth adatbázis SRP6-jelszavát és `totp_secret` mezőjét használja; nincs második felhasználói adatbázis. A Web kizárólag a privát Functions API-t hívja. A megoldás két konténerből áll, Azure-szolgáltatás, Service Bus vagy külön mail worker konténer nélkül.

A játékos saját biztonsági oldala `/account/security`, az adminé `/admin/security`. A globális GM a `/admin/mail` alatt állítja a levélküldőt és a TOTP-szabályokat, a `/admin/mail/templates` alatt az öt nyelv levélsablonjait, a `/admin/mail/log` alatt követi a küldést. Alapértelmezésben adminnak kötelező, játékosnak választható a TOTP. A szabályváltozás a meglévő portál-sessionökre is érvényesül: szükség esetén csak párosításra használható belépést kapnak.

## TOTP és helyreállítás

Az authenticator szabványos `otpauth://` QR-kódot vagy kézi kulcsot kap: SHA1, hat számjegy, 30 másodperc. Microsoft Authenticator, Google Authenticator és más szabványos alkalmazás használható; nincs alkalmazásonkénti felhőintegráció. A QR helyben készül, külső QR-szolgáltatást nem hívunk. Az óra szinkronizálása az üzemeltető feladata; a kódellenőrzés ±1 időablakot fogad el.

A párosítás tíz percig él, és csak az új alkalmazás kódjának igazolásakor aktiválódik. Cserekor addig a régi faktor marad érvényes. A tíz egyszer használatos recovery kódot egyszer mutatjuk; csak hashük kerül az adatbázisba. Recovery-belépéshez a közös jelszó is kell, és az csak új authenticator párosítására jogosít. Ha megszakad az aktiválás a natív írás után, a következő igazolt belépés egyezteti a mentett szándékot. Ilyenkor a meg nem jelenített recovery kódok újragenerálhatók a biztonsági oldalon.

A natív formátum a saját core AES-128-GCM/BigNumber kulcskezeléséhez igazodik. A `Native.TotpMasterSecret` az authserver/worldserver **meglévő** `TOTPMasterSecret` értéke; a backend ellenőrzi az `auth.secret_digest` Argon2id hashét. Eltérés esetén nem aktivál TOTP-t. A kulcsot itt nem forgatjuk és a core-t nem konfiguráljuk át. A master key nélküli legacy formátum csak akkor használható, ha a natív adatbázis is ilyen állapotban van.

Fontos határ: a portál adminokra vonatkozó kötelező párosítási szabálya nem új core-szabály. Egy korábban létező GM faktor nélküli játékbelépésének tiltása külön core-feladat volna. Új első admin viszont már igazolt faktorral kap GM-jogot. A portál saját kódfelhasználási lépést tart fenn; játék és portál között nincs közös OTP replay-nyilvántartás. A jelszó vagy faktor natív megváltozása érvényteleníti a korábbi portál-sessiont.

## Saját MySQL és titkok

A meglévő MySQL-példányon külön portáladatbázist használunk, EF Core DAL-lal. A `20261215104135_AccountSecurityAndMail` migráció a korábbi sémához `portal_security` táblát ad; nem változtat core-táblákat. Az optimista konkurenciavédelemmel mentett, AES-256-GCM-mel titkosított dokumentum a pending párosításokat, recovery hasheket, e-mail challenge-eket, levélküldőtitkokat és outboxot tárolja. A biztonsági események ugyanabban a saját DB-tranzakcióban a meglévő `portal_audit` naplóba is bekerülnek. Ez a kis családi/teszt telepítéshez készült; nagy levélforgalomhoz az aggregate felbontása szükséges lehet.

A Functions `Security__StatePath` könyvtára **tartós és privát**:

| Fájl | Szerep |
| --- | --- |
| `security.key` | A portál biztonsági dokumentumának és telepítési konfigurációjának 32 bájtos kulcsa |
| `installation.enc` | Titkosított telepítési konfiguráció és installerállapot |
| `setup.token` | Helyi operátori telepítési token; a weben nem olvasható ki |

Compose alatt a `functions-security` volume ezt őrzi. Linuxon a fájlok 0600, a könyvtár 0700 jogot kap. A Monster bind mount tulajdonosa a Functions 10001-es UID-je legyen. A `Native.SecretsKey` a korábbi portálbeállítások külön kulcsa, ezt is meg kell őrizni; a telepítő meglévő titkosított adatok mellé nem generál helyettesítőt. Az env/mountolt üzemeltetői konfiguráció elsőbbséget élvez a varázslóban mentett hiányzó értékekkel szemben.

## Első telepítés és frissítés

1. Az operátor létrehozza a külön DB-t és SQL-felhasználókat. A [kézi SQL-példa](../deploy/sql/portal-security-grants.example.sql) az installerből is letölthető: `/setup/access-example.sql`. Ez példa, soha nem fut automatikusan. Valós jelszavakat és saját DB-neveket kell megadni.
2. A runtime natív user a meglévő olvasási/INSERT jogai mellé csak az account `totp_secret`, `email`, `salt`, `verifier`, `session_key` oszlopaira kap UPDATE jogot. `account_access` írási jogot nem kap. A portál DB-jén saját migrációs jog kell, vagy külön migrátorral előre kell futtatni a migrációt.
3. Beállítás: `Portal__Mode=Native`, `PortalData__Provider=MySql`, saját `PortalData__ConnectionString`, verzió, és a meglévő `Native` konfiguráció. A hiányzó kapcsolatok a varázslóban is megadhatók. A Functions hiányos Native-konfigurációval is elindítja a setup API-t; nem vált át Dummyra. A Web `/health` a folyamatot, `/health/ready` a backend használhatóságát jelzi.
4. Operátori konzolon egyszeri token kérhető:

   ```sh
   docker compose exec functions dotnet RealmPortal.Functions.dll --setup-token
   ```

   Monsteren a szolgáltatás neve `portal-functions`. A tokent privát konzolon kell kezelni, majd HTTPS-en a `/setup` oldalra beírni. Token nélkül nem láthatók kapcsolatok vagy adminadatok. A token 24 órás; lezárt installert ez a parancs nem nyit újra.
5. Az installer kapcsolatteszt után a saját DB migrációját futtathatja. Alternatíva:

   ```sh
   docker compose exec functions dotnet RealmPortal.Functions.dll --migrate-portal
   ```

6. Létező emberi globális GM esetén annak jelszó- és TOTP-igazolása szükséges. Ha nincs ilyen account, az első GM új accountként, igazolt TOTP-vel készül. Ehhez külön, egyszer megadott bootstrap SQL-kapcsolat használható; jelszava nem kerül a telepítési konfigurációba. Az account, realmcharacters és a tényleges `gmlevel=3, RealmID=-1` jogosultság egy natív tranzakció. Adatbázisszintű advisory lock védi a párhuzamos elsőadmin-létrehozást. SOAP/technikai account nem számít emberi adminnak; a realm SOAP-accountnevei és `Security__TechnicalAccounts__N` konfigurálható lista kimaradnak.
7. Szervernév, publikus URL, sablon és dropdownból időzóna adható meg. Levélküldő nélkül is lezárható a telepítés; ezután a tulajdonosi token használhatatlan.

Az installer nem hoz létre adatbázist vagy runtime SQL-felhasználót. DB-hiba esetén „nem ellenőrizhető” állapotot ad, és nem tételezi fel, hogy nincs admin. Meglévő rendszer frissítésénél először a DB/oszlopjogok, a tartós volume és az eredeti kulcsok legyenek rendben. Ezután migráció és teszt következzen. A release önmagában nem telepítés.

## Levélküldők

| Provider | Beállítás |
| --- | --- |
| Disabled | Nincs levélküldés; a telepítés működhet nélküle |
| Dummy | Csak szintetikus admin-tesztlevél és előnézet; valódi e-mail-igazolásra nem használható |
| Microsoft 365 / Graph | Delegált OAuth vagy alkalmazásjogosultságos küldés |
| Gmail API | OAuth, saját Google-projektből |
| SMTP | Kötelező STARTTLS vagy TLS; jelszó vagy Microsoft/Google XOAUTH2 |
| SMTP preset | Amazon SES, SendGrid, Postmark, Brevo, Resend; a tényleges SMTP-adatok adminból szerkeszthetők |

Az OAuth-app az üzemeltetőé. A portálon a provider, küldőcím, tenant/client ID és titok beállítása után a „Postafiók csatlakoztatása” a szolgáltatóhoz irányít. A callback a beállított HTTPS publikus origin `/mail/oauth/callback` útvonala; ezt pontosan fel kell venni az app redirect URI-i közé. Az engedélyezés sessionhöz és profilverzióhoz kötött state/PKCE ellenőrzéssel történik. Ez levélküldési hozzájárulás, nem Google/Microsoft-alapú portálbelépés.

Microsoft delegált Graph: `Mail.Send` + `offline_access`; app módban application `Mail.Send`, admin consent és a választott postafiókra szűkített hozzáférés szükséges. Gmail: `gmail.send`, offline access és a saját consent screen/app publikálási követelményei. SMTP OAuth: Microsoft `SMTP.Send`/alkalmazásmódban `SMTP.SendAsApp`, Google SMTP-hez `https://mail.google.com/`. A kliens titka/refresh token nem kerül vissza a UI-ba. Alkalmazásmódnál nincs interaktív postafiók-csatlakoztatás.

A kapcsolatteszt nem küld levelet. Külön tesztlevél mutatja a küldést. Szolgáltatói elfogadás nem kézbesítési igazolás. Az outbox öt kísérletig fokozatosan újrapróbál átmeneti hibát; küldés közbeni bizonytalan eredményt vagy lejárt worker-lease-t **nem küld újra automatikusan**. A napló maszkolt címzettet, állapotot és biztonságos hibaüzenetet mutat. Valódi levelek teljes tartalmát nem teszi az admin-előnézetbe. Külső provider tényleges kézbesítése saját hitelesítő adatokkal ellenőrizendő.

## E-mail-folyamatok

Az e-mail alapból választható; meglévő cím ellenőrizetlenül indul. Kötelező e-mail esetén a natív account csak a 24 órás igazoló link felhasználásakor készül el. Címcsere jelszót és meglévő TOTP esetén friss kódot kér, majd az új cím igazolását; a változásról régi és új ellenőrzött cím értesül. A link tokenje URL-fragmentben marad, nem kerül a szerver query-logjába. A biztonsági oldalak nem cache-elhetők.

A jelszó-visszaállítás 30 perces, egyszer használatos linket küld a már igazolt címre. Ismeretlen account ugyanazt a nyilvános választ kapja. Meglévő TOTP-t a link nem töröl és nem kerül meg: a közös SRP6-jelszó megváltoztatásához az is szükséges. Hiányzó authenticatorhoz recovery kód vagy operátori helyreállítás kell.

A hat alapértesítés öt nyelven van meg (hu/en/de/es/ru), adminból szerkeszthető tárggyal és egyszerű szöveggel. A küldő HTML-t biztonságosan ebből állítja elő. WoW-neveket és szakkifejezéseket nem fordítunk. A levélkérés pillanatában rögzített sablon/profil kerül a sorba; későbbi szerkesztés nem ír át már várakozó levelet.

## Mentés és vészhelyreállítás

A portál DB, `functions-security` volume, `Native.SecretsKey`, a natív TOTP master key és az auth DB **összetartozó mentése** szükséges. A `security.key` elvesztésekor nem szabad új kulccsal felülírni a meglévő adatokat: az eredeti mentést kell visszaállítani. A DB és a kulcsmentés hozzáférését külön kell védeni.

Ha az összes emberi admin elvesztette az authenticatorát és recovery kódját, kizárólag helyi operátori konzolról:

```sh
docker compose exec functions dotnet RealmPortal.Functions.dll --recover-admin ACCOUNTNAME
```

Ez az adott emberi globális GM közös faktorát törli, a korábbi recovery kódokat érvényteleníti és a műveletet naplózza; a következő portálbelépés csak újrapárosításra jogosít. Nem változtat jelszót vagy GM-jogot. A kötelező párosítás játékbeli hatókörére a fent leírt core-korlát érvényes. Normál adminműveletként másik account TOTP-resetje friss saját jelszót, TOTP-t és célmegerősítést kér.

## Ellenőrzés

```sh
docker compose -f compose.persistence-test.yaml up -d --wait
# PORTAL_TEST_MYSQL: a compose.persistence-test.yaml izolált localhost DB-kapcsolata
dotnet test tests/RealmPortal.Native.Tests -c Release
docker compose -f compose.yaml -f compose.test.yaml up --build -d --wait
npm test
npm run test:security
```

A külön security Playwright-kör kizárólag Dummy backend ellen fut: anonim setup-védelem, játékos párosítás/recovery/korlátozott session, admin provider/sablon/tesztlevél, 1440/768/390 px. A .NET tesztek natív AES/SRP6/Argon2-kompatibilitást, valódi izolált MySQL-migrációt és konkurenciát, megszakítás utáni folytatást, jogosultságot és fake HTTP-n Graph/Gmail protokollt vizsgálnak. Valódi provider-fiókot vagy éles WotLK accountot a teszt nem módosít.

## Profil és munkamenet

A `/account/profile` és `/admin/profile` ugyanannak a WotLK accountnak a saját, privát webes kiegészítése. A megjelenített név, legfeljebb 500 karakteres bemutatkozás és avatar opcionális; egyik sem nevezi át a WotLK accountot. Az avatar JPEG/PNG/WebP forrásból, legfeljebb 2 MB feltöltésből, böngészőben készül legfeljebb 256 × 256 képpontos JPEG-ként. A backend újra ellenőrzi a méretet és a JPEG-burkolatot; külső kép-URL, SVG és HTML nem fogadható el. A profil és képe külön `portal_profiles` EF-táblában, AccountRef szerint, optimista verzióellenőrzéssel tárolódik a saját portáladatbázisban. Nincs nyilvános profilvégpont. A mentett nyelv a következő bejelentkezéstől alapértelmezett; a felső nyelvválasztó közben bármikor használható. Az e-mail/TOTP és helyreállítás a Fiókbiztonságban marad.

A teljes belépéssel megnyitott Fiókbiztonság és Szerverstátusz a szerepkörös alkalmazáskeretet tartja meg. A csak párosításra jogosító belépés külön, korlátozott keretben marad. A recovery kódok az egyszer látható listából TXT-fájlba tölthetők le; nincs későbbi kódlekérő végpont vagy böngészős tartós tárolás.

Alapértelmezésben az admin 8, a játékos 24 óra inaktivitás után jár le. A látható oldalon végzett aktivitás ötperces HTTP-frissítéssel hosszabbítja a cookie-t és a natív sessiont. Háttérben hagyott, inaktív lap nem tartja életben a belépést. A teljes munkamenet legfeljebb 7 napos, a párosítási belépés változatlanul 10 perces. A natív jelszó-/TOTP-/GM-ellenőrzések és a visszavonás minden meghosszabbításnál megmaradnak. Az új értékek új belépéstől érvényesek.

Compose-beállítások mindkét portálkonténerhez: `PORTAL_ADMIN_IDLE_MINUTES=480`, `PORTAL_PLAYER_IDLE_MINUTES=1440`, `PORTAL_ABSOLUTE_MINUTES=10080`. Közvetlen .NET konfigurációként ezek a `Sessions:AdminIdleMinutes`, `Sessions:PlayerIdleMinutes`, `Sessions:AbsoluteMinutes` kulcsok. Mindkét szolgáltatás ugyanazokat az értékeket kapja.

## Napi jutalom összege

Az admin Napi jutalom oldalán a SHARD-összeg egész számként állítható, alapértéke 1. Kézi és automatikus mód ugyanazt az értéket használja; az összegváltás nem hoz létre új napi jogosultságot. A beállítás saját EF-oszlopban mentődik; a meglévő sorok migrációs alapértéke 1. A Dummy a beállított összeggel ellenőrzi az emberi világba lépést és az egyszeri jóváírást. A natív napi aktivitás/jóváírás továbbra is a külön, még nem bekötött szolgáltatások közé tartozik, ezt az adminfelület jelzi.

## Tesztküldés és nyelvek

A tesztküldés nyelve külön választható. A gomb mellett látható várólista-/feldolgozási állapot az adott kérés azonosítójához tartozik, majd szolgáltatói átvétel, Dummy-eredmény vagy hiba jelenik meg. Az átvétel nem igazolt kézbesítés. Az állapotlekérés hibája nem küldi újra a levelet. A meglévő, egyedileg módosított nyelvi sablonok megmaradnak, a hiányzó nyelvek alapváltozatot kapnak.
