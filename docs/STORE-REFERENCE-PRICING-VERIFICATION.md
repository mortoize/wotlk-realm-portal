# Reference pricing verification —0.5.0-RC1

Scope: Web/Functions and the portal's own EF/MySQL data. No native core/module/image/schema/data mutation. The source-context reader additionally needs SELECT on world.instance_template when native grants are table-specific. No new portal migration;11 remain.

## Behavioral evidence

| Requirement | Evidence |
|---|---|
| iLvl below/at/above200, native Heroic20%, final rounding | `ReferencePricesScaleBothDirectionsAndRoundOnlyAfterHeroic`: exact Normal/Heroic examples100–258, including245 and258 that distinguish intermediate rounding |
| Floor, unknown level, precision, bounds and monotonicity | `ReferenceFloorZeroLevelAndLargeIntegersRemainExact`, `ReferencePricesAreMonotonicAndHeroicComesOnlyFromNativeFlag`, `ReferenceValidationRejectsInvalidConfigurationAndOversizedComputedPrices`: minimum1, level0 fallback, amount beyond2^53, reference/percentage bounds,999-level progression; no name/dungeon guessing |
| Source/legacy/override rules and set sum | `ReferenceModeIgnoresEmblemCostButPreservesSourceAndExplicitOverrides`, `ExistingPriceModesKeepTheirMeaningForHeroicItems`, `SetsSumRoundedUnitPricesWithoutApplyingHeroicTwice` |
| Verified ToC scripted roots, fail-closed unknown contracts | `TrialScriptSourcesProveKnownSummonedBossesAndCachesWithoutItemAllowlist`, `UnknownInstanceContractNeverCreatesScriptedSourceRoots`, `ScriptSourceReaderUsesNativeSchemaAndRejectsChangedOrMissingInstanceContract`: actual temporary MySQL schema, changed/missing script and unsafe SQL identifier |
| ICC raid transports, allowed dungeon transports, alternate sources | `IccTransportContextIsExcludedWhilePreIccMapsRemainAvailable`, `ExcludedTransportDoesNotPreventASeparateProvenOutsideSource`:672/673→631;712/713 stay available |
| Read-only preview, complete repricing, scopes/revisions/paging | `ReferencePreviewIsBoundedReadOnlyAndMatchesAtomicSavedPricesAndPaging`: exact27 higher/1 lower/2 unchanged,12-example bound, no pre-save writes, global-category scope, revision conflict and saved prices; `ReferencePreviewSeparatesOfferChangesAndPreservesExplicitItemPrices` covers added/removed offers and fixed overrides |
| Automatic focused editor and explicit save | `StoreReferenceEditorAutomaticallyPreviewsAndSavesExactPolicyParameters`: reference200/base10/Heroic20 HTTP payload, no draft save, invalid reference, three themes/desktop/mobile, contained table, pricing mode in the first1000px and Save after the full preview |
| Late/error/retry/precision and five locales | `StoreReferencePreviewDiscardsLateRepliesAndRecoversWithoutSavingDraft`: delayed obsolete response,503 then retry, empty stale grid, exact9007199254740993 string transport and13943144446339057 output;5locale mobile captures |
| Player Heroic display | `StoreHeroicVariantAppearsInPlayerGridAndItemTooltip`: final price and variant in row/shared tooltip,1440/390 captures |

## Validation and limits

Full local backend:714passed/0failed/0skipped. Full local browser/API:90passed/0failed/0skipped/0flaky; security browser:9passed/0failed/0skipped. The final layout correction was followed by the four covering Store browser cases and the final pricing/source-boundary checks. The reports are TRX/JSON and case identities/outcomes are parsed, not inferred from build success.

Locale validation:5catalogs,1801keys,95protected WoW terms. UI finish review resolved two material ordering findings in one batch: focused pricing precedes rule metadata, and the complete effect preview precedes Save/Delete. All13final captures were reviewed; scoped Verdict Pass is ship. Documenter conformance passed with DESIGN.md, sidecar and global CSS unchanged. Detector ran once on Admin components and reported[]. Existing setup drift was not repaired.

The named test-engineer custom agent is unavailable; the broad Research→Plan→Implement workflow ran inline with nonstageable Git-metadata scratch. Assertion/gap review covers each new producer and the composed public outcomes, exact prices, source denies, before/after state and HTTP/UI transitions. No mutation-tool survival claim is made.

Native-shaped browser fixtures are not real authenticated game purchases. Read-only Monster evidence, private own-data/key/grant snapshots, exact image digests, the approved gear-policy application and native container preservation are recorded in the private deployment profile. Human purchase/game fulfillment remains a user acceptance check. Main integration and versioned Release await acceptance of the implementation.
