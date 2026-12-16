# Natív adminisztráció és Armory-javítás

A portál neve külön beállítás, Monsteren **Mortoize's WotLK teszt szervere**. Lady Vajs'ir egy realm. A publikus és játékosnézet nem mutat Functions/SQL/SOAP működési bannert; az adminfelület külön `/admin` URL és külön jogosultság marad.

## Karakterkezelés

A szerveroldali autocomplete névre/accountnévre legalább két karakterrel, pontos numerikus GUID-ra egy számjeggyel is keres; legfeljebb 12 találatot ad. Adminban a botkarakter is kezelhető, külön jelöléssel. A publikus Armory listájából, darabszámából, kereséséből, ranglistájából és közvetlen karakterlapjáról a Playerbots `playerbots_account_type` 1/2 típusú accountjai és a konfigurált további botaccountok alapértelmezésben kimaradnak. Az Admin → Armory `ShowArmoryBots` beállítása mind az öt publikus útvonalra hat. A név/account keresés case insensitive.

Módosítás előtt pontos realm/karakter és öt percig érvényes, szerveren tárolt előnézet szükséges. Az indok opcionális, legfeljebb 500 karakter; üres és rövid indokkal is végezhető művelet. Megváltozott karakterverzió új előnézetet kér. A végrehajtás a befagyasztott célból és paraméterekből készül; a megerősítés nem írhatja át a célt vagy a parancsot.

| Művelet | Natív út | Feltétel |
|---|---|---|
| Névváltoztatás, kinézet, faj, frakció | `character rename/customize/changerace/changefaction` | Offline; következő belépéskori jelző |
| Egyszerű GM-szintbeállítás | `character level NAME 1..80` | Nem helyettesíti a FastForward gear/talent profilját |
| Unstuck | `unstuck NAME inn`; homebind nélkül `tele name NAME CITY` | Offline; faj szerinti kezdő nagyváros a tartalék. Halott célnál natív revive is fut |
| Kick | `kick` | A karakter a világban van |
| Revive | `revive` | Halott karakter, online vagy offline; nincs már függő feltámasztás |
| FastForward Apply | `ff preview`, majd `ff apply` | Jelenlegi karakter; megfelelő kaszt/spec, nincs szintcsökkentés és botcél |
| FastForward Prepare | `ff reserve ACCOUNT --class ...` | Létező account név vagy ID; a következő megfelelő új karakterhez foglalás |

FastForward: 60/70/80, Normal/Heroic/Pre-raid, kaszt szerinti specializációk. 60-on nincs Heroic. Pre-raid célok MC/Karazhan/ICC. A natív modul saját előfeltételei és feldolgozása érvényesülnek. `reserved`, `queued`, `applying`, `relocating` **nem befejezett művelet**; a műveleti napló a natív `ff status --request-id` hívással frissíthető. Az új karakter első világba lépése továbbra a játékban történik.

Minden kérés accounttal együtt egyedi azonosítót és tartós nyugtát kap. Azonos kérés újraküldése ugyanazt az eredményt adja; eltérő tartalom ugyanazzal az ID-val 409. Bizonytalan SOAP-kimenetnél nincs automatikus újravégrehajtás. A FastForward natív request-ID accountonként elkülönített, determinisztikus hash. Az adminművelet ingyenes, nincs SHARD-terhelés. Az általános SOAP-nyugta „Elfogadva a realmen”: a core egyes SQL-mentései aszinkronok. Ez nem azonos a befejezett FastForward-jobbal; a regresszió külön megvárja az adatbázisban látható hatást.

## Beállítások és hatókör

Globális GM szerkesztheti a szolgáltatáskatalógust, egész SHARD-árakat, Store/Trade szabályokat, providerállapotot, napi jutalomszabályt, előkészített realmeket, portálnevet, regisztráció engedélyezését, beépített sablont és supportmegjegyzést. A beállítás mentése verzióellenőrzött; párhuzamos admin módosítása 409-et ad. A realmre szóló GM csak saját realmje karaktereit és műveleteit kezelheti; globális konfigurációt nem menthet. A jogot minden kérés újra ellenőrzi.

