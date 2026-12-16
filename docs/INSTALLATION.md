# HOWTO: your own WotLK environment

This guide consumes the existing Mortoize AzerothCore/module images and adds RealmPortal's two images. It does not rebuild or patch the native server. Use **A** for a fresh environment and **B** for an existing server. Commands below use Bash/Linux or WSL; the dummy quickstart in the main README also works in PowerShell.

The examples use one realm, MySQL 8.4 and a single Compose network shared by the game and portal. A practical starting host needs enough memory/disk for MySQL, world data and worldserver; bot populations materially increase that requirement. The example initially disables Playerbots activity so the basic connection can be checked first. Client-data download and native database import can take several minutes.

## A. Start a fresh family/test server

### 1. Copy the example and choose image versions

Install Docker Engine/Desktop with Compose v2 and use Linux containers. Clone this repository and work in `examples/selfhost`:

```sh
git clone https://github.com/mortoize/wotlk-realm-portal.git
cd wotlk-realm-portal/examples/selfhost
cp .env.example .env
cp init/001-bootstrap.sql.example init/001-bootstrap.sql
cp sql/003-new-realm.sql.example sql/003-new-realm.sql
```

Use the image manifest from the matching portal Release. The example pins the already published native 2026.12.13-Mortoize-RC1 auth/world/importer/client-data set. Keep a compatible set together; do not combine arbitrary native image versions. Registry authentication, when required by your feed/mirror, is `docker login proget.ovinet.hu` with pull access.

In `.env`, generate different private values for MySQL root, game SQL, portal SQL, native-read SQL and the shared Web/Functions service key. `PORTAL_SECRETS_KEY` must be 64 hex characters. For example, `openssl rand -hex 32` produces a 32-byte hex secret; run it separately for each value. The dedicated `PORTAL_SOAP_PASSWORD` is a **game-account** password and must be 1–16 printable ASCII characters instead. Do not reuse the database passwords for it.

Edit `init/001-bootstrap.sql` to replace every password placeholder. Game/portal/native SQL values must match `.env`; keep the additional `portal_migrator` and `portal_bootstrap` passwords privately for the one-time setup steps. The normal portal identities have no native GM-grant or portal DDL rights. Protect `.env` (`chmod 600 .env` on Linux). Make the init SQL readable only to the MySQL container user (UID 999 in the pinned image): for a Linux bind mount, use `sudo chown 999:999 init/001-bootstrap.sql` and `sudo chmod 600 init/001-bootstrap.sql` after editing. Docker Desktop filesystems need equivalent host access controls; the container must still be able to read the file.

This is the only path where the fresh MySQL initialization script is mounted. MySQL runs it only for a new empty volume. Do not run these bootstrap scripts against an existing game database.

Validate the file without printing resolved secrets:

```sh
docker compose config --quiet
```

`docker compose config` without `--quiet` can contain interpolated credentials. Docker's [config reference](https://docs.docker.com/reference/cli/docker/compose/config/) describes its rendered model and validation options.

### 2. Initialize data and game schemas

```sh
docker compose pull
docker compose up -d --wait mysql
docker compose up -d client-data db-import
docker compose wait client-data db-import
docker compose ps -a
```

Both one-shot services must exit 0. Review their logs if not:

```sh
docker compose logs --tail=100 client-data db-import
```

