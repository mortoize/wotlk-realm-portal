# Portálfiók = WotLK account

Felhasználói pontosítás, 2026-12-14. Ez váltja fel a külön webes jelszóra, szülő portálidentitásra és hozzá linkelt játékfiókokra épülő korábbi javaslatot. Terv és helyi UI-minta; hitelesítés vagy accountmódosítás nem készült.

## Azonosság és belépés

Egy WotLK accountnak egy webes kiegészítő profilja van. A portálon ugyanazzal az accountnévvel és jelszóval lép be, amellyel a játékba. A regisztráció WotLK accountot hoz létre; meglévő accountnak nem kell külön portálregisztráció vagy accountlink.

Az auth-adatbázis az accountazonosság és a natív SRP6 hitelesítőadatok forrása. A Functions típusos auth-adaptere végzi a natív formátummal kompatibilis ellenőrzést és a fiókműveleteket. A Web saját, visszavonható munkamenetet/cookie-t ad; ez nem második account. Nem tárol külön webes jelszóhash-t vagy játékjelszót. A regisztráció és jelszócsere a natív név-/jelszókorlátokat is követi; a jelszóhelyreállítás ugyanazt a közös hitelesítőadatot változtatja meg. Az adapter és a visszavonás még megtervezendő és igazolandó, itt nem készül.

Stabil kulcs: `AccountRef = AuthDomainId + AccountId`. A név megjelenítésre szolgál, nem adatbáziskulcs. Az azonos auth-adatbázist használó realmek ugyanahhoz az accounthoz tartoznak; a realmváltó nem vált accountot. Külön authadatbázisok azonos numerikus AccountId-ját nem mossuk össze. Egy családi telepítés alapértéke egy authdomain.

## Webes kiegészítések

`AccountWebProfile`, webes beállítások, wallet/ledger, napi jutalom, rendelések, fizetési intentek és webes adminszerepek az AccountRef-re hivatkoznak. Saját webes sémában tárolhatók anélkül, hogy külön belépési identitást hoznánk létre. A Web → Functions felhasználói kontextusban is ez az account a hiteles alany; a Functions minden karaktertulajdont aktuálisan ellenőriz.

Napi jutalom egyedi kulcsa: `AuthDomainId + AccountId + RewardProgramId + ActivityDay`. Ugyanazon account több karaktere és realmje összesen napi 1 SHARD-ra jogosíthat, igazolt emberi világba lépés után. Ugyanazon ember külön WotLK accountjai külön accountok; személyszintű összevonást nem feltételezünk.

Az admin is WotLK accounttal azonosítja magát. A külön /admin URL, admincookie, adminszerep, realmhatókör és MFA megmarad. Egy normál account a játékosbelépéstől nem kap adminjogot. A webes MFA ugyanahhoz az accounthoz rendelt kiegészítő védelem; a játékbeli TOTP-val való összehangolása külön protokollkérdés, nem külön fiók.

## Karaktertranszfer és accountösszevonás

- Egykarakteres transzfer csak a kiválasztott karakter tulajdonosát változtatja. A forrás SHARD-egyenlege, profilja és napi jutalma a forrásaccounton marad. Saját második accountnál is friss célaccount-igazolás kell; ez nem tartós szülő portálfiókhoz linkelés.
- Másik játékoshoz átadásnál a fogadó is a saját WotLK accountjával fogadja el az egyszer használatos meghívást. A célaccount nem kerül nyilvános keresőbe. A minta külön RECEIVER accountot mutat; valódi meghívás nincs.
- Accountösszevonásnál két WotLK accountból egy kijelölt megmaradó accountba rendezzük a karaktereket és a webes kiegészítéseket. Nem létezik ettől külön portálidentitás-egyesítési szolgáltatás. Mindkét account igazolása, realmenkénti férőhely és tételes konfliktuslista kell.

A megmaradó account hitelesítőadatai érvényesek; jelszó, email, MFA, büntetés és adminjog nem olvad össze automatikusan. Függő fizetés, refund/chargeback, wallet hold, piaci letét és FF Prepare-foglalás blokkol vagy előbb külön egyeztetendő. A lezárt SHARD-történet megmarad; az egyenleg átvezetése naplózott, egyszeri könyvelési művelet, nem nyers balance-felülírás. A rendelések eredeti tulajdonosa és a későbbi jogutód is visszakövethető.

Az összevonás napján a forrás és a cél már felhasznált napi jogosultságát figyelembe vesszük; az összevonás nem ad új napi SHARD-ot, és a régi naplókat sem törli. A már két külön accounton jogszerűen könyvelt múltbeli tételeket nem írjuk át csendben.

A művelet tartós fázisokat és helyreállítható ellenőrzést igényel a natív és webes adatbázis között; nem egyetlen elosztott SQL-tranzakcióként kezeljük. A forrásaccount automatikus törlése nincs. Lezárása, sessionjeinek visszavonása és a megmaradó accounttal új belépés az összevonási policy része; a régi jelszó nem válik automatikusan a célaccount alternatív belépésévé.

## A mostani minta

A játékos bejelentkezett accountja TESTACCOUNT mindkét mintarealmen. A FAMILYTEST egy másik saját WotLK account szemléltető transzfercél, nem ugyanazon portálprofil alá linkelt második identitás. A Store és szakmák mintarendelései az aktuális account walletjéhez tartoznak; a Trade, transzfer és összevonás csak folyamatelőnézet. Az admin Fiókok nézete is egy accountot és annak webes kiegészítéseit mutatja.
