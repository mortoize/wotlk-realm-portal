# Natív adminisztráció és Armory-javítás

A portál neve külön beállítás, Monsteren **Mortoize's WotLK teszt szervere**. Lady Vajs'ir egy realm. A publikus és játékosnézet nem mutat Functions/SQL/SOAP működési bannert; az adminfelület külön `/admin` URL és külön jogosultság marad.

## Karakterkezelés

A szerveroldali autocomplete névre/accountnévre legalább két karakterrel, pontos numerikus GUID-ra egy számjeggyel is keres; legfeljebb 12 találatot ad. Adminban a botkarakter is kezelhető, külön jelöléssel. A publikus Armory listájából, darabszámából, kereséséből, ranglistájából és közvetlen karakterlapjáról a Playerbots `playerbots_account_type` 1/2 típusú accountjai és a konfigurált további botaccountok kimaradnak.

Módosítás előtt pontos realm/karakter, 3–500 karakteres indok és öt percig érvényes, szerveren tárolt előnézet szükséges. Megváltozott karakterverzió új előnézetet kér. A végrehajtás a befagyasztott célból és paraméterekből készül; a megerősítés nem írhatja át a célt vagy a parancsot.

| Művelet | Natív út | Feltétel |
|---|---|---|
| Névváltoztatás, kinézet, faj, frakció | `character rename/customize/changerace/changefaction` | Offline; következő belépéskori jelző |
| Egyszerű GM-szintbeállítás | `character level NAME 1..80` | Nem helyettesíti a FastForward gear/talent profilját |
| Unstuck | `unstuck NAME inn`; homebind nélkül `tele name NAME CITY` | Offline; faj szerinti kezdő nagyváros a tartalék |
| Kick, revive | `kick`, `revive` | A karakter a világban van |
| FastForward Apply | `ff preview`, majd `ff apply` | Jelenlegi karakter; megfelelő kaszt/spec, nincs szintcsökkentés és botcél |
| FastForward Prepare | `ff reserve ACCOUNT --class ...` | Létező account név vagy ID; a következő megfelelő új karakterhez foglalás |

FastForward: 60/70/80, Normal/Heroic/Pre-raid, kaszt szerinti specializációk. 60-on nincs Heroic. Pre-raid célok MC/Karazhan/ICC. A natív modul saját előfeltételei és feldolgozása érvényesülnek. `reserved`, `queued`, `applying`, `relocating` **nem befejezett művelet**; a műveleti napló a natív `ff status --request-id` hívással frissíthető. Az új karakter első világba lépése továbbra a játékban történik.

Minden kérés accounttal együtt egyedi azonosítót és tartós nyugtát kap. Azonos kérés újraküldése ugyanazt az eredményt adja; eltérő tartalom ugyanazzal az ID-val 409. Bizonytalan SOAP-kimenetnél nincs automatikus újravégrehajtás. A FastForward natív request-ID accountonként elkülönített, determinisztikus hash. Az adminművelet ingyenes, nincs SHARD-terhelés. Az általános SOAP-nyugta „Elfogadva a realmen”: a core egyes SQL-mentései aszinkronok. Ez nem azonos a befejezett FastForward-jobbal; a regresszió külön megvárja az adatbázisban látható hatást.

## Beállítások és hatókör

Globális GM szerkesztheti a szolgáltatáskatalógust, egész SHARD-árakat, Store/Trade szabályokat, providerállapotot, napi jutalomszabályt, előkészített realmeket, portálnevet, regisztráció engedélyezését, beépített sablont és supportmegjegyzést. A beállítás mentése verzióellenőrzött; párhuzamos admin módosítása 409-et ad. A realmre szóló GM csak saját realmje karaktereit és műveleteit kezelheti; globális konfigurációt nem menthet. A jogot minden kérés újra ellenőrzi.

A szolgáltatások árazása/engedélyezése előkészítő konfiguráció. A játékos vásárlás, Store/Trade, SHARD-ledger, aktivitási jutalmazás, recept- és szakmaszolgáltatás még nem teljesít natív műveletet. Külső fizetési provider nem aktiválható; a Dummy tesztbeállítása menthető, valódi checkout nincs. A theme-manifest ellenőrizhető/tárolható, tetszőleges külső kódot vagy assetet nem tölt be.

## Privát üzemeltetési konfiguráció

`Native.EnableAdminActions=true`, `StatePath=/data/portal/state.json`, `SecretsKey` = 64 véletlen hex karakter, `PortalTitle`, `AllowedSoapHosts` és `ExcludedArmoryAccounts`. Realmenként `PlayerbotsDatabase`, `SoapHost/SoapPort/SoapUsername/SoapPassword`; a SOAP-jelszó legfeljebb 16 karakter a core formátumához. A Functions SQL accountja a botbesorolási táblán SELECT jogot kap, natív karakter-UPDATE/DELETE jogot nem. Módosítás a saját core SOAP-ján keresztül történik.

Az admin által cserélt kapcsolati jelszó AES-256-GCM titkosítással kerül a privát állapotfájlba. Üres jelszómező megtartja az előző titkot. Bootstrap és napló nem küld jelszót. A kapcsolatpróba kizárólag a mentett konfigurációt használja. Új realm adatbázisának/hálózatának előkészítése üzemeltetési feladat; az admin UI nem provisionál további core-okat.

Monster state: `/data/wotlk/portal/state` owner 10001, mode 0700, csak a Functionsben írható. Az atomikusan cserélt fájl beállításokat, auditot és nyugtákat tárol egyetlen Functions-példányhoz. Több replikára nem alkalmas. A titkosítókulcsot és állapotfájlt együtt, privát mentésben kell megőrizni; elvesztett kulccsal a jelszó nem állítható vissza. Auditból az utolsó 2000, UI-ban az utolsó 100 bejegyzés látszik; 5000 nyugta után archiválás/üzemeltetői beavatkozás kell, nincs csendes idempotencia-vesztés.

## Média és ellenőrzés

A [kliensmédia-exportáló](../tools/client-media/README.md) a saját kliensből, read-only olvasással készít privát csomagot. Monster meglévő Web-kötete használja, nincs harmadik konténer vagy CDN. Kliensadat nincs a repositoryban vagy a publikus image-ekben.

A natív regresszió külön RP tesztaccountot és a core `pdump copy` parancsával másolt, külön karaktert használ. Módosítás csak ezen történik; meglévő játékoskaraktert nem ír. Cleanup előtt a saját teszt FastForward-jobokat megszakítja, a másolatot a core törli, majd a saját ideiglenes accountot takarítja. Az eredeti identitások, GM-jogok, image-ek, konfigurációk és hálózat külön megőrzési ellenőrzést kapnak.
