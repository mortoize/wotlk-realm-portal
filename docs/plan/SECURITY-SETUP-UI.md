# Accountbiztonsági UI-kiterjesztés

Mode: Operate. Code-led; képalkotás nélkül. Meglévő Dalaran/ Icecrown/ Chronicle arculat bővítése, új vizuális világ nélkül.

## Direction contract

THESIS: A párosítás és helyreállítás sorrendjét a feladat állapota vezeti; a felhasználó egyetlen következő lépést végez, az üzemeltető külön URL-en konfigurál.

OWN-WORLD: Az elfogadott Dalaran lila/arany navigáció, meglévő rp tokenek, rendszerbetű, lapos űrlapok, látható fókusz. A biztonsági állapot és az elsődleges művelet a tartalom elején marad. Icecrown és Chronicle ugyanazokat a komponenseket használja.

STORY: A játékos jelszavával párosít, helyi QR-t vagy kézi kulcsot olvas, ellenőrzőkóddal aktivál, majd egyszer látja recovery kódjait. Az admin külön oldalon providert és nyelvi sablont állít, tesztel és eredményt olvas. Az operátor helyi tokennel jut a kapcsolatok, admin, alapbeállítások, levélküldés, összesítés lépésekre.

FIRST VIEWPORT: Oldalcím és állapot után egy munkafelület. Saját biztonságnál jelszó és TOTP-művelet; setupnál owner-kulcs, feloldva bal oldali lépések és jobb oldali aktív űrlap; mailnél provider és annak szükséges mezői. A recovery képernyő saját mentési lépés. Mobilon a navigáció a meglévő szabály szerint átrendeződik, a levélnapló vízszintesen görgethető.

FORM: seed: none (pinned). A felhasználó választása: „Dalaran – lilás-arany szolgáltatási felület”. Ez a meglévő rendszer szűk kiterjesztése.

FINISH: "unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance"

## Komponensek és ellenőrzés

Oldalak: AccountSecurityPage, AccountEmailPage, AdminMailPage, SetupPage. Fókuszált komponensek: TotpEnrollmentPanel, RecoveryCodesPanel, MailSettingsForm, MailOAuthGuide, MailTemplateEditor, MailLog, SetupConnectionsForm, SetupFirstAdminForm, AdminTotpReset. A Web minden adatot IPortalSecurity-n át kap; saját SQL-hozzáférése nincs.

HU/EN/DE/ES/RU; saját account = WotLK account. WoW-nevek és szakkifejezések English. Személyes titok nincs logban vagy képernyőn a szükséges egyszeri párosítási/recovery lépésen kívül. A Dummy minták szintetikusak.

Ellenőrzési cél: 1440/768/390 px, betöltött űrlapok, QR, recovery, hiányzó/hibás owner token, providerváltás és Dummy tesztlevél. A launcher ebben a sessionben nem futott; közvetlen projektkontextust és repository Playwrightot használunk, nincs újrapróbálás. A meglévő DESIGN.md és .impeccable/design.json megőrzendő.
