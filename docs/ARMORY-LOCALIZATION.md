# Többnyelvű Armory, karakterlap és itemnézet

A közös karakter-/itemfelület külön Dummy és Native adatforrást használ. Natív módban a meglévő WotLK account és valódi SQL-adatok látszanak, botok alapból rejtve; [Armory-adatforrások](ARMORY-DATA.md). Az alábbi p1/A17 és 76 karakteres példák kizárólag a szintetikus Dummy katalógusra vonatkoznak, nem a natív szerver teljes készletére.

## Kipróbálható nézetek

- `/armory`: a két mintarealm összes, jelenleg 76 karaktere, keresés név/guild/race/class alapján, realm/class/frakció szűrés, rendezés, 10/25/50 soros oldalak és lapozó.
- Ranglista ugyanitt: átlagos iLvl, achievementpont vagy Honorable Kills alapján. Ezek szintetikus rangsorolási adatok; nem élő szerverrangsor vagy számított GearScore.
- `/armory/lady/p1`: publikus karakterlap, 19 felszereléshely, üres slotok, billentyűfókusszal és hoverrel megnyíló tooltip, statok, két spec, szakmák és achievement-összesítés.
- `/characters/p1`: belépés után ugyanez a karakterlap a saját karaktermenedzsmentben, a privát mintaadatok mellett. Más account privát adatai nem érhetők el ezen az útvonalon.
- `/items/A17`: külön itemoldal; szintetikus ItemID, tooltip/stat/socket/enchant mezők, forrás és külön megjelenési referencia. A Store terméknevei szintén itemoldalra mutatnak.

A publikus Functions-projekció nem tartalmaz accountazonosítót, goldot, bankot, inventoryt, hitelesítési adatot vagy adminbeállítást. A lista szerveroldalon szűr/rendez/lapoz; a részletes adatot csak a kiválasztott karakterhez tölti a Web.

## Öt nyelv egyszerű JSON-fájlokkal

A `src/RealmPortal.Web/Localization/` könyvtárban magyar (`hu`), angol (`en`), német (`de`), spanyol (`es`) és orosz (`ru`) katalógus található. A magyar az alapnyelv. A nyelvválasztó a publikus, játékos- és adminfelületen is elérhető; a dropdown változásakor automatikus antiforgery-védett POST után sütiben marad meg, és a dokumentum `lang` attribútuma is változik.

Új nyelv PR-ral:

1. Másold az `en.json` fájlt egy új JSON-ba ebben a könyvtárban.
2. Töltsd ki a `code`, `culture`, `name` metaadatokat; például `fr`, `fr-FR`, `Français`.
3. Fordítsd a `text` értékeit. A kulcsokat és a `{0}` jellegű helyőrzőket hagyd meg.
4. Futtasd: `npm run check:locales`, majd `npm run test:ui`.

Nincs nyelvenkénti plugin, adatbázis vagy C#-regisztráció. A Web a JSON-okból fedezi fel a nyelveket. A hiányzó fordítás az angol katalógusra esik vissza; a CI azonos kulcskészletet és helyőrzőket kér a teljes katalógusokhoz. A felület feliratai és az adat-/SOAP-azonosítók külön maradnak.

Fordítási szabály: class-, race-, spec-, spell-, item-, instance-, realm- és egyéb játékbeli tulajdonnevet nem találunk ki fordítással. Magyarul angol WoW-nevek szerepelnek. Más nyelven is az angol név marad, amíg nincs ellenőrzött kliensnyelvi adat. A szakma- és mintaitemnevek is angol adatok. SHARD, FastForward, Unstuck, a template-ek és márkák neve változatlan.

A fordításokat a skeletonhoz írtuk; natív német/spanyol/orosz anyanyelvi ellenőrzés még nincs igazolva. Az admin/Functions diagnosztikai és szintetikus adatleírások egy része forrásszövegre eshet vissza. A fordítási készletek PR-ban javíthatók.

## Tényleges 3D és ikonok helyi médiából

