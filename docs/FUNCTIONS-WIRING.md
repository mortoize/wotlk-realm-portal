# Dummy Functions bekötés

> Történeti, több mérföldkövet megőrző megvalósítási jegyzet. Az aktuális hatókör, konfiguráció és korlátok: [dokumentációs index](README.md), [architektúra](ARCHITECTURE.md), [üzemeltetés](OPERATIONS.md). A korábbi dummy-only állítások az akkori fázisra vonatkoznak.

A Web kizárólag a `HttpPortalBackend` típusos kliensét használja. A `RealmPortal.Dummy` assembly csak a Functions hostban fut; a Web nem hivatkozza és nem publikálja. A `Backend:Mode` értéke `Http`, az `InMemory` mód indítási hiba. A két runtime image és a meglévő Dalaran/öt nyelvű felület megmarad.

| Belső API (`/api/v1`) | Feladat |
| --- | --- |
| `POST /auth/demo-login` | Mintakód és WotLK account ellenőrzése; típusos account-identitás, jelszó/adatbázis nélkül |
| `GET /status` | Aktuális admin realmbeállítások szűk publikus vetülete, dummy mód, forrás és időpont |
| `GET /bootstrap` | Saját karakterek, katalógus, wallet, napi állapot, rendelések; külön adminvetület |
| `GET /armory`, `/armory/{realm}/{id}`, `/items/{id}` | Publikus dummy Armory/itemadatok |
| `GET /characters` | Admin autocomplete |
| `POST /quotes`, `/commands` | Ajánlatok, rendelések, SHARD, szolgáltatások, transzferelőnézet, adminbeállítások és supportmegjegyzés |
| `POST /realms/check` | Admin által küldött realmtervezet formátumellenőrzése, mentés és hálózati próba nélkül |

A health kivételével minden belső végponthoz a Web által hozzáadott service key kell. A jogosultságot igénylő hívások a Web cookie-jából származtatott account-/role-fejlécet is használják. A böngésző nem kapja meg a kulcsot. A bejelentkezési cookie-t és antiforgery-védelmet továbbra a Web kezeli, de sikeres Functions-válasz nélkül nem hoz létre új munkamenetet. Ez mintahitelesítés, nem valódi WotLK SRP6/MFA.

`GET /health`: Web életjel. `GET /health/ready`: Web → Functions kérés; backendhiba esetén 503. A Web Docker healthcheck a readiness végpontot használja. A publikus státusz loading/error/retry állapotokat kezel, statikus sikeradatot nem ad kieséskor. Az admin realmpróba nem menti el a szerkesztett űrlapot. A supportmegjegyzés az adminauditba kerül, kérésazonosító szerint egyszer; a játékosvetületből hiányzik.

A szerverhibák és hibás JSON-válaszok transporthibaként kezeltek. Bizonytalan parancsválasz esetén az eredeti kérésazonosító megmarad az újrapróbáláshoz. Hálózati kivétel részlete a szervernaplóba kerül; a UI fordítható hibaszöveget kap.

Fejlesztői indítás: lásd [README](../README.md). A Functions konténer külön indítható a teszt override-dal, a Web ekkor a loopback 17811 portot használja. Minden dummy üzleti állapot a Functions memóriájában él, újraindításkor elvész. SOAP, SQL, valódi checkout, accountköltöztetés vagy natív szervermódosítás továbbra sincs.
