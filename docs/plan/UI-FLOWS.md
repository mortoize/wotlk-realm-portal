# RealmPortal második tervezési kör

Állapot: 2026-12-14. Funkcionális terv és kattintható, helyi minta. Külön játékos- és adminfelület, a már kiválasztott Dalaran arculattal. Nincs termék-, core-, modul-, Docker- vagy adatbázis-módosítás.

## Felületek és határok

| Felület | Tervezett útvonal | Elsődleges feladat |
| --- | --- | --- |
| Publikus | /, /armory, /status | Információ, keresés, elérhetőség; a részletes UI későbbi kör |
| Játékos | /account, /characters, /shop, /store, /trade, /account/game-accounts, /wallet, /orders | Saját karakter, napi jutalom, LVLUP és szakmák, szerverbolt, játékospiac, fiók/transzfer, pénztárca és teljesítési állapot |
| Adminbelépés | /admin/login | Külön adminhitelesítés és MFA; játékosfiókkal nincs adminjog |
| Admin | /admin/, /admin/characters, /admin/services, /admin/pricing, /admin/payments, /admin/realms, /admin/rewards, /admin/operations, /admin/commerce, /admin/accounts, /admin/appearance | Karakterkezelés és FF LVLUP, a webes funkciók konfigurációja és egyeztetése |

A két prototípus külön dokumentum, nincs a játékosmenüből adminváltó. Az admin mintakódja 123456; ez csak a belépési képernyő működését szemlélteti. Az éles hitelesítés, jogosultságvizsgálat és a védett API-k későbbi követelmények. Az admin kódja és konfigurációja az éles játékosoldal kiszolgált állományai közé sem kerülhet. A prototípusok külön mintaállapotot használnak; adminmentés nem írja át a másik előnézetet.

## Játékosfolyamat

1. A játékos realmet és saját célkaraktert választ. A pénztárca a bejelentkezett WotLK accounthoz tartozik; a portálfiók ugyanaz az account, realmváltáskor nem változik.
2. A katalógus csak az engedélyezett, végrehajtható szolgáltatásokat kínálja. A cél lehet karakter vagy játékfiók; a két szintet meg kell nevezni.
3. Az ajánlat tartalmazza a cél azonosítóját és tulajdonosi verzióját, realmet, szolgáltatást, paramétereket, árat, árverziót, feltételeket és lejáratot. Cél- vagy paramétermódosítás után új megerősítés kell.
4. Elfogadáskor a Functions újra ellenőriz, és helyi tranzakcióban rendelést, fedezetfoglalást és feldolgozandó feladatot rögzít.
5. A teljesítés az eredeti ExecutionId/kérésazonosító szerint történik; állapota a Műveleteim oldalon követhető.

| Állapot | Elérhető SHARD | Játékosnak mutatott következő lépés |
| --- | --- | --- |
| Ajánlat | Változatlan | Cél, tartalom és ár ellenőrzése |
| Foglalt / feldolgozás alatt | A foglalással csökken | Állapot követése |
| Belépésre vagy biztonságos állapotra vár | Foglalás megmarad | A feltétel teljesítése; nem kell újra vásárolni |
| Teljesült | A foglalás egyszer végleges terheléssé válik | Teljesítési nyugta megtekintése |
| Biztosan nem teljesült | Egyeztetett teljes felszabadítás | Javítás után új ajánlat kérhető |
| Eredmény nem ismert / részleges eredmény | Foglalás megmarad | Az eredeti művelet egyeztetése; nincs vak újraküldés vagy refund |

Az FF és a DM/PB hozzáférések saját tartós műveleteire lehet támaszkodni. A hagyományos core-parancsok szöveges válasza nem univerzális idempotens bizonylat. Az engedélyezési flag beállítása és a játékos későbbi névválasztása két külön állapot: szolgáltatásonként kell meghatározni, melyik a számlázható teljesítési pont. A prototípus egységesen a mintateljesítésig tartja a foglalást.

## Dummy fizetés

Mennyiség → pozitív egész ellenőrzése → hitelesített saját wallet → PaymentIntent → jóváírás → napló. A mennyiségnek nincs kötelező csomagmérete vagy mesterséges üzleti plafonja. Az adatbázis numerikus tartományát külön kell véglegesíteni; túlcsordulás nem lehet csendes.

