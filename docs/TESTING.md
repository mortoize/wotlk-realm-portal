# Testing and acceptance evidence

[Project overview](../README.md) · [Documentation](README.md) · [Development](DEVELOPMENT.md) · [Support](../SUPPORT.md)

## Current release evidence

Use the [Release matching VERSION](https://github.com/mortoize/wotlk-realm-portal/releases) and its downloadable verification/manifest for the exact integrated source, CI run/attempt, source checksums and both immutable image references. [Releasing](RELEASING.md) documents how the evidence is produced and verified after download.

The preceding [0.6.0-RC2 baseline](https://github.com/mortoize/wotlk-realm-portal/releases/tag/v0.6.0-RC2), source `86e4fdfee9c432843bfb6358852e672fbb882ba0`, passed **816 .NET/MySQL**, **125 HTTP/browser** and **9 security/browser** tests in its [main CI](https://github.com/mortoize/wotlk-realm-portal/actions/runs/50657359765). Those historical totals describe that release, not every future branch.

Each candidate and integrated Release gets exact-commit CI. The README's Checks badge reports actual main workflow status. Product fixtures do not certify every live game, mail or payment-provider transaction; [scope](STATUS.md) and [compatibility](COMPATIBILITY.md) identify remaining activation gates.

## Repository and maintainer tools

```sh
python scripts/check-docs.py
python -m unittest discover -s tests/tools -v
npm run check:locales
```

The documentation check resolves relative files/anchors, verifies README navigation and theme-aware artwork, validates PNG dimensions/provenance and checks version-file agreement. Tool tests use temporary repositories, synthetic API/registry responses and packages; they never publish a Release, touch a real provider or mutate a game database.

Repository artwork follows the [branding reference](branding/README.md). Inspect both themes at narrow and desktop sizes after any export or README layout change. Keep the original SVGs and PNG provenance metadata together. GitHub supplies its own page chrome; preview checks cover the repository document, not the application templates.

## Application and isolated MySQL checks

Use [Development](DEVELOPMENT.md) for the real separate Web→Functions browser stack, Release build and the isolated MySQL fixture. Never point `PORTAL_TEST_MYSQL` at production or game data. The test guard requires the local host/port/database documented there. [Manual Playwright exploration](PLAYWRIGHT-EXPLORATION.md) is separate from the bounded acceptance suite.

## Historical evidence

The feature-specific `*-VERIFICATION.md` files, [original skeleton verification](VERIFICATION.md) and [historical design material](HISTORY.md) retain their dated scope and counts. They are evidence for their named commit/package, not the current runtime totals. Do not rewrite old evidence to claim a later capability or client acceptance.