A fizetős játékosszolgáltatások és a [Store](STORE.md) már tartós SHARD-foglalással és ellenőrzött natív teljesítéssel működnek. A realm szerinti Store-katalógust és árazást saját realmjében a GM is kezelheti; globális kategóriaszabályt csak a globális GM menthet. Trade, aktivitási jutalmazás, recept- és szakmaszolgáltatás még nem teljesít natív játékműveletet. A saját MySQL SHARD-wallet és payment ledger működik: Dummy, PayPal és Stripe konfigurálható, saját merchantadatokkal. Részletek: [Payments](PAYMENTS.md). A theme-manifest ellenőrizhető/tárolható, tetszőleges külső kódot vagy assetet nem tölt be.

## Privát üzemeltetési konfiguráció

`Native.EnableAdminActions=true`, `StatePath=/data/portal/state.json`, `SecretsKey` = 64 véletlen hex karakter, `PortalTitle`, `AllowedSoapHosts` és `ExcludedArmoryAccounts`. Realmenként `PlayerbotsDatabase`, `SoapHost/SoapPort/SoapUsername/SoapPassword`; a SOAP-jelszó legfeljebb 16 karakter a core formátumához. A Functions SQL accountja a botbesorolási táblán SELECT jogot kap, natív karakter-UPDATE/DELETE jogot nem. Módosítás a saját core SOAP-ján keresztül történik.

Az admin által cserélt kapcsolati jelszó AES-256-GCM titkosítással kerül a privát állapotfájlba. Üres jelszómező megtartja az előző titkot. Bootstrap és napló nem küld jelszót. A kapcsolatpróba kizárólag a mentett konfigurációt használja. Új realm adatbázisának/hálózatának előkészítése üzemeltetési feladat; az admin UI nem provisionál további core-okat.

Monsteren a saját adatok a meglévő MySQL külön `realmportal` adatbázisában, EF Core-on keresztül tárolódnak. A saját SQL-fiók csak ehhez az adatbázishoz kap SELECT/INSERT/UPDATE/DELETE jogot. A régi `/data/wotlk/portal/state/state.json` egyszeri, SHA256-tal jelölt importforrás; a kötet a Functionsben csak olvasható. A kapcsolat `PortalData` konfiguráció, a `Native.StatePath` a kifejezett JSON-kompatibilitási módhoz maradt. Részletek: [portáladatok és migráció](PORTAL-DATA.md).

Az írások tranzakciósak; megmarad a beállításverzió, az audit sorrendje, az eredeti idempotencia-nyugta és a titkok védelme. Az SQL-mentést és a külön kulcsot együtt kell megőrizni. A külön műveletinapló-végpont a teljes SQL-történetet kérdezi szerveroldali szűréssel és 10/25/50 soros lapozással. Az SQL-tárolásból kikerült a csendes auditcsonkítás és az 5000 nyugtás korlát. A bootstrap korlátozott kivetítése nem a napló adatforrása. Részletek: [műveleti napló](OPERATION-LOG.md).

## További adminszabályok

Menthető a szervernap időzónája és napváltási órája, a kézi claim lejárati módja, a későbbi játékos Unstuck cooldownja, a Store weapon/armor/pet/mount és Trade Epic item/gold/karakter kategóriái, a profession skill célja, secondary profession és discovery recipe szabály. Ezek előkészítő politikák; az admin saját natív karakterakcióit nem teszik fizetőssé és nem aktiválnak új játékos-teljesítést.

Providerenként menthető Sandbox/Live és Client/Merchant ID, a titok üresen megtartható, új értékkel cserélhető vagy kifejezetten törölhető. A titok csak titkosítva kerül SQL-be és nem jön vissza bootstrapban; a globális merchantadatok realmre korlátozott GM-nek sem látszanak. Külső provider engedélyezése továbbra is tiltott, amíg nincs valódi adapter/webhook. A beállítás nem indít checkoutot.

A közös adminbeállítás-oldal explicit útvonalparamétert használ: a menü és a böngésző vissza/előre művelete a teljes formot váltja, újratöltés nélkül. WoW statok, skillek, binding, slotok és nevek kanonikus angol adatok, a HU szószedet-ellenőrzés tiltja visszafordításukat. Külön [Playwright bejárás](PLAYWRIGHT-EXPLORATION.md) vizsgálja a menüket és a tényleges tartalmat.

