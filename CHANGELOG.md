# Changelog

## 0.6.0-RC3 candidate · repository presentation and release tooling

- Align English/Hungarian README structure, original light/dark RealmPortal branding and support/community templates with the Mortoize repository family.
- Reconcile current Trade API1, native execution gates, image documentation and migration inventory; separate current guides from historical evidence.
- Version the checked-main/CI release workflow, immutable package verification and prerelease/latest guards. Existing published tags/assets are preserved.
- Normalize the five historical Release titles/sections in English, retaining original publication notes and all original asset identities/checksums.
- Repair the parallel image-build NuGet cache boundary: named locked cache and a restore in the publish step tolerate missing cache contents instead of failing after a previously cached restore.

## 0.6.0-RC2 · independent account consent

- Replace the old account-transfer preview with private invitations, frozen scope, independent fresh approval by both WotLK accounts, expiry/cancellation and a complete explicit Dummy simulation. Persist native preparatory requests in own EF/MySQL and record the actual approving account/plan in the journal.
- Inspect the published mod-portal-trade API1, add its bounded typed command/response protocol foundation, and document the outstanding native consumer integration and account-wide retirement contract. Native execution remains unavailable; no native server code is changed.
- Include sixteen own-schema EF migrations and thirty-one portal tables plus EF history. Upgrading from RC1 adds only the account-movement consent table and indexes; a deployment already on the accepted candidate needs no additional DDL.

## 0.6.0-RC1 · accepted portal integration

- Integrate PR12–15 with preserved history: portal Trade, public own/fork addons, lifecycle discovery/previews and encrypted Warmane evidence review.
- Publish an integrated image pair and verified source/checksum manifests. The newly published server Trade module is reserved for the next feature; this RC keeps native Trade, native Warmane creation and restore execution gated.
- Reconcile current documentation to fifteen own-schema EF migrations; addon, account merge and character transfer implementation remain separate work.

### Warmane evidence review

- Add password-encrypted package intake, capture binding, independent public comparisons and bounded section/nested-list previews in all five locales and three templates.
- Persist private evidence encrypted in the own EF/MySQL schema; freeze confirmation/review decisions and reserve accepted source identities globally across accounts/realms. Keep optional notes, replay protection, cancellation and audit.
- Preserve the deferred stock-client Exporter Addon handoff and require the separate native importer before any game effects. Accepted review does not certify ownership or destination compatibility.


### Character lifecycle preparation

- Add typed Functions/Web Warmane discovery, versioned realm policies, account-scoped durable requests, cancellation and GM retained-deletion search/previews across five languages and three templates.
- Add portal-only EF tables and audit without game SQL writes, server configuration changes or native create/restore effects. Source verification and native completion remain explicit activation gates.
- Verify MySQL persistence, scope, replay, quota races, literal/case-insensitive SQL filters and UI recovery after a lost response. Recheck the core deployed on 20 December and retain the separate native implementation boundary.
- Keep keyboard-focused Store item tooltips open when the pointer leaves during a viewport resize; retain ordinary hover close behavior.

### Trade portal

- Add typed Functions Trade endpoints, portal EF/MySQL listing/escrow/operation/policy tables and SQL-leased recovery with existing SHARD holds, once-only buyer/seller settlement and persistent audit.
- Add compact paged player marketplace, own listings/purchases, asset/price confirmation and separate GM policy/listing route across five locales and three themes.
- Exercise exact item metadata, gold packages and same-GUID characters in explicit Dummy mode. Native asset movement remains disabled pending its session/save/cache safety gate; no native source/image or production game data changes are included.
- Add real MySQL concurrency/recovery tests, isolated cross-schema/stale-save experiments and HTTP/browser coverage.

## 0.5.0-RC3 · sprint release

- Integrate the accepted native Store, rule-based pricing/FF sets, profession API1, Store/journal corrections and reference iLvl/Heroic/faction eligibility work into main with preserved history.
- Publish an integrated RC image pair and verified source/checksum manifests. No additional behavior, migration or native game code/image change beyond the accepted candidates.

## 0.5.0-RC2 · candidate

- Complete ToC source proof through native faction-gated loot references: exact positive player-team conditions are attainable, with AND/OR branch checks. Unknown, contradictory, negative and complex gates remain unproven; source/ICC restrictions still apply. The read-only Monster check exposed this missing link before acceptance.
- Display canonical Alliance/Horde restrictions in Store rows, set members and shared item tooltips. Enforce native FlagsExtra faction bits and AllowableRace for every category at player listing/quote/dispatch, including sets; selecting a different character clears the old quote.
- Advance the source fingerprint to rebuild the catalog. No native game data/schema/code/image change or portal migration.

