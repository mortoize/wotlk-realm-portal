# Store/journal fix verification —0.4.0-RC2

Scope: Web/Functions only. No native core/module/image/schema/DML changes and no portal migration.

## Reproduction

A read-only operator probe in the deployed Functions runtime, using its configured native reader and existing portal DAL, reproduced `Unknown column disabled in where clause` for the Store's character_spell query. The current native table has guid/spell/specMask. Admin catalog queries do not read character spells, explaining the working admin/failed player paths. Both unfiltered and class-filtered portal catalog queries succeeded in that probe. Temporary diagnostic assembly/files were removed. The native source snapshot2a359c8313577044307c9e878c759552a2c30cb1 confirms PlayerSpell::IsInSpec checks the two spec bits.

## Behavioral evidence

| Requirement | Evidence |
|---|---|
| Current schema and known spells across specs; no disabled column | `StoreKnownSpellsReadCurrentNativeSchemaAcrossAllSpecMasksWithoutDisabledColumn` uses a native-shaped temporary MySQL table, verifies masks1/2/3/255, excludes0/4, foreign GUID and invalid identifier/zero GUID |
| Case-insensitive/literal names and bounded lookups | `JournalIdentityLookupsMatchNamesCaseInsensitivelyAndTreatWildcardsLiterally` checks names/IDs/current owner, missing targets and actual1000/1001-match boundary |
| Filters before paging; actor/owner and realm+GUID remain distinct | `JournalIdentityFiltersApplyBeforePagingAndKeepRealmGuidAndActorOwnerScopesSeparate` checks exact total31/pages4, nonoverlapping pages, foreign realm exclusion, empty resolution, audit and required resolution |
| Store failure is not an empty catalog | `NativeStoreDiscardsLateQuoteAndRecoversFromStateAndCatalogFailures` checks no stale items/false0 count/empty message/pager, then successful retry |
| Stable identity headers, pagination/reset/tab/error behavior | `NativeJournalGridFiltersShowDistinctExecutorTargetAndCurrentOwnerBeforePaging` checks all identity values, focus, exact HTTP query fields, combined filters, reset and audit target clearing |
| Missing identities and responsive five-language UI | `NativeJournalMissingIdentityKeepsImmutableIdsAndFitsThemesAndFiveLanguages` covers3themes at1440/390 and5locales, missing name fallback with immutable IDs |

Journal names/current owner are live read-only projections; historical IDs persist. The UI explicitly labels current ownership. Missing historical names/owners are not fabricated. Name searches over1000matches fail explicitly with a refinement instruction. Native authentication/GM realm checks remain ahead of identity resolution; only admin DTOs gain these fields.

The full backend run has679passed/0failed/0skipped. Final browser/API87/87 and security9/9 passed with0skipped/flaky/unexpected, JSON case identities/outcomes parsed. A subsequent focused identity-grid rerun checks canonical ascending-sort transport after its final serialization correction. Locale check:5catalogs,1784keys,95protected terms. Broad test generation ran inline because the named test-engineer custom agent is unavailable; scratch stays in worktree Git metadata. Assertion/gap review covers schema, ID/name/null/empty, wildcard/bound, authorization scope, combined filter/paging and UI late/empty/error states; no simulated HTTP response is claimed as a real native user purchase.

UI finish disposition: ship at this narrow Operate extension scope; all13captures reviewed, detector ran once with[]findings. Documentation extension conformance passed; DESIGN.md and sidecar unchanged. No new visual system/assets.

Monster rollout evidence (two immutable portal image pins, native container/key/config preservation and read-only post-rollout probes) is kept in the private deployment profile. Own main integration/versioned Release await user acceptance.
