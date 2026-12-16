# Store acceptance candidate verification

Version 0.3.0-RC1 is a feature-branch test candidate. The previous sprint is integrated/released on main; this new Store still requires user acceptance before its normal integration/release. No live purchase, SHARD debit or real item delivery was performed by automated verification.

| Requirement | Evidence |
| --- | --- |
| Source-based Pre-ICC, alternatives and required tokens | `EarlierRaidAndDungeonAlternativeAdmitsItemEvenWhenItAlsoDropsInIcc`, `IccTokenCannotBecomeAvailableJustBecauseItsVendorIsOutsideIcc`, `CraftingNeedsEveryReagentButOneValidAlternativeIsEnough`, `ASourceCycleWithoutAnEntryPointIsReviewNotInventedProof` |
| Correct WotLK DBC fields and learning wrapper | `StoreMetadataReadsWotlkEffectItemAndCostColumnsAndSkipsTheLearningWrapper`, `StoreMetadataRejectsMissingAndWrongVersionFiles` |
| Persistent catalog, numeric pricing, realm filters and concurrency | `StoreCatalogRequiresEpicQualityAndPagesWithoutForeignRealmRows`, `StorePriceSortingIsNumericBeyondJavaScriptPrecisionAndMissingTariffsStayUnpriced`, `StoreConcurrentPolicyEditsDoNotLoseARevisionAndChangedTemplatesInvalidateManualSourceEvidence` |
| Exact parcel proof, no blind resend/double charge | `ExactPersistedGmParcelProvesDelivery`, `AParcelMismatchNeverCreditsTheOrder`, `StoreConfirmationPreservesItemNameAndNeverRedispatchesAnUncertainParcel` |
| Offline purchase, automatic price, stale replies and one confirmation | `NativeStorePagesFiltersAndAutomaticallyQuotesAnOfflineTarget`, `NativeStoreDiscardsLateQuoteAndRecoversFromStateAndCatalogFailures`, `NativeStoreUsesSingleConfirmationAndKeepsUnpricedProductsUnpurchasable` |
| Recoverable price/range errors and truthful empty state | `NativeStoreFailedPriceHasRetryAndInvalidRangeStaysLocal`, `NativeStoreWithoutCharacterExplainsGameCreationWithoutPrepare` |
| Admin import/activation and five languages/three themes | `NativeStoreAdminImportPausesCatalogAndSavesVersionedPrices`, `NativeStoreFitsEveryThemeAndRetainsEnglishWoWNamesInFiveLanguages` |
| Private typed endpoint family and explicit Dummy limit | `NativeStoreRoutesRequireIdentityAndDummyCannotClaimNativeCatalogSupport` |

Local .NET/MySQL suite: 302 passed, no skips/failures. Initial full API/UI run plus the scoped post-review run verified all existing cases and the new recovery/width cases; final image-backed rerun and rollout receipts are retained privately under ignored `artifacts/native-store`. Tests use an isolated MySQL database and synthetic native-shaped HTTP browser fixtures, not a production account. Each fixture starts a real Web process. The Dummy API is tested separately and never passed off as native fulfillment.

Fresh finish reviewer disposition: **ship** after one correction batch (admin mobile width, quote retry, local iLvl range guidance, realm display name and empty-state/English-term corrections). Existing DESIGN.md and .impeccable/design.json hashes remain unchanged; documenter compatibility check completed. Full-page captures cover all themes at 390/1440, admin 390/1440 and selected purchase 390/1440. No new shipping raster was authored.

A read-only Monster source/DBC audit found 30,713 category candidates; initial aggregate classification was 17,028 approved,510 excluded and 13,175 requiring review. This proves matching schema/data reads, not complete source-script coverage or a delivered purchase. The portal reader received 69 additional SELECT-only grants across its three configured world/character database pairs, after private backup. Existing native DML rights were not expanded. See [Store](STORE.md) for limitations and the operator read allowlist.

Monster rollout must preserve the existing network, native containers/configuration and security/mail/account data, add only the portal Store migration (eight migrations/20 tables), and replace only the two portal services with immutable candidate image digests. Private receipts record the exact commit, backup, image digests and preservation checks. Store defaults inactive/unpriced; catalog import and deliberate admin pricing/activation are required before purchase testing.


## Epic+ and test-item restriction

The Store eligibility policy is now Epic through Heirloom (4–7), including pets/mounts. TEST/Testing/QATest/QA/debug/unused/placeholder/deprecated/zzOLD names, Deprecated flag0x10 and Internal extra flag0x800 are excluded before SQL count/paging and cannot be manually approved. Normal substrings such as Hatestrike/Contest/Testament remain valid. Complete source traversal still includes low-quality ingredients; only final Store products are restricted.

Coverage: `StoreAllowsOnlyEpicThroughHeirloomAcrossEveryCategory`, `StoreRejectsCaseInsensitiveTestAndObsoleteMarkers`, `StoreDoesNotMistakeNormalWordsForTestMarkers`, `StoreRejectsNativeDeprecatedAndInternalFlagsButKeepsNormalFlags`, `LegacyStoreRowsAreFilteredBeforePagingAndManualEvidenceCannotOverrideContentRules`, `StoreReimportPersistsOnlyEpicNonTestProducts`, `DummyStoreRejectsRareAndUncommonProductsWhileEpicAndLegendaryRemainPurchasable`. Existing NativeStore browser regression now asserts the available quality dropdown values4–7. The existing active realm settings/prices are preserved during the metadata-only upgrade; no new schema migration is required. Updated candidate receipts record exact source/digests and deployment proof.
