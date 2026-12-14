# Karakterkezelés, Unstuck és saját sablonok

Állapot: tervezés, 2026-12-14. A prototípus helyi minta, a natív szerver és adatbázis változatlan.

## Admin karakterkezelés

Külön menüpont: `/admin/characters`. Lista realmmel, GUID-dal, névvel, játékfiókkal, fajjal, kaszttal, szinttel, guilddel és online/mentett állapottal. Ember, saját altbot, autonóm bot és ismeretlen eredet külön szűrhető; nem egyetlen botflagből következtetünk az emberi használatra.

A részletes karakterlap összefogja a felszerelést, inventory/bank olvasást, profession/talent adatokat, helyet és homebindet, következő belépéskori jelzőket, FF-feladatokat, kapcsolt rendeléseket és adminelőzményeket. Mentett és élő adat nem keverhető jelölés nélkül.

| Műveletcsoport | Tervezett kezelés |
| --- | --- |
| Helyreállítás | Unstuck, ellenőrzött célhelyre teleportálás, revive, indokolt kijelentkeztetés |
| Karakterváltoztatás | Névválasztási/kinézet-/faj-/frakciójelző, szint és támogatott FF-előkészítés |
| Eszközök és állapot | Típusos item-/pénzküldés, elérhető resetműveletek; végrehajtási előfeltételekkel |
| Életciklus | Törölt karakter keresése/helyreállítása, ellenőrzött játékfiók-váltás; a végleges törlés külön tulajdonosi jogosultság és név szerinti megerősítés |

Folyamat: célazonosítás → friss előfeltételek → műveleti előnézet és indok → megerősítés → végrehajtás → előtte/utána adat és bizonyíték. Cél- vagy paramétermódosítás érvényteleníti az előnézetet. Adminművelethez nem tervezünk kényszerű játékosbolti vásárlást. A botok saját műveletei a Playerbots admin útját használják.

## Játékos Unstuck

A Karaktereim oldalon az **Unstuck · ingyenes** művelet jelenik meg. A szerveroldal minden kéréskor ellenőrzi a bejelentkezett WotLK account (AuthDomainId + AccountId) aktuális karaktertulajdonát; nem a kliens által küldött név az autorizáció.

1. Érvényes, elérhető és nem instanced homebind: ez a cél.
2. Hiányzó vagy használhatatlan homebind: realmhez konfigurált, faj/aktuális frakció szerinti kezdő nagyváros.
3. Hiányzó fajleképezés: konfigurált frakció-alapváros.
4. Ha nincs ellenőrzött cél: a művelet nem hajtható végre; admin/support segítség kell. Nem találunk ki koordinátát.

A homebind a `character_homebind` rekord, nem a Hearthstone tárgy birtoklása. A tárgy hiánya vagy cooldownja önmagában nem érvényteleníti a kötést. A fallback nem írja át a HS-kötést. Az Unstuck nem támaszt fel, nem nulláz HS-cooldownt és nem számol fel SHARD-ot. A játékos nem kap szabad teleportcél-választót.

| Faj | Kiinduló nagyvárosi leképezés |
| --- | --- |
| Human | Stormwind |
| Dwarf, Gnome | Ironforge |
| Night Elf | Darnassus |
| Draenei | Exodar |
| Orc, Troll | Orgrimmar |
| Tauren | Thunder Bluff |
| Undead | Undercity |
| Blood Elf | Silvermoon |

Ezek javasolt realmbeállítások, nem rögzített teleportkoordináták. A tényleges `game_tele` cél az adott realm ellenőrzött, biztonságos érkezési pontja. A kaszt speciális kezdőzónája nem azonos a faj nagyvárosával; Death Knightnál sem automatikusan `startzone` a fallback. Egyedi faj/frakció esetén külön profil kell.

**Első változatra javaslat:** offline karakter, 30 perces konfigurálható karakter-cooldown. Az online, folyamatban lévő teleport, piaci átadás/zárolás és más ütköző művelet kezelése a végrehajtó feladata. Automatikus kick nem része a játékos Unstucknak. Az ismételt kérés ugyanazt a RecoveryRequest eredményt adja; cooldown csak igazolt siker után indul. Bizonytalan eredmény külön állapot, nem vak ismétlés.

Az offline állapot előzetes SQL-lekérdezése nem zárja ki a közben történő belépést. Offline-only végrehajtás, tulajdonosverzió, célhelyverzió és karakterzárolás kikényszeríthetőségét az adapterben igazolni kell. Hiányzó natív őrfeltétel külön interfészkövetelmény, nem itt megvalósított core-módosítás. Amíg ez nem igazolt, a web az adott capabilityt nem jelölheti késznek.

### A jelenlegi core pontos határa

