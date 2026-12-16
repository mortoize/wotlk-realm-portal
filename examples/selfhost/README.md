# Self-host examples

Start with the [complete HOWTO](../../docs/INSTALLATION.md). These files are templates, not a command to alter an existing server.

- `compose.yaml` + `.env.example`: a **new**, single-realm family/test environment. One default Compose network serves MySQL, existing native images and the two portal services. Auth/world game ports default to loopback; Web is loopback-only for a host HTTPS proxy. Functions/SQL/SOAP are not host-published.
- `init/001-bootstrap.sql.example`: new MySQL databases and separate identities; copy/edit privately before the first MySQL start.
- `sql/002-native-grants.sql.example`: limited portal access after game tables exist.
- `sql/003-new-realm.sql.example`: the new realm's reachable game address/port.
- `compose.portal.yaml`: add only `portal-functions`/`portal-web` to an **existing** stack and exact existing network. It does not create a new game network.
- `secrets/*.json.example`: mount-only configuration for the existing-stack path. Replace every placeholder, use actual container hostnames/database names, and protect the private copies for UID 10001/1654.

Native image pins are the matching 2026.12.13-Mortoize-RC1 set. Their source is separately maintained in [Mortoize's AzerothCore fork](https://github.com/mortoize/azerothcore-wotlk/tree/627ae8595ca9d72ba6113e699161c976e2e506af). Portal images are the matching versioned release; use its image manifest for immutable digests. Native image/data initialization is not a portal build.

The published native `client-data` image installs and verifies its pinned dataset into an empty volume; it refuses to overwrite a populated unrelated directory. This is worldserver/DBC data, not an Armory M2/BLP media pack. Supply the optional Armory media separately with [tools/client-media](../../tools/client-media/README.md).

Validation covers Compose rendering, source/configuration contracts and the two real portal images; this example is not a claim that a brand-new native game stack was play-tested in this portal change. Never apply the new-environment bootstrap SQL to existing Monster databases. Existing-stack updates use only the two portal service names with `--no-deps`.


## Profession API1 and source freshness (0.4.0-RC1 candidate)

The existing two portal services support the deployed profession module without native code/image/schema changes. [Native contract, activation and limits](../../docs/PROFESSION-EXECUTOR-CONTRACT.md). Player boost targets450/450, trainer/all and native specializations; recipes-all requires existing450/450. Online requests apply on next human login. Explicit admin profession policy opt-in is required; upgrades preserve prices and do not silently enable sales. Admin character operations are uncharged.

Apply reviewed portal-only migrations `20261216085231_NativeProfessionServices` and `20261216090642_StoreSourceFreshness` after backing up the own database/keys. They add policy/receipt context, cancellation/worker lease and source-fingerprint fields; no native tables. Normal runtime keeps `PortalData:ApplyMigrations=false`. Existing own-DB CRUD and native world SELECT grants suffice (including `world.updates`); no profession fulfillment SQL writes.

Two bounded workers live inside Functions: native receipt reconciliation (never redispatch) and Store source refresh. Store source fingerprints cover sorted world update names/hashes, Spell/ItemExtendedCost/AreaTable/Map DBC bytes and importer version. After a native data change, an existing indexed catalog becomes nonpurchasable while rebuilt; activation, rules, overrides and set definitions survive. Item and set dispatch recheck source freshness. Initial catalog creation still uses the admin refresh. Missing source access fails closed. Keep matching read-only DBC media mounted; never mount the Docker socket.

Upgrade only the Web and Functions images on the existing stack/network; no third service, Service Bus or worldserver restart is required. Keep database/key volumes and native image locks. Unknown receipts retain holds; no_changes releases without debit; only committed completion debits. Dummy mode remains synthetic.
