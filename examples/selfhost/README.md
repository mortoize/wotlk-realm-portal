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
