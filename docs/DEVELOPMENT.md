# Development and verification

Use .NET SDK from `global.json` (currently 10.0.405), Node.js 22+, Linux Docker containers with Compose v2 and Playwright Chromium. `RealmPortal.slnx` is the build entry point. `.NET` project-specific target frameworks remain in their `.csproj`; root `Directory.Build.props` provides common version/author/license metadata from `VERSION`, without moving framework or package policy.

## Local UI/API work

```sh
npm ci
npm run build:client
dotnet build RealmPortal.slnx -c Release
docker compose -f compose.yaml -f compose.test.yaml up --build -d --wait
npx playwright install chromium
BASE_URL=http://127.0.0.1:17810 FUNCTIONS_URL=http://127.0.0.1:17811/api/v1 npm test
BASE_URL=http://127.0.0.1:17810 FUNCTIONS_URL=http://127.0.0.1:17811/api/v1 npm run test:security
```

In PowerShell set `$env:BASE_URL` and `$env:FUNCTIONS_URL` before invoking npm. Set `PLAYWRIGHT_CHANNEL=chrome` only when intentionally testing an installed Chrome. Production Compose does not expose Functions; `compose.test.yaml` adds a loopback port for these checks.

The default test runner can launch Web on 17812, but a separate Functions backend must still be running at the configured backend URL. Prefer an explicit `BASE_URL` to test the Docker pair. Tests require Dummy mode and synthetic accounts/fixtures; do not run the suite against a real server. [Manual exploration](PLAYWRIGHT-EXPLORATION.md) is a separate, manually invoked workflow, not a production mutation probe.

## Real MySQL persistence tests

Use only the guarded local test database:

```powershell
docker compose -f compose.persistence-test.yaml up -d --wait
docker exec -e MYSQL_PWD=local-root-test-only realmportal-persistence-tests-mysql-1 mysql -uroot -e "CREATE DATABASE IF NOT EXISTS realmportal_trade_probe_20261220; GRANT ALL PRIVILEGES ON realmportal_trade_probe_20261220.* TO 'realmportal_tests'@'%';"
$env:PORTAL_TEST_MYSQL='Server=127.0.0.1;Port=17831;Database=realmportal_tests;User=realmportal_tests;Password=local-test-only;SslMode=None;AllowPublicKeyRetrieval=True'
dotnet test tests/RealmPortal.Native.Tests/RealmPortal.Native.Tests.csproj -c Release --no-build --logger trx --results-directory artifacts/native-unit
```

The database guards reject production targets. These tests recreate their isolated test schemas, so never substitute native or portal production connection strings. Run shared-DB persistence tests serially. Missing test SQL is not a successful persistence verification; inspect the actual TRX skipped/failed counts.

The native suite covers SRP6/TOTP compatibility, scoped actions, service-price/status parsing, encrypted persistence/migrations/concurrency, mail adapters through fake HTTP, profiles, payments and durable fulfillment. Browser/API suites cover the real Web → Functions boundary, navigation, responsive templates, immediate language change, setup/security and native-shaped HTTP fixtures. Fake HTTP and synthetic receipts do not certify a live provider purchase or native service execution.

## Frontend rules

Read `AGENTS.md`, `PRODUCT.md`, `DESIGN.md` and the relevant `docs/plan` specification before UI work. Keep shared character/item components, separate player/admin shells and typed backend projections. New locale work normally needs only a JSON catalog PR; `npm run check:locales` enforces keys/placeholders and the English WoW glossary. See [contributing](../CONTRIBUTING.md).

No local game media, production configuration, backups, logs or credentials enter a source commit. `media/client`, `artifacts` and runtime example secrets are ignored. The appearance bundle preserves linked legal comments and upstream license text. New service capabilities require explicit native support and truthful disabled/error behavior.

## Release workflow

1. Implement on `feature/` or `fix/`, verify the affected behavior and review generated UI at desktop/mobile sizes.
2. Update current docs/changelog; keep historical design and verification notes explicitly dated. Increment `VERSION`, `package.json` and the root package lock version together.
3. Integrate accepted, checked work into this repository's `main` while preserving history. Run integrated checks and identify the exact source SHA. Upstream PRs and upstream writes are forbidden.
4. Build/publish both versioned images from a clean checkout of that main commit with `scripts/publish-portal-images.py`; verify published config/manifest digests. Keep RC/beta images off stable `latest`.
5. Tag the exact verified main commit. Publish the appropriate GitHub prerelease/release with a source archive, image manifest and SHA256 receipt. Download the actual assets and verify them; never move a published tag or silently replace an asset.
6. Deploy only when separately authorized. Preserve keys/data/native inventory, use a fresh backup and targeted portal replacement, then record deployed digests and observed checks. [Operations](OPERATIONS.md).

The current release channel is RC because automated checks and observed portal deployment do not constitute full native gameplay/provider acceptance. Completed branches can be removed after integration/release; preserve unrelated ongoing work.

The versioned [release procedure](RELEASING.md) supplies prepare/publish/verify commands and channel guards. Run `python scripts/check-docs.py` and `python -m unittest discover -s tests/tools -v` for documentation/release-tool changes. See [Testing](TESTING.md) for the distinction between current release evidence and historical counts.