Nincs fiat fizetendő összeg, külső checkout, bankkártya, számlázási cím vagy providerregisztráció. Ugyanazon kérés ismétlése az eredeti eredményt adja. Azonos payload mellett külön, tudatosan indított új feltöltés új kérésnek számít. A prototípus a siker után külön Új feltöltés gombbal különíti el ezt.

A Dummy a fizetési provider helyettesítője. A valódi realmre teljesítés vagy a teljesen helyi realm-szimuláció külön beállítás; egyikből nem következik automatikusan a másik. A mostani prototípus mindkét oldalt kizárólag helyi mintaállapottal szemlélteti.

PayPal kötelező tervezett adapter. A további providerekről még nincs választás. A játékos csak konfigurált, ellenőrzött és engedélyezett providert kap. Kikapcsolás után új feltöltés nem indítható, a folyamatban lévő fizetések egyeztetése és a korábbi napló megmarad.

## Napi SHARD

A felhasználó által elfogadott alapérték: a kézi claim az adott szervernap végéig él. A szervernap határa kiinduló javaslatként 00:00 UTC, helyi kijelzéssel. A lejárat látható; a késve beérkező bizonyíték és az esetleges kiesési kompenzáció külön szabályt igényel, nem hoz létre csendben hosszabb claimet.

Egyedi kulcs: AuthDomainId + AccountId + RewardProgramId + ActivityDay. A napi összeg mindkét módban 1 SHARD. Ember nélküli botbelépés, webbelépés, authentikáció vagy karakterválasztó nem elég. A módváltás nem hoz létre új jogosultságot. A botokat is futtató emberi sessiont eredete alapján kell besorolni; egy karakter állandó botcímkéje nem elég.

## Integráció és első indulás

Web → Functions → típusos SOAP/SQL-adapter. Az SQL-olvasás Armoryt, listákat és előzményeket ad; minden natív SQL-írást külön kell megtervezni a core gyorsítótáraival, online állapottal és azonosítóival együtt. A webes beállítások, wallet és rendelésnapló saját sémában élnek. Nincs Service Bus, új realmkonnektor-image vagy kötelező Azure-erőforrás.

Első indulás: egyszer használható helyi admin-bootstrap, tartós kulcsok és saját DB → realm és külön SOAP/SQL próbák → helyi médiacsomag → Dummy és szolgáltatásárak → katalógus-előnézet és publikálás. A bootstrap lezárható és nem marad publikus adminregisztráció. A Functions HTTP-only, felhőmentes hostolhatóságát később izolált konténerpróbával kell igazolni. A meglévő szerver-image-eket itt nem építjük vagy telepítjük.

## Még szükséges tervezés

- Belépési bizonyíték: SQL-triggeres eseménynapló vizsgálható, de ember/altbot/autonóm session és SelfBot esetén még igazolni kell.
- Goldváltó, item- és karakterpiac: natív eszközfoglalás, átadás és tartós bizonylat; a nyers adatbázis-írás nem teljes elszámolási protokoll.
- Szakmák és receptek: SQL-es olvasás rendelkezésre áll; a vásárlási végrehajtás nem kész általános SOAP-szolgáltatás.
- Armory: ItemID → displayId → DBC-adat → helyi ikon; a 3D viewerhez külön modell- és textúracsomag. Mentett stat nem jelölhető biztos élő adatként.
- Tartalom, hírek, ranglisták, piac, részletes support és biztonsági képernyők: scope-ban maradnak; ez a kör a wallet–szolgáltatás–admin folyamatot részletezi.

## A prototípus ellenőrzése

Helyi böngészőben ellenőrzött fő állapotok: dummy mennyiséghiba és egyszeri jóváírás; napi jutalom és módváltás; bot és lejárt claim; foglalás/teljesítés/igazolt hiba/bizonytalan eredmény; elégtelen fedezet; célváltással érvénytelen ajánlat; admin mintabelépés, árazás, portvalidáció és kijelentkezés. A második UI-körben öt játékos- és kilenc adminnézet négy szélességen (320, 390, 1024, 1440 px) vízszintes oldalcsúszás nélkül. Ez UI-mintaellenőrzés, nem natív integrációs vagy biztonsági elfogadás.