The native client-data image verifies its pinned dataset and installs into the empty data volume. This supplies DBC/maps/vmaps/mmaps to worldserver; it is not the optional Armory appearance pack. The matching importer creates/updates the native schemas using its own SQL/scripts/modules. Compose uses [completed/healthy dependencies](https://docs.docker.com/reference/compose-file/services/) to order the services.

After import, grant the limited portal identity access to the now-existing game tables. In the new-realm SQL copy, replace `REPLACE_GAME_HOST` with the IP/hostname that players can actually reach. `127.0.0.1` is suitable only when the game client runs on the Docker host. A LAN client needs the server's LAN address; remote clients need the reachable public address/DNS and forwarded game ports.

```sh
docker compose exec -T mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot' < sql/002-native-grants.sql.example
docker compose exec -T mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot' < sql/003-new-realm.sql
docker compose up -d --wait auth world
```

Auth/world binds default to loopback. To allow other machines, intentionally set `AUTH_BIND_IP=0.0.0.0` and `WORLD_BIND_IP=0.0.0.0`, permit TCP 3724 and 8085 in the host firewall/router, and recreate those new-environment services. SQL, SOAP and Functions remain private. The advertised realm world port must match 8085 in this example.

### 3. Create the dedicated SOAP account

Attach to this new world's console:

```sh
docker compose attach world
```

In the world console, use the same private password as `PORTAL_SOAP_PASSWORD`:

```text
account create PORTALSOAP ChangeMe123!
account set gmlevel PORTALSOAP 3 -1
```

Replace `ChangeMe123!` with your own `PORTAL_SOAP_PASSWORD`. Detach using **Ctrl+P, Ctrl+Q**, preserving the server process. `PORTALSOAP` is a technical account excluded from first-human-admin detection; it is not the account players use. The example enables SOAP on private port 7878 only.

### 4. Migrate the separate portal database

Use the limited-lifetime migration identity created for `realmportal`, rather than giving the normal `portal_data` runtime user DDL. Keep the entered password private:

```sh
read -rs -p 'Portal migrator password: ' MIGRATOR_PASSWORD; echo
docker compose run --rm --no-deps --entrypoint dotnet \
  -e "PortalData__ConnectionString=Server=mysql;Port=3306;Database=realmportal;User=portal_migrator;Password=$MIGRATOR_PASSWORD;SslMode=None;AllowPublicKeyRetrieval=True" \
  functions /home/site/wwwroot/RealmPortal.Functions.dll --migrate-portal
unset MIGRATOR_PASSWORD
docker compose up -d --wait functions web
```

This is a one-off use of the same Functions image, not a third permanent portal service. It applies only portal EF migrations. The current schema has nine migrations and 21 tables including EF history. Runtime `ApplyMigrations=false` remains unchanged.

### 5. Complete protected setup and the first human admin

```sh
docker compose exec functions dotnet RealmPortal.Functions.dll --setup-token
```

Open **http://localhost:17810/setup** locally and enter the private owner token. Over a remote connection use an SSH tunnel or the HTTPS proxy below; do not expose the installer token publicly. Set the public portal URL, server title, timezone and appearance. Existing SQL/realm values supplied by Compose are authoritative.

If no human global GM exists, the wizard creates one with confirmed TOTP using the temporary `portal_bootstrap` SQL identity:

```text
Server=mysql;Port=3306;Database=acore_auth;User=portal_bootstrap;Password=YOUR_PRIVATE_BOOTSTRAP_PASSWORD;SslMode=None;AllowPublicKeyRetrieval=True
```

The bootstrap connection is used only for the explicit first-admin transaction and is not saved. If a human global GM already exists, prove that account instead. Database errors are not interpreted as “no admin.” Save the recovery TXT export and finish setup. The owner token is no longer usable once setup closes. Remove/restrict the temporary bootstrap identity through your normal SQL administration afterward.

Sign in at **/admin/login** with that same WotLK account and TOTP. Under **Appearance / Arculat**, set the welcome message(s), client version and public game realmlist host to match the reachable game address. Configure mail and payment credentials only when needed; neither is required to show the welcome page or use Armory. See [security/mail setup](SECURITY-SETUP.md).

### 6. Configure HTTPS and DNS

Keep Web bound to `127.0.0.1:17810` and put your existing host proxy in front. DNS for `portal.example.com` points to this host; use a valid certificate and proxy WebSocket upgrades for Blazor. A minimal nginx location is:

```nginx
location / {
    proxy_pass http://127.0.0.1:17810;
    proxy_http_version 1.1;
    proxy_set_header Host $host;
    proxy_set_header X-Forwarded-Proto $scheme;
    proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
    proxy_set_header Upgrade $http_upgrade;
    proxy_set_header Connection "upgrade";
    proxy_read_timeout 3600s;
}
```

Configure `PUBLIC_BASE_URL=https://portal.example.com`, `SECURE_COOKIES=true` and `TRUSTED_PROXY_IP` with the actual proxy address seen by Web (often the Docker bridge gateway for a host proxy). Recreate **only** `functions web` after those portal settings change. Do not trust arbitrary forwarded headers. OAuth callbacks must exactly match `https://portal.example.com/mail/oauth/callback`.

### 7. Connect a WotLK client

Use WotLK 3.3.5a build 12340, or the compatible client profile required by your native image. Close the game, edit `Data/<locale>/realmlist.wtf` (for example enUS/enGB), and set:

```text
set realmlist wow.example.com
```

Replace the hostname with your reachable auth host; use the hostname/IP only for the standard auth port3724. Start `WoW.exe` and sign in with the WotLK account name/password used on the portal. Enter the authenticator code when the client requests it. The welcome page shows the same configurable steps and a copyable line.

After one real character login/logout, saved Stats can appear. The example enables `PlayerSave.Stats.MinLevel=1` and saving beyond logout-only mode. This does not backfill characters that have not been saved since enabling it.

## B. Add only the portal to an existing stack

Do not use the fresh bootstrap/client-data/import steps above. Keep the existing game's images, database schemas, TOTP key, service names, config, network and start order. The generic [portal overlay](../examples/selfhost/compose.portal.yaml) defines only `portal-functions` and `portal-web` and attaches to an existing external network.

1. Copy the overlay and `portal.images.env.example` into the existing stack directory; copy the latter to the private `portal.images.env`. Set `WOTLK_NETWORK` to the **exact existing** network name, the portal image digests, `WOTLK_CLIENT_DATA_ROOT` to existing matching data, and the original Compose project name.
2. Create the separate portal DB/runtime/migration identity and limited native account rights with [the reviewed SQL example](../deploy/sql/portal-security-grants.example.sql), adjusted to actual database names. This is a manual operator action, not an automatic import/reset.
3. Copy the two private JSON templates into `portal-secrets/`, replace placeholders, and use actual SQL/SOAP/container names. Set the existing TOTP master secret if your core uses one; do not rotate it here. Protect Functions JSON for UID 10001 and Web JSON for UID 1654; bind mounts are read-only and refuse missing host files.
4. Preserve/create the portal key/security volumes, perform only portal EF migration, and validate the combined Compose model quietly.

```sh
docker compose --project-name YOUR_EXISTING_PROJECT --env-file .env --env-file portal.images.env \
  -f YOUR_EXISTING_COMPOSE.yaml -f compose.portal.yaml config --quiet
docker compose --project-name YOUR_EXISTING_PROJECT --env-file .env --env-file portal.images.env \
  -f YOUR_EXISTING_COMPOSE.yaml -f compose.portal.yaml pull portal-functions portal-web
docker compose --project-name YOUR_EXISTING_PROJECT --env-file .env --env-file portal.images.env \
  -f YOUR_EXISTING_COMPOSE.yaml -f compose.portal.yaml up -d --no-deps --wait portal-functions portal-web
```

The example overlay does not create another game network. A native SOAP bind change, if necessary, belongs to that server's own maintenance window; replacing the portal itself requires no world/auth/SQL restart. Complete `/setup` or sign in with the existing human GM. [Monster's concrete overlay](../deploy/monster/README.md) demonstrates targeted replacement but its private paths/IPs are not generic defaults.