A `cs_misc.cpp` `HandleUnstuckCommand` offline célpontnál a homebind rekordból ment pozíciót. Hiányzó rekordnál is visszatérhet true értékkel, mozgatás nélkül; az offline ág nem használja a `startzone` paramétert nagyvárosi fallbackként. Online ágban a harcot és repülést ellenőrzi. A `teleport name` támogat `game_tele` célt és `$home` célt, de nem adja önmagában a webes offline-only/tulajdonosi/kérésazonosítós szerződést.

Forrás: [Unstuck handler](https://github.com/mortoize/azerothcore-wotlk/blob/627ae8595ca9d72ba6113e699161c976e2e506af/src/server/scripts/Commands/cs_misc.cpp#L1340), [teleport handler](https://github.com/mortoize/azerothcore-wotlk/blob/627ae8595ca9d72ba6113e699161c976e2e506af/src/server/scripts/Commands/cs_tele.cpp#L163). A sikeres SOAP-válasz önmagában nem végrehajtási bizonyíték.

## Saját megjelenés illesztése

Az alapterv már RCL-alapú, csomagolható sablonnal számolt. A következő két bővítési mód külön fogalom marad:

| Típus | Tartalom | Telepítés |
| --- | --- | --- |
| Theme, arculati csomag | Meglévő template, színek, tipográfiai tokenek, helyi CSS, képek, logó, betűk | Verziózott helyi mappa/csomag, csak olvasható template-volume; felderítés, ellenőrzés, előnézet és adminaktiválás. Új Web-build nélkül |
| Template, teljes saját sablon | Saját layout, navigáció, oldalkompozíció és Razor-komponensek | Saját Razor Class Library, a Web buildjének függősége; a kész csomagot tartalmazó Web image. A Functions image változatlan |

Egy csomag helyi telepítéssel is használható, registry vagy külső sablonbolt nélkül. A runtime arculati csomag nem fordít és nem futtat feltöltött Razor/C#-ot. Új teljes template kódja a Web kiadási/buildfolyamatán keresztül kerül be. A Razor Class Library és a csomagolt statikus assetek platformalapja: [Microsoft dokumentáció](https://learn.microsoft.com/en-us/aspnet/core/blazor/components/class-libraries?view=aspnetcore-10.0).

### Manifest és csomagszerkezet

```json
{
  "schemaVersion": 1,
  "kind": "theme",
  "id": "family-dalaran",
  "displayName": "Családi Dalaran",
  "version": "1.0.0",
  "uiContract": "1",
  "extends": "dalaran",
  "tokens": { "primary": "#654586", "onPrimary": "#ffffff" },
  "assets": { "styles": ["styles/portal.css"], "logo": "images/logo.webp" },
  "locales": ["hu", "en"]
}
```

`manifest.json`, `styles/`, `images/`, `fonts/` és a szükséges licencadatok alkotják az arculati csomagot. Az assethivatkozások a csomagon belüli relatív, ellenőrzött útvonalak. Az id + verzió + tartalmi hash azonosítja a telepített példányt; meglévő verzió nem cserélődik ki csendben. Teljes Template manifestje ezenfelül a csomagolt komponensregisztrációt és támogatott felületeket nevezi meg, nem tetszőleges runtime típusnevet tölt be.

A típusos UI-szerződés lefedi a publikus/player layoutot, navigációt, karakterlapot, Unstuck panelt, szolgáltatáskatalógust és ajánlatot, pénztárcát, napi jutalmat, rendelési állapotot, valamint a loading/error/empty/permission állapotokat. A komponensek nézetmodellt és engedélyezett callbackeket kapnak; nem a sablon dönti el a jogosultságot, az árat, a célkoordinátát vagy a SHARD-könyvelést. Hiányzó opcionális blokk közös komponensre esik vissza; hiányzó kötelező blokk megakadályozza az aktiválást.

Az admin `/admin/appearance` felülete listáz, verziót és kompatibilitást mutat, csomagot újra felderít, védett előnézetet ad, realm-alapértelmezést állít és visszaállítja az előző verziót. Az előnézet csak az admin saját sessionjét érinti; az aktiválás külön művelet. Felhasználói választás csak az admin által engedélyezett sablonok között történhet. Az admin layout független marad, így hibás játékossablon mellett is helyreállítható.

Sablonváltáskor megmarad a célkarakter, rendelés, wallet, napi jogosultság és az érvényes ajánlat. Az üzleti állapotot nem a vizuális komponensek birtokolják. Hibás vagy inkompatibilis csomag esetén Dalaran és a közös funkcionális komponensek adják a tartalékot.

## A mostani UI-minta határa

A játékosoldalon Unstuck-célhely és ingyenes megerősítés látható; az adminban mintakarakterek állapota és belépési jelzője módosítható, indokkal/előnézettel. Az Arculat alatt egy szerkeszthető theme-manifest, színkontraszt-ellenőrzés, műveletszín-előnézet és mintaaktiválás szerepel. Ez nem valós csomagtelepítés, teljes template-loader vagy natív karakterkezelés.
