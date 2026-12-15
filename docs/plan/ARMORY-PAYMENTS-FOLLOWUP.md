# Karakterműveletek, árazás, payment és Armory folytatás

A meglévő feature folytatása; a két portálszolgáltatás határán belül. A core és modulok csak olvasó forrásreferenciák.

## Közös szabályok

A karakter online/offline/dead állapotát közös típusos szabály ellenőrzi UI-ban és backendben, végrehajtás előtt friss céladattal. A kiválasztott admincél periodikusan frissül, indok/draft megőrzésével; megváltozott cél érvényteleníti az előnézetet. Unstuck offline teleportot és szükség esetén natív revive-ot végez; a core feltámasztási jelzője a következő belépéskor teljesül.

## Árazás

Nyolc támogatott FastForward szint/gear kombináció külön egész SHARD-ára; a60/Heroic kombináció nem támogatott. A már kiadott quote megőrzi az árat. Race Change, Faction Change, Character Transfer és Account Merge is önálló, egyelőre nem teljesítő szolgáltatásár. Ingyenes Unstuck nem lesz fizetős.

## Payment első kör

Dummy, kötelező PayPal és Stripe szerveroldali adapter. A pénznem adminbeállítás (EUR/HUF/USD); a SHARD-csomagok és áraik szerveroldali, befagyasztott rendelésadatok. Valódi ár/provider nincs automatikusan aktiválva. A checkout visszatérés önmagában nem jóváírás; hiteles provider-válasz vagy ellenőrzött webhook kell. Saját MySQL payment journal +egyedi credit ledger tranzakció. A secret/webhooksecret titkosítva, üres mező megtart, explicit clear töröl. Két konténer, nincs queue-szolgáltatás. Merchant kulcs nélkül csak adapter/SQL/Dummy és hibafolyamat bizonyítható.

## UI komponensek és adatfolyam

Armory page owns query/load/cancellation; ArmoryFilters owns compact search/realm and optional advanced filters, emits typed query. ArmoryGrid retains sortable semantic paged datagrid and compact mobile columns; ArmoryPager owns page actions. CharacterSheet keeps real equipment/model and clearly separated overview/stats/talents/professions/achievements; model sits in compact equipment layout. A public bot marker appears only when enabled. Admin ArmoryPolicySettings owns bot visibility. PriceSettings delegates level/gear matrix to FastForwardPriceEditor. PaymentSettings owns provider credential metadata and PaymentCatalogEditor owns currency/packages; NativeWallet owns player checkout/pending/ledger display. Data flows through explicit parameters and EventCallback; Functions alone accesses native/portal SQL and payment SDKs.

Operate extension of current approved templates: preserve world/tokens/DESIGN; change hierarchy/filter density/detail grouping, no new imagery. All five UI catalogs follow canonical English game terminology.

FIRST VIEWPORT: Armory cím, név/guild kereső, realm és karakter/ranglista váltás, az eredménylista eleje. A sort metric látható, direction/page size és class/faction/level a lenyitható részben. A karakterlap azonosítója és Equipment/Stats/Talents/Professions/Achievements kapcsolói az első képernyőn vannak; a 3D vezérlők külön lenyithatók. QUALITY BAR: 320/390/768/1440 px, 44 px célok, nincs dokumentumoverflow, valódi 3D/item nézet; loading/error/empty/disabled és öt nyelv. Pinned incumbent system, no replacement world or new raster.
