# Profession API1 candidate verification

Candidate version0.4.0-RC1; Web/Functions only. Native reference:2026.12.16-Mortoize-RC2, Profession Services71a804d5e23162b4d1cf0377c3e826996658dade/API1, FF1239791c0d7a55322200c3d9a40d3a577dcaef9b. No native source/schema/image changes.

## Automated evidence

`dotnet build RealmPortal.slnx -c Release --nologo` succeeded. The version-bump build produced one AZFW0108 fallback-restore warning, then succeeded; the subsequent Web build had0warnings/errors. `dotnet test tests/RealmPortal.Native.Tests/RealmPortal.Native.Tests.csproj -c Release --no-build --logger trx --results-directory artifacts/native-final --nologo` used the isolated localhost17831 `realmportal_tests` MySQL: **676 passed,0failed,0skipped**, TRX counters checked. It includes35 profession contract,6 persistence,4 catalog/online guard,255 FF compatibility and3 Store freshness cases. Existing tests account for the remainder.

| Requirement | Evidence |
|---|---|
| Exact native commands,450-only profiles, owner/plan binding | `BoostCommandBindsNumericOwnerGuidProfileAndExactNativePlan`, `RecipeCommandHasFixedAllModeAndPreservesSpecializationByOmission`, `CommandsRejectIntermediateRanksForeignSpecializationsAndMissingPlanBinding` |
| No invented refund/commit; foreign or partial proof stays held | `ReceiptStateUsesCommittedAndUnusedProofRatherThanTransportSuccess`, `UnprovenOrContradictoryOutcomeRetainsHold`, `ReceiptRejectsWrongApiTargetIncarnationProfessionOrPreflightJob` |
| Restart/lost reply recovery and once-only debit | `LostDispatchAcknowledgementResumesByReadAfterRestartAndDebitsExactlyOnce`, `NoChangesReleasesHoldWithoutDebitAndCannotBeChargedByRepeatedRefresh`, `TwoReconciliationProcessesShareADatabaseLeaseAndNeverRedispatch` |
| Explicit policy migration and public data minimization | `LegacyEnabledServicesRequireNewPolicyOptInAndPreserveExistingPricesAcrossRestart`, `NativeCatalogPolicyIsOptInAndPublicProjectionContainsNoOperationalIdentifiers` |
| FF command/date compatibility | `EveryNativeProfileUsesExactRaidRoleSpecAndReservationClass`, `NativeSelectorsDisambiguateJobIdsFromNumericLegacyRequestIds`, `NativeReservationTimestampsAcceptIsoUtcAndUnknownHistoryWithoutInventingDates` |
| Source changes invalidate Store; policy survives | `FingerprintIsOrderIndependentAndChangesWithWorldOrClientData`, `SourceReplacementPreservesAdministrativeEnablementRulesAndPrices` |
| Player auto quote, online eligibility, bounded detail rendering | `OnlineProfessionUsesFixed450AutomaticPriceAndBoundedRecipeDetailsAcrossThemes`, `RapidSpecializationChangesDiscardStaleQuoteAndRecipesRequireExisting450` |
| Admin zero-charge operation and opt-in editor | `AdminProfessionIsAvailableOnlineWithoutReasonAndUsesZeroChargePreview`, `AdminProfessionPolicyRequiresExplicitOptInAndSavesFixed450WithoutChangingPrices` |
| Five languages and public operational-data boundary | `ProfessionSummaryFitsFiveLanguagesAndNeverExposesNativeMetadataToPlayers` |

The five profession Playwright cases pass after final visual corrections. Screenshots cover1440/390, Dalaran/Icecrown/Chronicle and hu/en/de/es/ru. Fixtures use the actual compiled Web and controlled native-shaped HTTP replies; they do not prove a live native mutation. Final locale check:5catalogs,1777keys each,95protected WoW terms. Client bundle builds. Local Compose starts the existing two portal roles healthy, with no native stack.

UI finish review: **ship — scoped Verdict Pass** after restoring visible disclosure markers and removing obsolete unwired-service copy. Documentation extension check preserves DESIGN.md and the design sidecar; no new global design system. Detector ran once and returned an empty finding list.

The integrated browser run exposed a pre-existing Escape/import race in Store item tooltips. A focused regression now holds the positioning-module import until Escape has removed the tooltip; the detached-element guard prevents a late import from breaking the circuit. `StoreItemTooltipRecoversFromFetchFailureAndAdminCatalogOmitsReviewControls` passes with the controlled delay.

Final integrated commands `npm test` and `npm run test:security` passed **85/85** and **9/9**, respectively, with0skipped,0flaky and0unexpected results. JSON reports were parsed and every executed case identity/outcome checked. The earlier failed tooltip regression was corrected before this clean run; failures were not counted as passes.

## Safety and acceptance boundary

Receipt tests assert exact financial post-state, ledger count, immutable target, native request/job bindings and dispatcher read/write counts. They deliberately distinguish queued admission from completion. The native module remains authority for slot/specialization/class/race/faction rules; preview DTO fixtures are not a claim that those native rules were reimplemented by the portal.

Human-login boost/recipes/cancel acceptance on a dedicated character remains the operator's next test. No profession grant, forced logout or real-money purchase was performed by automated verification. Native user-session authorization and public/admin boundaries also retain the existing regression suite. Extra FF history/retry/travel UI is outside this candidate.

Feature remains on `feature/native-professions`, including the existing Store branch dependency. Main integration and versioned Release require user acceptance. Monster deployment uses immutable candidate image digests on the same project/network and preserves native container start times; rollout evidence is kept in the private deployment repository.
