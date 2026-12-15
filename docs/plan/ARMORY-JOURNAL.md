# Armory és valódi műveleti napló

Folytatás a meglévő feature ágon. Az újabb pontosítások szerint az indok minden karakterműveletnél opcionális; Race Change üres és rövid indokkal is külön ellenőrzendő. A karakterkereső külön Realm-szűrőt kap.

A core/mod forrás olvasó referencia; a felhasználó által kért statmentés két konfigurációértéke reloadolható, külön privát before/after nyugtával. Nem indítunk worldservert újra.

## Komponensek és adatfolyam

| Komponens | Feladat és állapot |
| --- | --- |
| Armory oldal → ArmoryGrid → ArmoryColumnHeader | Az oldal birtokolja a queryt/adatot/kérést; tartós táblafejléc bocsátja ki a szűrő/rendezés változását. Nincs külön részletes szűrő. |
| CharacterSheet → CharacterStats, CharacterTalents, CharacterProfessions, CharacterAchievements | A lap kapja a típusos nyilvános adatot; a szakaszok saját helyi kijelölést/keresést/lapozást kezelnek. Equipment és valódi média megmarad. |
| AdminOperations → OperationJournal | Típusos, jogosultságellenőrzött, szerveroldalon lapozott MySQL query; frissítés/hiba/üres állapot és kibontott bizonyíték. |
| AdminCharacters → Realm-szűrő, CharacterSearch, NativeCharacterActions | Aktív realm alapérték; váltás törli a célt/quote-ot. Az indok opcionális minden karakterműveletnél. |
| RewardSettings | Támogatott IANA időzónák dropdownban, továbbra is validált backenddel. |

NativeArmoryData a saját read-only DBC-kből olvassa a kanonikus angol spell/talent/achievement metadata-t; a karakterhaladást a natív SQL-ből. SpecMask, activeTalentGroup, tényleges skill maximum és ismert craft spell-ek számítanak. Nincs kitalált stat vagy achievement. Functions az egyetlen SQL/SOAP-hozzáférő; Web HTTP-n kér.

## Direction contract

THESIS: Az Armory böngészése a táblafejléctől a karakter valódi, olvasható fejlődési adataihoz vezet. A napló bizonyítható műveleteket mutat.

OWN-WORLD: Megtartott Dalaran/Icecrown/Chronicle paletta, tipográfia, táblák és 44 px vezérlők; nincs új vizuális világ vagy raster.

STORY: A látogató az oszlopoknál keres/rendez, karaktert nyit, valódi buildet/statot/professiont/achievementet vizsgál. A GM realmre szűr, előnéz és visszaköveti az eredményt.

FIRST VIEWPORT: Armory cím és nézetváltás után közvetlenül a tartós datagridfejléc és a sorok. Karakterazonosság, szakaszválasztó, aktív tartalom. A napló fejlécében hatókör, keresés és frissítés.

FORM: seed: none (pinned), „Armory-ban a data grid-en legyenek a rendezési/szűrési feltételek, más részletes szűrő nem kell.” Operate + Read extension.

FINISH: "unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance"

QUALITY BAR: Betöltés/üres/hiba közben is használható fejlécek; 390/768/1440 px, 200% zoom, hosszú nevek, billentyűzet. Három megtartott sablon és öt katalógus, kanonikus WoW-nevek. Online/offline gombok minden műveletre, indok nélkül és rövid indokkal is; Race Change külön regresszió. Jogosultság és friss cél továbbra kötelező. DESIGN és sidecar byte szerint változatlan.
