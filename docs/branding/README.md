# RealmPortal visual identity

[Project overview](../../README.md) · [Documentation](../README.md) · [Credits and notices](../../THIRD-PARTY-NOTICES.md)

Original **Mortoize gold/blue identity** for RealmPortal, following the [Profession Services reference family](https://github.com/mortoize/mod-profession-services/blob/4ed301aa7e5e30892ae39218014e584700beddba/docs/branding/README.md). An open gold gateway and blue portal identify access to a self-hosted realm. The emblem is new RealmPortal artwork.

## Assets and tokens

| Asset | Purpose |
|---|---|
| [logo-dark.svg](logo-dark.svg) / [logo-light.svg](logo-light.svg) | 1200×300 scalable artwork with outlined wordmarks |
| [logo-dark.png](logo-dark.png) / [logo-light.png](logo-light.png) | Transparent 1200×300 exports for the theme-aware README picture |
| [emblem.svg](emblem.svg) | Standalone gateway/portal emblem |
| [Provenance](provenance.txt) | Authorship, source, fonts and export origin; embedded in both PNGs |

Dark wordmarks use gold `#d7b56d`, blue `#76b8e7` and muted `#a8b6c5`. Light wordmarks use gold `#8e6526`, blue `#24628c` and muted `#4a5664`. Preserve transparency, proportions and the light/dark pairing. The README displays the logo at 720px with GitHub's responsive image sizing.

The header uses factual release/compatibility/image/license badges, actual main CI status and existing issue/support links. It introduces features and Quick start before implementation detail. Support and credits close the reading path.

## Regeneration and ownership

Run `pwsh -File tools/branding/build-branding.ps1` from the repository root on Windows with Python3.11+ and locally installed Georgia and Segoe UI. This exports geometry and transparent PNGs and stamps their provenance without network access. The wordmarks are outlined; font software is not included and rendering the shipped SVGs requires no font installation. See [maintainer validation](../TESTING.md#repository-and-maintainer-tools).

No image-generation model, game artwork or third-party product emblem was used. RealmPortal-owned artwork is MIT licensed, Copyright2026 Mortoize. This is repository artwork; it does not install a client icon or change the Dalaran/Icecrown/Chronicle application templates. The application's root DESIGN.md remains authoritative for app screens.