## URL and port map

| Address | Purpose |
| --- | --- |
| http://localhost:17810/ | Local welcome/portal |
| http://localhost:17810/setup | Protected local first setup |
| https://portal.example.com/login | Public player sign-in after HTTPS setup |
| https://portal.example.com/admin/login | Separate admin sign-in |
| https://portal.example.com/armory | Public character grid/ranking |
| https://portal.example.com/status | Realm status |
| /account/profile, /account/security | Signed-in profile/security |
| /characters, /shop, /store, /orders, /wallet | Signed-in player functions |
| /admin/appearance, /admin/characters, /admin/operations | Authorized GM administration |
| auth:3724 / world:8085 | Example private game services; publish deliberately for clients |
| functions:8080/api/v1, mysql:3306, world:7878 | Private API/SQL/SOAP; not public URLs |

## Check the result

Check `/health/ready`, sign-in/GM scope, the active realm, a human character and its Armory sheet. Verify the welcome realmlist against an actual client connection. Keep backups before updates; [operations](OPERATIONS.md) explains migration, image rollback and preserved keys. Bot activity can be enabled in the native configuration later (`Playerbots.Enabled` and autologin settings); portal module-access sales require the matching native capability to be enabled/ready.

The example is checked for Compose/configuration correctness and uses pinned native images already validated in their separate project. This portal change does not claim to have newly play-tested a fresh full game stack. Portal tests use isolated SQL and native-shaped HTTP fixtures; no real service purchase or mail is generated by those tests.

## Configure the optional Store

After native setup, follow [Store](STORE.md) for matching DBC files, scoped SQL read permissions, the portal migration, catalog import/review and explicit price/activation settings. Do not enable a guessed catalog or grant native write access for item delivery.


## Profession API1 and source freshness (0.4.0-RC1 candidate)

The existing two portal services support the deployed profession module without native code/image/schema changes. [Native contract, activation and limits](PROFESSION-EXECUTOR-CONTRACT.md). Player boost targets450/450, trainer/all and native specializations; recipes-all requires existing450/450. Online requests apply on next human login. Explicit admin profession policy opt-in is required; upgrades preserve prices and do not silently enable sales. Admin character operations are uncharged.

Apply reviewed portal-only migrations `20261216085231_NativeProfessionServices` and `20261216090642_StoreSourceFreshness` after backing up the own database/keys. They add policy/receipt context, cancellation/worker lease and source-fingerprint fields; no native tables. Normal runtime keeps `PortalData:ApplyMigrations=false`. Existing own-DB CRUD and native world SELECT grants suffice (including `world.updates`); no profession fulfillment SQL writes.

Two bounded workers live inside Functions: native receipt reconciliation (never redispatch) and Store source refresh. Store source fingerprints cover sorted world update names/hashes, Spell/ItemExtendedCost/AreaTable/Map DBC bytes and importer version. After a native data change, an existing indexed catalog becomes nonpurchasable while rebuilt; activation, rules, overrides and set definitions survive. Item and set dispatch recheck source freshness. Initial catalog creation still uses the admin refresh. Missing source access fails closed. Keep matching read-only DBC media mounted; never mount the Docker socket.

Upgrade only the Web and Functions images on the existing stack/network; no third service, Service Bus or worldserver restart is required. Keep database/key volumes and native image locks. Unknown receipts retain holds; no_changes releases without debit; only committed completion debits. Dummy mode remains synthetic.