A karakterkezelés/Unstuck/saját arculat kiterjesztés külön ellenőrzése: érvényes HS-hely és nagyvárosi tartalék, online tiltás, mintacooldown, változatlan wallet; adminindok, szinttartomány, érvénytelenített megerősítés és előtte/utána napló; theme-séma, színkontraszt, előnézet és mintaaktiválás. A három új felület 320, 390, 1024 és 1440 px szélességen nem okozott vízszintes oldalcsúszást.

A negyedik kiterjesztés külön, helyi Chrome-ellenőrzése: játékos és admin FF Prepare/Apply, 60/70/80 és a tiltott 60 Heroic, Druid Cat/Bear; receptkülönbözet, siker utáni újraszámolás, üres előny és átfedő függő csomag tiltása; harmadik főszakma tiltása; Store-mintarendelés, Trade-keresés és letéti folyamatelőnézet; accountösszevonási előnézet; autocomplete billentyűs kiválasztása, találat nélküli és szerkesztés után érvénytelen célállapota; admin FF-job és szakmaárpolicy minta mentése. Nem volt JavaScript-oldalhiba. Az új játékosnézetek és admincélválasztó 320, 390, 1024 és 1440 px szélességen vízszintes oldalcsúszás nélkül jelentek meg. Ez nem igazol valós 1000 karakteres keresést, szakma-előfeltételeket vagy natív teljesítést.

A portálfiók maga a WotLK account; nincs külön webes jelszó vagy szülő portálidentitás. A Fiókok és transzfer képernyő az aktuális accountot, egykarakteres átadást és a karakterekkel együtt a webes adatokat is rendező accountösszevonást mutatja. [Közös accountmodell](ACCOUNT-MODEL.md). A Trade és a fiókműveletek folyamatelőnézetek. A további szabályok és hiányzó natív adapterek a [funkcionális pontosításban](LVLUP-PROFESSIONS-COMMERCE.md) szerepelnek.

A finish review javításainak külön ellenőrzése: a karakterkártyán át és dropdownnal történő célváltás érvényteleníti a régi ajánlatot és beleegyezést; az egykarakteres transzfer helyi karakterválasztója a forrásaccount/realm szerint szűr; az üres találat tiltott; a másik játékos külön WotLK accountként megjelölt meghívási cél; az összevonási előnézet tételes karakterlistát ad. Friss ajánlat továbbra is rendelhető. Nem volt JavaScript-oldalhiba vagy vízszintes oldalcsúszás a négy célméreten.

A közös WotLK/portálaccount-pontosítás külön ellenőrzése: a forrás a belépett TESTACCOUNT; a realmváltás megtartja az accountot és az egyenleget, a második realmen az Aurielle karaktert mutatja; a FastForward Prepare ugyanahhoz az accounthoz tartozik. A transzfer a walletet a forrásnál hagyja, az összevonási előnézet mindhárom mintakaraktert és a webes adatok egyeztetését felsorolja. Az admin WotLK accountot és annak webes kiegészítéseit mutatja, külön adminjoggal. A korábbi ajánlatérvénytelenítési javítás megmaradt. A helyi ellenőrzésben nem volt JavaScript-oldalhiba vagy vízszintes oldalcsúszás a négy célméreten; natív hitelesítést vagy adatátvitelt nem igazol.

A Store/Trade kör ellenőrzése: Store kategória/minőség/forráskeresés, kizárt ICC és táska, lapozás, hibás iLvl-tartomány, célkarakter, aktív szűrőjelzés és meglévő SHARD-mintarendelés; Trade Epic recept/gem és átadható ICC-példány, Rare/kötött Epic kizárása, gold és teljes karakter manifest, realmenkénti üres állapot. Admin díj/lejárat negatív hiba és helyi mentés. A három sablon 320/390/768/1024/1440 px szélességen nem okozott vízszintes oldalcsúszást; nem volt JavaScript-oldalhiba. Ez szintetikus UI-adatok ellenőrzése, nem teljes WotLK-katalógus, natív kereskedés vagy karakterátadás igazolása. Részletes szabályok: [Store és Trade](STORE-TRADE.md).
