# Portáladatok · EF Core és MySQL

A Functions külön `PortalDbContext` és EF Core DAL segítségével tárolja a portál saját adatait. Monsteren ez a meglévő MySQL 8.4 szerver külön `realmportal` adatbázisa, saját `realmportal_data` SQL-felhasználóval. A játékadatok továbbra is az AzerothCore adatbázisaiban maradnak; azokhoz a meglévő, szűk jogosultságú natív adapter fér hozzá. A Web egyik adatbázishoz sem kapcsolódik közvetlenül.

A .NET 10-es MySQL-provider a [Microting EF Core MySQL 10.0.13](https://www.nuget.org/packages/Microting.EntityFrameworkCore.MySql/10.0.13), a Pomelo által EF Core 10-hez [jelölt folytatás](https://github.com/PomeloFoundation/Pomelo.EntityFrameworkCore.MySql). MIT licencét a natív csomag tartalmazza.

## Konfiguráció

`PortalData` szakasz a privát Functions JSON-ban, vagy azonos nevű `PortalData__...` környezeti változók:

| Beállítás | Jelentés |
| --- | --- |
| `Provider` | `MySql` alapértelmezés; `Json` kizárólag kifejezett kompatibilitási mód |
| `ConnectionString` | A portál saját SQL-fiókja és külön adatbázisa; titok, nem Git-adat |
| `ServerVersion` | Például `8.4.13`; nincs induláskori szerververzió-találgatás |
| `ApplyMigrations` | Alapból `false`; engedélyezve induláskor alkalmazza az EF migrációkat |
| `LegacyJsonPath` | Opcionális, egyszeri import az üres portáltárba |

A normál `compose.yaml` ugyanezt a `.env.example` `PORTAL_DATA_*` változóin keresztül adja át. Monster overlay: `WOTLK_PORTAL_DATA_PROVIDER`, `WOTLK_PORTAL_DATA_APPLY_MIGRATIONS`; a connection string a privát, csak olvasható Functions-konfigurációban marad. Nincs új SQL-konténer vagy hálózat. A Functions alapértelmezett Dummy módja továbbra is memóriabeli, nyíltan szintetikus demonstráció.

## Séma és migráció

Az aktuális fejlesztési EF-modell 31 portáltáblát használ, az `__EFMigrationsHistory` mellett. A publikált 0.6.0-RC1 még 30 táblát tartalmaz. Alaptáblák: `portal_configuration`, `portal_realms`, `portal_prices`, `portal_services`, `portal_providers`, `portal_secrets`, `portal_receipts`, `portal_audit`, `portal_packages`, `portal_payments`, `portal_wallets`, `portal_ledger`, `portal_payment_events`, `portal_security`, `portal_profiles`, `portal_service_quotes`, `portal_service_orders`, `portal_store_policies`, `portal_store_items`, `portal_store_sets`.

A [Trade](TRADE.md) külön `portal_trade_listings`, `portal_trade_escrows`, `portal_trade_operations` és `portal_trade_policies` táblát kapott; az [addonkatalógus](ADDONS.md) a `portal_addon_catalog` táblában él. A [karaktermigrálás és visszaállítás előkészítése](CHARACTER-LIFECYCLE.md) a `portal_lifecycle_policies`, `portal_migration_requests` és `portal_restore_previews` táblákat használja. Ezek a portál saját adatai; a táblák jelenléte nem engedélyez natív karakter- vagy Trade-műveletet.

A beállítások és nyugták külön EF entitások. A security aggregate titkosított dokumentum a saját táblájában; a lokalizált welcome értékobjektum külön nullable `WelcomeJson` oszlop. Nem egyetlen teljes portálállapot-blob kerül SQL-be. A `PortalPolicies` értékobjektum típusos oszlopokra képeződik.

```sh
dotnet tool restore
dotnet ef migrations script --project src/RealmPortal.Native --context PortalDbContext --output artifacts/portal-schema.sql
```

Az operátor létrehozza a külön adatbázist, majd az átnézett szkriptet abban alkalmazza. A portál futó SQL-identitásának csak SELECT/INSERT/UPDATE/DELETE kell a saját adatbázisára. Monsteren ezt az utat használjuk; natív játékadatbázis-jogot nem kap.

Saját, kizárólag a portál adatbázisára sémajoggal rendelkező telepítésnél `ApplyMigrations=true`, vagy a meglévő Functions-konténerben futtatható karbantartó parancs is használható:

```sh
docker compose exec functions dotnet /home/site/wwwroot/RealmPortal.Functions.dll --migrate-portal
```

A parancs a privát konfigurációt használja; nem ír connection stringet a kimenetre. Hiányzó migráció vagy adatbázishiba esetén nincs automatikus JSON-ra visszaesés. Az EF migrációkat alkalmazás előtt ellenőrizni kell; a [Microsoft leírása](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying) ismerteti a telepítési lehetőségeket.

## Megőrzés és tranzakciók

Az első inicializálás tranzakcióban másolja át a régi beállításokat, titkosított értékeket, eredeti kérésazonosítókat, időpontokat és auditbejegyzéseket. Az import SHA256-ja a konfigurációs sorba kerül. Létező SQL-állapotot újraindításkor nem ír felül az import. A forrásfájl megmarad, Monsteren a kötet csak olvasható.

Minden művelet saját DbContextet használ. Az írások tranzakcióban, a konfigurációs sor zárolásával futnak; a beállításverzió megakadályozza a párhuzamos adminok elvesző módosítását. A nyugták account/kérés párosa egyedi és kis-/nagybetűérzékeny. A korábbi kéréslenyomatok kompatibilisek maradnak az új, nem használt opcionális mezőkkel. Az időpontok UTC tickként tárolódnak, így nincs mikroszekundumos kerekítési veszteség.

A titkok továbbra is AES-256-GCM védelemmel tárolódnak. Az SQL-mentést és a külön privát `Native.SecretsKey` kulcsot együtt kell megőrizni. A régi JSON-providerre visszakapcsolás nem másolja vissza a későbbi SQL-írásokat; mentés/visszaállításkor az aktuális SQL-állapot az irányadó.

A bootstrap legfeljebb 100 auditot/műveletet vetít ki; a külön adminnapló a teljes SQL-történetet kérdezi le 10/25/50 soros szerveroldali lapozással. Az SQL-tárolásban nincs csendes auditcsonkítás vagy 5000 nyugtás keret. A JSON-kompatibilitási mód régi nyugtakerete külön üzemeltetési korlát marad. A payment ledger és a szolgáltatásrendelések tartósak; a natív napi jutalom belépésfeldolgozása és a Trade teljesítése külön későbbi funkció. A Store saját `portal_store_policies`, `portal_store_items` és `portal_store_sets` táblát használ; a `NativeStoreCatalog` migráció az order megjelenített nevét is megőrzi. [Store](STORE.md).

## Valódi MySQL-tesztek

Csak helyi, elkülönített tesztadatbázis:

```powershell
docker compose -f compose.persistence-test.yaml up -d --wait
$env:PORTAL_TEST_MYSQL='Server=127.0.0.1;Port=17831;Database=realmportal_tests;User=realmportal_tests;Password=local-test-only;SslMode=None;AllowPublicKeyRetrieval=True'
dotnet test tests/RealmPortal.Native.Tests -c Release
```

A teszt kifejezetten ellenőrzi a localhost/17831/realmportal_tests célt. Import, titkosítás, újranyitás, párhuzamos mentés, rollback, egyedi nyugta és adatbázishiba vizsgált; az EF InMemory provider nem helyettesíti a MySQL-t. A CI saját ideiglenes MySQL-szolgáltatással futtatja ezt is.

A második migráció (`20261215063031_CharacterPoliciesPayments`) botláthatóságot, provider webhookmetaadatokat, pénznemet és öt payment táblát ad hozzá. Az immutable rendelés és a jóváírási ledger saját, egymástól külön entitás; a pénzügyi tranzakciók nem írják a játék adatbázisát. Részletek: [Payments](PAYMENTS.md).

## Aktuális migrációk

Tizenhat migráció a fejlesztési jelöltben: InitialPortalData; CharacterPoliciesPayments; AccountSecurityAndMail; ConfigurableDailyReward; AccountProfiles; PlayerServiceOrders; WelcomePage; NativeStoreCatalog; ConfigurableStoreRulesAndSets; NativeProfessionServices; StoreSourceFreshness; TradeEscrow; RecommendedAddons; CharacterLifecycle; MigrationEvidenceReview; AccountMovementConsents. Az utolsó `20261220163104_AccountMovementConsents` kizárólag a `portal_account_movements` táblát és indexeit adja hozzá; [accountfolyamatok](ACCOUNT-MOVEMENTS.md). A publikált 0.6.0-RC1 az első tizenöt migrációt tartalmazza. A pontos azonosítók és az EF-modell a `src/RealmPortal.Native/Persistence/Migrations` könyvtárban találhatók.

A `20261220103030_CharacterLifecycle` a három lifecycle táblát, az utolsó `20261220125515_MigrationEvidenceReview` pedig a `portal_migration_evidence` és `portal_migration_claims` táblát adja hozzá. A privát csomagok titkosítva tárolódnak, a forrásfoglalás globálisan egyedi. Egyik migráció sem módosít natív sémát. A portáladatok újranyitását és párhuzamos írásait elkülönített, valódi MySQL-tesztek ellenőrzik. Visszaállításkor a megfelelő image-párt és adatbázisverziót együtt kell értékelni; egy korábbi image kedvéért nem töröljük az új táblákat.


## Profession API1 and source freshness (0.4.0-RC1 candidate)

The existing two portal services support the deployed profession module without native code/image/schema changes. [Native contract, activation and limits](PROFESSION-EXECUTOR-CONTRACT.md). Player boost targets450/450, trainer/all and native specializations; recipes-all requires existing450/450. Online requests apply on next human login. Explicit admin profession policy opt-in is required; upgrades preserve prices and do not silently enable sales. Admin character operations are uncharged.

Apply reviewed portal-only migrations `20261216085231_NativeProfessionServices` and `20261216090642_StoreSourceFreshness` after backing up the own database/keys. They add policy/receipt context, cancellation/worker lease and source-fingerprint fields; no native tables. Normal runtime keeps `PortalData:ApplyMigrations=false`. Existing own-DB CRUD and native world SELECT grants suffice (including `world.updates`); no profession fulfillment SQL writes.

Two bounded workers live inside Functions: native receipt reconciliation (never redispatch) and Store source refresh. Store source fingerprints cover sorted world update names/hashes, Spell/ItemExtendedCost/AreaTable/Map DBC bytes and importer version. After a native data change, an existing indexed catalog becomes nonpurchasable while rebuilt; activation, rules, overrides and set definitions survive. Item and set dispatch recheck source freshness. Initial catalog creation still uses the admin refresh. Missing source access fails closed. Keep matching read-only DBC media mounted; never mount the Docker socket.

Upgrade only the Web and Functions images on the existing stack/network; no third service, Service Bus or worldserver restart is required. Keep database/key volumes and native image locks. Unknown receipts retain holds; no_changes releases without debit; only committed completion debits. Dummy mode remains synthetic.
