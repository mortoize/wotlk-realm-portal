# Addon candidate verification

The candidate is implemented on `feature/recommended-addons`, stacked on the currently deployed `feature/native-trade` portal baseline. Main integration and a versioned release await user acceptance. Native Trade is deferred to the separate server session; see [module handoff](plan/NATIVE-TRADE-MODULE.md). No server code is changed.

## Functional evidence

- Release build: zero warnings/errors.
- Full .NET suite at the initial addon implementation: 758 passed, zero skipped. After the additional malformed-metadata guard/test, all 23 focused addon tests passed, including real guarded local MySQL durability, concurrent claims and audit replay. The final CI run checks the complete current set.
- Seven focused addon HTTP/browser checks passed against the actual Functions boundary and an isolated publication fixture. They cover anonymous projection, GM authorization, revision/idempotent replay, source edits, loading/error/recovery, unavailable download, long text, three themes and five languages.
- Nine account/profile/session security checks passed.
- The first broad local browser attempt had 108/111 passes. Two login tests collided with a simultaneously running security suite on the same Dummy state; one journal test lost its trace files to another Playwright run's shared output cleanup. All 13 unrelated rechecks passed when run sequentially after resetting only the isolated Dummy Functions host. No product assertion was removed and no journal code was changed. This partial broad run is not described as an all-green run.
- The fresh public download-state check exposed initial prerender controls accepting input before the interactive connection was ready. Filters/pager now stay disabled until interactive, and filters remain disabled while loading. Screenshot capture waits for a successful live channel-filter round trip and ready state. Seven addon checks passed after the final correction batch, including successful admin load retry clearing the prior alert and a duplicate-repository rejection showing the correct edit-or-change recovery.
- Five catalogs contain 1,915 keys each; placeholders and 95 protected WoW terms pass.

## Visual evidence

Impeccable4.13.16 is enabled and `.agents` hook wiring is present, with no configured ignores. This is a code-led local extension of the existing Dalaran/Icecrown/Chronicle portal. DESIGN.md and its sidecar remain unchanged; no shipping raster or new visual world was added.

25 rendered addon captures cover anonymous, player and GM views at390/1440 widths, five languages, all three templates, guide/empty/loading/error/missing-package/long-name/editing states. A reviewer rejected one premature partial download-error capture; it was recaptured through both release choices, pager and footer. Fresh first-viewport checks from the current Web DLL passed at390x844 and1440x900: heading and action visible, action responds, no oversized gaps. The fresh full review requested two GM recovery-message fixes; both were implemented and verified in a scoped Verdict Pass with disposition `ship`. All 27 final captures passed. This verdict covers those corrections, not native Trade or a new whole-surface review.

## Delivery evidence

The published candidate source is `fe0a9c3298ef73b75af3f2e38494677c69dd4f04`, image tag `git-fe0a9c3298ef`. Publication and rollback details are in [the delivery receipt](ADDONS-DEPLOYMENT.md); current CI and observed Monster promotion evidence are recorded in [PR13](https://github.com/mortoize/wotlk-realm-portal/pull/13). The additive EF migration creates only `portal_addon_catalog` and its own EF history entry in the portal database. The native stack/network and game data remain outside the change.

## Metadata quota follow-up

The first live candidate passed760 .NET tests,112 HTTP/browser checks and9 security checks; both live Stable/RC ZIPs matched their publisher SHA256 metadata. A follow-up removes repeated metadata API reads from cached downloads: an anonymous no-cookie/no-token HEAD proves exact public ZIP access, while the worker retains metadata discovery and expiry. Thirty focused addon tests passed, including repeated downloads during metadata rate backoff, unchanged cache freshness, private/missing packages, trusted redirect hosts and a source edit/delete racing verification. UI contracts/design and EF schema are unchanged. The final candidate's current image pins and complete CI checks are tracked in PR13; the initial image publication remains a historical receipt.

## Public fork completeness follow-up

A complete public fork inventory found four omitted addon sources: ElvUI_Enhanced, ElvUI_CustomTweaks, ElvUI_DTBars2 and ElvUI_MicrobarEnhancement. All four publish maintained Mortoize RC release packages. The existing ElvUI, WeakAuras, DBM, Cell, AddOnSkins, ProjectZidras, WotLK-RSA and LibGetFrame sources remain; server/core/module forks are not client addons. LibGetFrame remains governed by the same published Stable/RC ZIP rules, with no source-archive fallback.

Defaults version2 contains29 curated sources. A bounded, transactional one-time JSON document upgrade adds only newly introduced defaults to existing catalogs. It preserves customized/disabled/manual entries, replay history and cache fields; removed version-one defaults are not recreated. A default removed after the upgrade stays removed on reopen/restart. Other configured GitHub owners are not populated with Mortoize sources, and the100-source cap cannot break catalog loading. There is no EF schema migration, UI/layout change or server-code change.

All35 focused addon tests passed, including a real MySQL legacy document deliberately missing DefaultsVersion, reopen/delete persistence, concurrent initialization and capacity/owner isolation. Current CI and immutable Monster deployment evidence continue in [PR13](https://github.com/mortoize/wotlk-realm-portal/pull/13).