## Média és ellenőrzés

A [kliensmédia-exportáló](../tools/client-media/README.md) a saját kliensből, read-only olvasással készít privát csomagot. Monster meglévő Web-kötete használja, nincs harmadik konténer vagy CDN. Kliensadat nincs a repositoryban vagy a publikus image-ekben.

A natív regresszió külön RP tesztaccountot és a core `pdump copy` parancsával másolt, külön karaktert használ. Módosítás csak ezen történik; meglévő játékoskaraktert nem ír. Cleanup előtt a saját teszt FastForward-jobokat megszakítja, a másolatot a core törli, majd a saját ideiglenes accountot takarítja. Az eredeti identitások, GM-jogok, image-ek, konfigurációk és hálózat külön megőrzési ellenőrzést kapnak.


## Karakterállapot és profilárak — 2026-12-15

A közös `CharacterActionRules` szabály a gomboknál és a végrehajtás előtti friss céladaton is érvényesül. Az admin kijelölt célja 5 másodpercenként frissül; sikertelen frissítéskor a művelet tiltott. A játékos saját karakterlistája 10 másodpercenként frissül. A backend az online/offline állapot mellett a health/playerFlags és a függő feltámasztás jelzőjét is olvassa.

A játékos saját Unstuckja ingyenes, ellenőrzi a tulajdonost, botbesorolást, offline állapotot, revisiont és adminból állítható cooldown-t. Az ismételt kérés ugyanazt a nyugtát adja. A SOAP teleport után halott célnál `revive` fut; offline esetben az AzerothCore `OfflineResurrect` törli a corpse-ot és beállítja az `AT_LOGIN_RESURRECT` (0x800, a saját core Player.h enumja szerint) jelzőt. A tényleges feltámadás a következő játékbeli belépéskor teljesül. Bizonytalan kimenetnél nincs vak újraküldés; részleges siker külön naplózott állapot.

FastForward: nyolc önálló level/gear ár, Prepare és Apply azonos profilárral; 60/Heroic nincs. A régi egyetlen `ff` beállítás csak kompatibilitási migrációs alap, az új adminfelület a mátrixot szerkeszti. A hiányzó Race Change, Faction Change, Character Transfer és Account Merge ár és szolgáltatáskapcsoló is megjelent; Native játékosoldali teljesítésüket ez nem aktiválja. A korábbi nullaáras éles konfigurációból nem keletkezik önkényes pozitív ár.


## Profession API1 and source freshness (0.4.0-RC1 candidate)

The existing two portal services support the deployed profession module without native code/image/schema changes. [Native contract, activation and limits](PROFESSION-EXECUTOR-CONTRACT.md). Player boost targets450/450, trainer/all and native specializations; recipes-all requires existing450/450. Online requests apply on next human login. Explicit admin profession policy opt-in is required; upgrades preserve prices and do not silently enable sales. Admin character operations are uncharged.

Apply reviewed portal-only migrations `20261216085231_NativeProfessionServices` and `20261216090642_StoreSourceFreshness` after backing up the own database/keys. They add policy/receipt context, cancellation/worker lease and source-fingerprint fields; no native tables. Normal runtime keeps `PortalData:ApplyMigrations=false`. Existing own-DB CRUD and native world SELECT grants suffice (including `world.updates`); no profession fulfillment SQL writes.

Two bounded workers live inside Functions: native receipt reconciliation (never redispatch) and Store source refresh. Store source fingerprints cover sorted world update names/hashes, Spell/ItemExtendedCost/AreaTable/Map DBC bytes and importer version. After a native data change, an existing indexed catalog becomes nonpurchasable while rebuilt; activation, rules, overrides and set definitions survive. Item and set dispatch recheck source freshness. Initial catalog creation still uses the admin refresh. Missing source access fails closed. Keep matching read-only DBC media mounted; never mount the Docker socket.

Upgrade only the Web and Functions images on the existing stack/network; no third service, Service Bus or worldserver restart is required. Keep database/key volumes and native image locks. Unknown receipts retain holds; no_changes releases without debit; only committed completion debits. Dummy mode remains synthetic.
