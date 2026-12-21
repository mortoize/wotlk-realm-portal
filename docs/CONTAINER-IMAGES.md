# Container image reference

RealmPortal ships two Linux/amd64 images. They are self-hosted runtimes, not Azure resources.

| Image suffix | Role | Work directory | Runtime UID:GID | Internal port |
| --- | --- | --- | --- | --- |
| ac-wotlk-portal-web | Blazor UI, cookies, typed HTTP client | /app |1654:1654 |8080 |
| ac-wotlk-portal-functions | Private Functions HTTP API, SQL/SOAP, EF persistence, mail worker | /home/site/wwwroot |10001:10001 |8080 |

Published names are under `proget.ovinet.hu/eu-ronique-docker/acore/`. Use the version tag or immutable digest in the matching GitHub Release image manifest. The registry may require authentication for a private mirror/feed; run `docker login <registry>` with pull-only access when applicable. Do not copy a registry credential into application configuration.

## Documentation inside each image

The directory `/usr/share/doc/realmportal` contains:

- `IMAGE.md`: image-specific startup, environment, paths and diagnostics.
- `README.md`, `README.hu.md`, `CHANGELOG.md`, `LICENSE`, `SUPPORT.md`, `SECURITY.md`, `CONTRIBUTING.md`, `VERSION`, `THIRD-PARTY-NOTICES.md`.
- `docs/`: the operator/developer/feature reference, including installation and configuration.
- `examples/` and `deploy/`: public templates only; runtime `.env`, private JSON/SQL and data directories are excluded by `.dockerignore`. The media exporter README/license are included under `tools/client-media/`; run exporter commands from a source checkout on the operator's host.

```sh
docker run --rm --entrypoint cat "$PORTAL_WEB_IMAGE" /usr/share/doc/realmportal/IMAGE.md
docker run --rm --entrypoint cat "$PORTAL_FUNCTIONS_IMAGE" /usr/share/doc/realmportal/docs/CONFIGURATION.md
docker image inspect "$PORTAL_WEB_IMAGE" --format '{{json .Config.Labels}}'
```

OCI labels record `source`, `revision`, `version`, `title`, `description`, `authors`, `licenses` and `documentation`. Versioned release images must identify the verified source commit and product VERSION. No SQL passwords, provider secrets, game media or deployment backups belong in image layers.

## Runtime contract

Web's entrypoint is `dotnet RealmPortal.Web.dll`. Functions uses the Microsoft isolated Functions host entrypoint; its worker is not an ordinary Web app. Replacing the Functions entrypoint for maintenance is intentional:

```sh
docker compose exec functions dotnet RealmPortal.Functions.dll --setup-token
docker compose exec functions dotnet RealmPortal.Functions.dll --migrate-portal
```

The authoritative [migration inventory](PORTAL-DATA.md#aktuális-migrációk) lists sixteen own-schema migrations and thirty-one portal tables plus EF history for 0.6.0-RC2. Store requires matching `Map.dbc` and its other DBC sources, and a source refresh on upgrade from the initial catalog. Read [Store](STORE.md) before resuming an existing active offer. Sets/rules live in the portal database; no native image rebuild is needed.

Those maintenance commands use that container's configuration and privileges. See [installation](INSTALLATION.md) for a separate migration identity; the normal portal SQL user need not have DDL rights. `--recover-admin ACCOUNT` is the documented local operator recovery command and resets that account's TOTP; use it only as described in [security setup](SECURITY-SETUP.md).

Web healthcheck invokes its `/health` process-liveness endpoint. Functions healthcheck invokes `/api/v1/health`, also liveness. Web `/health/ready` additionally calls the backend status path. A healthy process is not proof of completed setup or an online realm. The example uses Compose `service_healthy` dependencies for process startup, then explicit readiness/setup checks.

## Persistent paths

| Container path | Owner | Purpose |
| --- | --- | --- |
| Web /home/app/keys |1654:1654 |ASP.NET Data Protection keys; preserve across replacement |
| Functions /home/site/portal-security |10001:10001 |Security key, encrypted installation config, owner-token state |
| Web /app/media/client |read-only |Optional operator-provided icons/models/media manifest |
| Functions configured Native.DbcRoot |read-only |Matching realm DBC metadata, needed for richer Armory data |
| Functions configured Native.StatePath |10001:10001 if used |Legacy JSON-store compatibility path, not the normal MySQL DAL |

Site-specific paths can differ (Monster uses `/data/portal-security`); the configured `Security__StatePath` is authoritative. The portal's own SQL database and these key volumes are complementary backups. [Operations](OPERATIONS.md) describes preservation and rollback.

## Build and publish

The multi-stage Dockerfiles pin .NET 10/Functions base versions, restore before copying source, build the local viewer bundle and run as non-root. `Directory.Build.props` reads the shared VERSION file for our .NET projects. The Node package version and Release manifest identify the same release.

Both builds use the same explicitly named, locked NuGet cache. The publish step forces restore under that lock before `--no-restore` publication, so it remains correct when cache contents disappear independently of the earlier cached restore layer. Parallel Web/Functions builds do not consume separate incomplete cache views. See [Docker cache mounts](https://docs.docker.com/build/cache/optimize/#use-cache-mounts).

```sh
docker build -f docker/Web.Dockerfile --build-arg SOURCE_REVISION="$(git rev-parse HEAD)" --build-arg PRODUCT_VERSION="$(cat VERSION)" -t realmportal-web:local .
docker build -f docker/Functions.Dockerfile --build-arg SOURCE_REVISION="$(git rev-parse HEAD)" --build-arg PRODUCT_VERSION="$(cat VERSION)" -t realmportal-functions:local .
```

The versioned [release procedure](RELEASING.md) covers checked-main/CI guards, immutable image publication, packaging and actual download verification. Tags derive from `VERSION`; beta/RC images cannot receive `latest`. Publishing does not deploy. [Compatibility](COMPATIBILITY.md) lists current native execution and activation gates.

Official references: [Docker multi-stage builds](https://docs.docker.com/build/building/multi-stage/), [build context/.dockerignore](https://docs.docker.com/build/building/context/), [Compose services](https://docs.docker.com/reference/compose-file/services/) and [Compose config validation](https://docs.docker.com/reference/cli/docker/compose/config/).
