# Recommended WotLK addons

`/addons` is public and keeps the normal signed-in shell for players and administrators. It offers search, category/channel filters, 12-row server-side paging, independent Stable/RC choices, publication dates, release/repository links and installation instructions. Names and upstream repository descriptions are canonical source text; portal instructions support hu/en/de/es/ru. No game client files are distributed.

`/admin/addons` is a separate GM page. Native authorization requires a current full-scope global GM session; player, enrollment and forged Dummy identities are rejected. Administrators can add/edit/disable/delete curated sources, choose ZIP filename patterns and display order, configure a 1–24 hour refresh interval and schedule refreshes. Requests use optimistic configuration revisions and idempotent request IDs; successful changes enter the real portal operation log. The catalog is limited to 100 sources under one configured GitHub owner. It does not enumerate every repository or expose private source metadata.

## Release selection

Functions checks the repository's current public visibility before requesting releases. It reads published releases across bounded pages, excluding drafts, beta/alpha/dev/nightly/preview and incorrectly flagged prereleases. Each channel chooses the newest **publication date**, independently: Stable has `prerelease=false`; RC has `prerelease=true` and a numbered RC tag. For maintained forks, a Mortoize marker in the release tag or uploaded package distinguishes our distribution from inherited upstream releases.

Only an uploaded release `.zip` matching the source's glob is downloadable. There must be exactly one match, a positive size and a same-owner/repository HTTPS GitHub asset URL. Source archives are never used as installation packages. A newest release with missing/ambiguous assets stays visible as unavailable; an older package is not silently substituted. GitHub's optional SHA256 metadata is retained as publisher metadata, not represented as an independently verified binary.

Every cached download verifies the exact uploaded ZIP with an anonymous HEAD request to GitHub's public download URL. The client sends no API token/cookies and does not follow or expose the temporary signed asset redirect. Only a public ZIP response or a redirect to GitHub's known asset hosts is accepted. A private/deleted asset clears its cached publication, and source revision/lease guards still prevent a concurrent disabled/deleted/edited source from redirecting. Successful asset access does not renew metadata freshness. An expired/missing metadata snapshot requires the normal bounded repository/release verification.

This keeps downloads of already indexed packages usable while the metadata API is rate-limited, without consuming an API request for each cached click. The worker owns version discovery; versions are the latest verified publication in each channel as of the catalog check, refreshed every configured 1–24 hours. Downloads select the displayed cached version rather than silently switching versions under its label. No token, private URL, archive body or proxy-generated ZIP reaches the browser. HTTP errors show a localized recovery message with the release link still available. Web rate-limits download requests per client IP using its existing policy.

## Worker and storage

One bounded background worker runs **inside the existing Functions host**. Native mode defaults to enabled; Dummy defaults to disabled and uses memory only. There is no third container, queue, Service Bus or mandatory cloud service. The worker claims a source for two minutes, fetches outside the database transaction with a 90-second operation bound and updates only a matching source revision/lease. Interrupted leases expire. It processes one source at a time, two seconds between work items, 30 seconds when idle.

EF/MySQL stores the bounded catalog, source settings, conditional ETags and leases in `realmportal.portal_addon_catalog`. Public queries return only the selected page. Cached public proof expires after 12–24 hours depending on the refresh interval; failures do not extend it. A private/deleted/moved repository clears its public cached releases. Listing snapshots may lag a visibility change until refresh/expiry, while the actual download always revalidates anonymous access to the exact package. GitHub rate-limit reset/Retry-After applies globally to worker and download requests. No application password/token is stored in this catalog.

The default 29 curated Mortoize sources include original addons and maintained public forks, including ElvUI_Enhanced, ElvUI_CustomTweaks, ElvUI_DTBars2 and ElvUI_MicrobarEnhancement. Version-two defaults append those four sources once to existing version-one catalogs. Existing entries (including disabled/customized manually registered forks), previously removed old defaults and all unrelated admin settings are retained. Deleting a new default after upgrade does not recreate it on restart. The 100-source limit still applies; a full catalog remains usable and does not receive additional rows. No EF schema migration is required for this JSON document upgrade. Versions are fetched dynamically, never hardcoded. Choosing a different owner clears the previous owner's source namespace and starts with an empty list. Add the desired public WotLK repositories from admin. An admin's description overrides the upstream description (one canonical description, not a second translation system).

## Docker configuration

Functions configuration (JSON or equivalent environment variables):

```json
{
  "Addons": {
    "Owner": "mortoize",
    "BackgroundRefresh": true,
    "GitHubToken": ""
  }
}
```

`Addons__Owner`, `Addons__BackgroundRefresh`, `Addons__GitHubToken` also work. The optional GitHub token belongs only in the existing private Functions configuration/secret injection, never Web settings, Compose source or Git. It can improve API capacity; public metadata works without it, subject to GitHub's unauthenticated rate limit. Admin shows only whether authentication is configured. Do not grant access to private repositories for this feature. Schedule refresh and reload admin data to observe completion; scheduling is not a claim that GitHub has already responded.

Apply EF migration `20261220075608_RecommendedAddons` to the **portal database only**, after a backup. It adds one table and the EF history record. Normal runtime keeps `PortalData:ApplyMigrations=false`. Existing own-database CRUD permissions suffice. No game SQL schema/data change, native module, world restart or network/stack change is needed. Roll back images independently if necessary; keep the additive table and backup rather than dropping populated data.

## Development and verification

Build in Release; run the .NET tests with the guarded local MySQL described in [Development](DEVELOPMENT.md). `AddonCatalogTests` covers channel/package selection, privacy, pagination, conditional requests, failures, source races and leases. `AddonPersistenceTests` checks actual MySQL durability/concurrent claims/audit behavior. `tests/api/addons.spec.mjs` exercises the real Functions HTTP boundary; `tests/ui/addons.spec.mjs` uses an isolated HTTP fixture for publication/error states, with the real Web and Dummy identity host. Fixture screenshots are not native game or live GitHub test claims. CI never needs GitHub credentials or external release responses.

For an explicitly isolated process, `dotnet RealmPortal.Functions.dll --refresh-addons` performs a bounded operator refresh. In Native mode it uses the configured own database; in Dummy the memory result is process-local. Do not use a separate Dummy CLI process to populate a running host.

Native Trade remains deferred by user decision. The separate server-session handoff is [Native Trade module plan](plan/NATIVE-TRADE-MODULE.md); this feature neither implements nor activates it.

GitHub integration references: [releases API](https://docs.github.com/en/rest/releases/releases?apiVersion=2022-11-28) and [REST API best practices](https://docs.github.com/en/rest/using-the-rest-api/best-practices-for-using-the-rest-api). Conditional requests and primary/secondary Retry-After handling use these response contracts.
