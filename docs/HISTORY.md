# Historical plans and verification

[Project overview](../README.md) · [Documentation](README.md) · [Current scope](STATUS.md) · [Testing](TESTING.md)

Current operator instructions are the guides linked from the documentation index. Earlier analyses and reports are retained as development history; a file's date, source pin and stated scope remain part of its meaning.

| Material | How to read it |
|---|---|
| `docs/plan/` | Product decisions, alternatives and separate-server handoffs; consult the current guide for implementation status |
| [Original verification](VERIFICATION.md), `*-VERIFICATION.md` | Evidence for the named feature/commit, including old counts and explicit acceptance limits |
| [Original UI notes](UI-IMPLEMENTATION.md), root `surface-brief.md`, plan PRODUCT/DESIGN | Prototype-era composition and scope; root DESIGN.md governs the application visual system |
| [Original Trade executor proposal](TRADE-EXECUTOR-CONTRACT.md), [native prerequisite assessment](TRADE-NATIVE-PREREQUISITE.md) | Superseded native API discovery; use [the actual API1 reference](TRADE-NATIVE-API.md) |
| [Monster overlay](../deploy/monster/README.md), feature `*-DEPLOYMENT.md` | Operator-specific snapshots, not defaults for a new environment |

Preserve old source pins and conclusions with clear historical notices. Moving a file is optional; if it is moved, update all relative links and keep an explicit current destination. Publishing a revised guide never changes an old tag, source ZIP, image digest or checksum.

## Release presentation correction — 2026-12-21

The five published releases (`v0.1.0-RC1`, `v0.2.0-RC1`, `v0.5.0-RC3`, `v0.6.0-RC1`, `v0.6.0-RC2`) now use the same English Highlights / Compatibility and upgrade / Validation / Known limits / Downloads / Support sections and `RealmPortal VERSION` title. Their original publication notes remain available in a historical disclosure. Tag targets, asset IDs/names/digests/sizes and prerelease channels were checked unchanged; no old package was rebuilt or replaced. New bundles use the canonical format in [Releasing](RELEASING.md).
