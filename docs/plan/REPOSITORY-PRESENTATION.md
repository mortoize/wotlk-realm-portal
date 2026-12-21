# Repository presentation and release maintenance

Accepted direction: align RealmPortal's public repository with [Mortoize's Profession Services](https://github.com/mortoize/mod-profession-services/tree/4ed301aa7e5e30892ae39218014e584700beddba). This implements the 2026-12-21 audit of RealmPortal `86e4fdf`; it changes repository presentation, documentation and maintainer tooling.

## Work packages

| Audit finding | Change | Acceptance |
|---|---|---|
| F01 | Current Trade API1 reference; mark superseded proposals and source assessments as historical | Current guides distinguish deployed native capability, inactive portal consumer and missing account-wide retirement |
| F02 | Rewrite container guides around the current migration inventory and runtime contract | No old migration count or already-published example tag is presented as the current upgrade path; both images contain the updated guides |
| F03 | Validate release version/tag/channel, main membership and exact-commit CI; reject prerelease latest aliases | Negative tests prove refusal before publication; existing immutable-image checks remain |
| F04 | Own gold/blue RealmPortal emblem, outlined light/dark wordmarks, transparent PNGs and branding notes | The README follows the reference family at desktop/mobile sizes with readable light/dark assets and provenance |
| F05 | Correct repository description and topics | Public metadata describes the current two-container portal without claiming deferred execution |
| F06 | Matching EN/HU README structure: header, features, quick start, native install, compatibility, docs, support, credits | Features precede credits; current limits are linked consistently; the demo remains explicitly synthetic |
| F07 | Role-based docs index, current Testing and Compatibility entry points, historical notices | Relative links and anchors pass; current release evidence has a single clear entry point |
| F08 | Support, funding, issue and PR templates | Maintainer's existing support URL is used; reports request versions and sanitized reproductions |
| F09 | Normalize historical titles/English sections with original notes retained; version a common template and future canonical manifest/checksums | New format retains source checksums, both immutable images and CI evidence; historical asset identities/digests/tag targets stay unchanged |
| F10 | Versioned prepare/publish/verify tooling, documented workflow and current contribution rules | A new clone can reproduce the release procedure; no upstream writes; publication and deployment stay separate |

## Boundaries

The app's Dalaran/Icecrown/Chronicle visual system, game/server code, game databases and native execution gates stay outside this change. Repo branding follows the existing Mortoize family; it does not replace the app's DESIGN.md. RealmPortal retains its name and MIT license.

Existing published tags, source packages, image tags and checksums are immutable. Future releases use the new publication format. Read-only verification remains available for the latest legacy RC package layout. Repository metadata can be corrected independently of merging the new documents.

## Validation and delivery

1. Check Markdown links/anchors, shared README navigation, migration inventory references and branding exports.
2. Exercise publication guards and package verification with isolated Python fixtures; no real release is created by a test.
3. Render the documentation at mobile/desktop sizes in light/dark mode and complete the Impeccable finish review for this Read surface.
4. Build the two portal images and verify their embedded documentation; app runtime code and native services are not changed.
5. Push the checked feature and open an own-repository review. User acceptance precedes main integration and the next versioned Release under the repository rules.