A beépített [wotlk-viewer-core](https://github.com/r-o-b-o-t-o/wotlk-viewer) a Web image-be csomagolt, frameworkfüggetlen renderer. Külön Node- vagy adatbázisszerver nem fut mellette. A browser az ASP.NET Web által kiszolgált, saját helyi médiát olvassa.

- Karakter: race/gender/customization + equipment slot + megjelenési ItemID → `CharacterBuilder` → tényleges M2/BLP render.
- Önálló weapon/helm/shoulder/shield: `ItemBuilder`; a csak testtextúrából álló armor egy karakteren kap előnézetet.
- Ikon: megjelenési ItemID → `Item.dbc` displayId → `ItemDisplayInfo.dbc` InventoryIcon → helyi BLP → böngészőbeli ikon.
- Forgatás, kamera visszaállítása, animáció indítás/szünet, karakteren helmet/cloak kapcsoló és Dance működik. A renderer útvonal-/karakterváltáskor felszabadul.

A szintetikus ItemID és a megjelenési referencia két külön mező: például `A17` / `900017` dummy item megjelenési referenciája `40402`. A dummy statok nem állítják a referenciaként használt natív item valódi tulajdonságait. Ez UI-demó, nem teljes ItemID-katalógus.

A saját kliensből kinyert M2/BLP/DBC fájlok a helyi `media/client/` mappába kerülhetnek. Ez Gitből és Docker build contextből ki van zárva. A Compose ezt csak olvasható volume-ként csatolja. A nyilvános repository és CI nem tartalmaz játékfájlokat. A mintaképek helyett valódi helyi modellekkel is ellenőriztük a nézetet; a nyers kliens és a natív szerver változatlan maradt.

Példa saját 3.3.5a kliens kinyerésére, telepített Node.js-szel, a repository gyökeréből:

```powershell
npx --package @roboto_/wotlk-viewer-server@1.1.2 wotlk-viewer-extract --client "E:/world of warcraft 3.3.5a hd" --out "./media/client" --locale enus
docker compose up --build -d --wait
```

A kliens útvonalát és locale-ját a saját telepítésedhez igazítsd. A kimenet a kliens telepítésétől külön mappa legyen. A megadott parancs nem kér kimenettörlést. A teljes médiakönyvtárnak a kliens patch-sorrendjével kell egyeznie; a 3.3.5a és HD médiát ne keverd különböző profilokból. Új médiacsomag után a Web újraindítása újraindexeli a fájlokat.

Média nélkül a karakterlap, felszerelés, tooltip és itemadatok teljesen böngészhetők. A 3D nézet egyértelmű hiányzó/még töltődő/hibás/WebGL-hiány állapotot mutat; a kategóriaikonok szolgálnak helyi fallbackként. Hiányzó modell nem lesz sikeres natív rendernek jelölve.

## Komponens- és adatfelelősségek

`Armory` birtokolja a lekérdezést; `ArmoryGrid` a sorokat, `ArmoryPager` a lapozást jeleníti meg. `ArmoryCharacterPage` és a saját `Characters` ugyanazt a `CharacterSheet` komponenst használja. Az `EquipmentSlot` / `ItemTooltip` / `ItemIcon` közös itemmegjelenítés, a `ModelPreview` típusos JS interop wrapperen át kapcsolódik a lokálisan bundle-ölt rendererhez.

`LocalMedia` csak a kijelölt csomag indexelt `.dbc/.m2/.skin/.anim/.blp` fájljait szolgálja ki; nem tetszőleges fájlrendszeri útvonalat. A Functions típusos, külön Dummy vagy Native karakter- és itemprojekciót ad; a hiányzó natív adathoz nem gyárt helyettesítő értéket. A két image-es határ megmarad.

Külső MIT-licencek: [wotlk-viewer](licenses/wotlk-viewer-MIT.txt), [three.js](licenses/three-MIT.txt). A bundle saját licencmegjegyzései szintén megmaradnak.
