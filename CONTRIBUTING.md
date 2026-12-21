# Contributing

Work on feature/ or fix/ branches. Explain the behavior change and validation; keep the portal Web/Functions boundary intact. Native AzerothCore/module code is maintained in separate repositories. Do not add a direct Web database/SOAP connection or a local dummy fallback.

## Translations

Copy src/RealmPortal.Web/Localization/en.json to a new locale JSON, set code/culture/name, translate text values, and preserve keys/placeholders. Run npm run check:locales and the relevant UI checks. New UI locales need no C# registration; a translation-only PR is sufficient.

WoW names remain English in every UI locale: class/race/spec, skill/stat, profession/item/spell names, slots, rarity, sockets, BoP/BoE/binding text. Translate the portal instructions, not game data. Add new UI text to all five maintained catalogs. Email templates are separately editable per locale in admin.

## Changes and tests

Follow [development](docs/DEVELOPMENT.md) and repository AGENTS.md. Use meaningful public-behavior checks, isolated MySQL and real Web→Functions browser tests where appropriate. Test both narrow and desktop views in Dalaran/Icecrown/Chronicle. Preserve source/third-party credits. Never commit game media, real keys, mail/payment credentials, account dumps or local test artifacts.

Only accepted, verified work enters main. Product releases use a version tag and downloadable source/image manifest/checksums; release and deployment are separate. Upstream PRs and upstream writes are forbidden.

## Documentation and releases

English is the canonical public guide language; keep README.hu.md aligned with README.md and preserve established Hungarian historical/operator notes. Run `python scripts/check-docs.py` and `python -m unittest discover -s tests/tools -v` for documentation/release-tool changes. Follow the versioned [release procedure](docs/RELEASING.md). Published tags and assets are immutable.