## 0.5.0-RC1 · candidate

- Add exact relative iLvl pricing around a configurable reference(default200), Heroic surcharge(default20%), one final whole-SHARD rounding and minimum1. Preserve legacy modes, source gates, overrides and set unit-price aggregation.
- Add focused admin editing with bounded automatic before/after preview before explicit save, stale-response/error handling, numeric precision, five locales and Heroic grid/shared-tooltip labels.
- Resolve known ToC scripted NPC/cache sources and exclude ICC raid transport contexts672/673 while preserving IC Dungeon transports712/713. Fingerprint the instance script contract; table-specific readers need SELECT on world.instance_template. Native code/schema/data and portal migrations are unchanged.

## 0.4.0-RC2 · candidate

- Fix player Store loading against the current character_spell(guid,spell,specMask) schema; share the known-spell reader with Armory and preserve spells across spec masks. Failed loads show retry without false empty results or pagination.
- Add operation-grid character/GUID, current target account and executor account columns/filters; resolve current names in bounded authorized-realm queries before own-DB count/paging, preserve historical IDs and missing-identity fallbacks, and keep header inputs mounted through empty/error/loading states. Five locales and mobile layouts included.

## 0.4.0-RC1 · candidate

- Dismiss keyboard-focused Store tooltips with Escape even before their positioning module finishes loading.

- Integrate deployed profession API1: native catalog, fixed450 boost, trainer/all, specialization and recipe-only plans; player automatic pricing and uncharged GM actions.
- Persist immutable principal/target/plan context, proof-based receipts and background reconciliation with DB leases. no_changes never debits; unknown results retain holds. Native sources remain untouched.
- Correct FastForward level60 molten-core selector, explicit job/request references, ISO/null history times and unused-proof refund handling.
- Invalidate and rebuild existing Store catalogs when world update/DBC/importer fingerprints change; preserve activation and pricing policy, block stale purchases.
- Add five-language profession summaries, bounded recipe details, opt-in admin policy, Dummy simulations and portal-only EF migrations.

## 0.3.0-RC1 · candidate

- Make Store catalogs fully rule-driven for admin and player; exclude unknown/disallowed sources before count/paging, use base-price fallback, add deterministic iLvl steps and compact lists with lazy item tooltips.
- Configure Store inclusion by quality, iLvl, category/AH subtype, proven acquisition sources and item/map criteria; ordered exact price rules and item overrides. Epic+ remains the default; TEST/QA/obsolete/internal items remain prohibited.
- Add FF read-only gear import, manually editable realm item sets and one-price bundle purchases with complete multi-mail verification.
- Add the ninth portal migration for indexed Store rules/source projections and persistent item sets; retain existing prices and settings during upgrade.

- Add native realm-source Store import and an indexed EF/MySQL catalog with conservative Pre-ICC review.
- Add admin import/review, activation, whole-SHARD base/emblem pricing and item overrides with revision checks/audit.
- Connect automatic item quotes and offline-character purchases to durable SHARD holds and verified native GM mail delivery; uncertain dispatch is never resent.
- Retain three themes, five locales, paged filters and English WoW terms; keep Trade/profession execution deferred.


## 0.2.0-RC1

- Connect the existing WotLK identity, registration, GM administration and richer public Armory to SQL/SOAP.
- Persist portal-owned configuration, profiles, wallet/order/receipt/audit data through EF Core in a separate MySQL schema.
- Add shared TOTP, recovery export, guarded setup/first admin, localized email templates/outbox and Microsoft 365/Gmail/SMTP options.
- Add native player character changes, FastForward Prepare/Apply, DM/Playerbots access, exact SHARD holds and receipt reconciliation.
- Automatically price service configuration, hide owned access and list native FF reservations outside portal orders.
- Refine character sheets and role-aware shell, immediate language selection, header/footer alignment, profiles and welcome/realmlist guide.
- Fix public email token collision with Functions invocation cancellation binding.
- Refresh repository/operator documentation, include documentation in both images and supply full-stack/existing-stack Compose HOWTOs.

Native Store/Trade and profession/recipe fulfillment remain unavailable; the profession executor is explicitly deferred to separate native development. Native daily world-entry reward processing and live provider acceptance remain outside the verified implemented flows. This is a prerelease, not a claim of complete live game/payment acceptance.

## 0.1.0-RC1 · 2026-12-14

Initial runnable Web/Functions skeleton with explicit dummy mode, three templates, player/admin navigation, five locales, Armory/item views, sample Store/Trade/services and separately documented native-foundation work. Original published assets/tags remain unchanged.
