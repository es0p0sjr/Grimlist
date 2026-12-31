# Changed paths after STEP-17

Compared with `tree-00.txt`. Nothing is staged or committed. The kit is every file in `plans/Erratas/`.

## Only this implementation (47)

App repository: 29

- `src/GrimList.Application/ArmyRuleLibraryRecovery.cs`
- `src/GrimList.Application/ArmySession.cs`
- `src/GrimList.Application/EffectiveDatasheetRecovery.Indexed.cs`
- `src/GrimList.Application/EnhancementLibraryRepair.cs`
- `src/GrimList.Application/EnhancementPresentation.cs`
- `src/GrimList.Application/ErrataReview.cs`
- `src/GrimList.Application/LibraryBootstrap.cs`
- `src/GrimList.Application/OfficialUpdatesClient.cs`
- `src/GrimList.Application/ReferenceLibraryRecovery.cs`
- `src/GrimList.Core/ArmyReferences.cs`
- `src/GrimList.Core/EffectiveUnitState.cs`
- `src/GrimList.Core/EnhancementWeapons.cs`
- `src/GrimList.Core/Enhancements.cs`
- `src/GrimList.Core/OfficialErrata.cs`
- `src/GrimList.Core/OfficialErrataEffects.cs`
- `src/GrimList.Core/OfficialUpdatesPage.cs`
- `src/GrimList.Core/PricingRepair.cs`
- `src/GrimList.Core/RosterExport.cs`
- `src/GrimList.Core/RuleParts.cs`
- `src/GrimList.Core/SpaceMarineArmyRule.cs`
- `src/GrimList.Core/SpaceMarineStratagems.cs`
- `src/GrimList.Core/WarlordRestrictions.cs`
- `src/GrimList.Core/WeaponRules.cs`
- `src/GrimList.Desktop/LineList.cs`
- `src/GrimList.Desktop/MainWindow.EffectiveDatasheet.cs`
- `src/GrimList.Mobile/MainPage.Editor.cs`
- `tests/GrimList.Tests/OfficialErrataChecks.cs`
- `tests/fixtures/official-updates/pages.json`
- `tests/fixtures/official-updates/text-reference-vectors.json`

Data Library repository: 18

- `compatibility/errata-approvals.json`
- `compatibility/errata-newer-sources.json`
- `releases/grimlist-data-11e-2026.12.30.1.json`
- `scripts/build_mfm_points.py`
- `scripts/errata_instructions.py`
- `scripts/errata_ledger.py`
- `scripts/errata_package.py`
- `scripts/errata_targets.py`
- `scripts/errata_wahapedia.py`
- `scripts/review_errata.py`
- `tests/data/official-updates-pages.json`
- `tests/data/text-reference-vectors.json`
- `tests/test_errata_order.py`
- `tests/test_errata_targets.py`
- `tests/test_errata_values.py`
- `tests/test_errata_wording.py`
- `tests/test_official_updates.py`
- `tests/test_review_errata.py`

## Both: your earlier work, changed again by this implementation (64)

App repository: 57

- `AGENTS.md`
- `README.md`
- `docs/android-architecture.md`
- `docs/architecture.md`
- `docs/codebase-structure.md`
- `docs/conventions.md`
- `docs/data-and-storage.md`
- `docs/data-model.md`
- `docs/deployment.md`
- `docs/effective-datasheets.md`
- `docs/glossary.md`
- `docs/interfaces.md`
- `docs/testing.md`
- `docs/user-guide.md`
- `src/GrimList.Application/ArmyCostCauses.cs`
- `src/GrimList.Application/CustodesLibraryUpgrade.cs`
- `src/GrimList.Application/DataPackageRelease.cs`
- `src/GrimList.Application/DataPackageUpdate.cs`
- `src/GrimList.Application/FactionLibrary.Dependencies.cs`
- `src/GrimList.Application/FactionLibrary.cs`
- `src/GrimList.Application/LibraryRecoveryVersion.cs`
- `src/GrimList.Application/LibraryReview.cs`
- `src/GrimList.Application/LibrarySync.cs`
- `src/GrimList.Application/LibraryWorkflow.cs`
- `src/GrimList.Application/OfficialNotices.cs`
- `src/GrimList.Application/Resources/updates/grimlist-data-11e.json`
- `src/GrimList.Core/DatasetMerge.cs`
- `src/GrimList.Core/DetachmentCatalogue.cs`
- `src/GrimList.Core/DetachmentLifecycle.cs`
- `src/GrimList.Core/Models.cs`
- `src/GrimList.Core/OfficialChanges.cs`
- `src/GrimList.Core/OfficialCosts.cs`
- `src/GrimList.Core/ReferenceData.cs`
- `src/GrimList.Core/ReferenceModel.cs`
- `src/GrimList.Core/RulesPacks.cs`
- `src/GrimList.Core/TextFingerprint.cs`
- `src/GrimList.Core/YellowscribeExport.cs`
- `src/GrimList.Desktop/DetachmentSelector.xaml.cs`
- `src/GrimList.Desktop/MainWindow.Enhancements.cs`
- `src/GrimList.Desktop/MainWindow.xaml`
- `src/GrimList.Desktop/MainWindow.xaml.cs`
- `src/GrimList.Desktop/OfficialNotice.cs`
- `src/GrimList.Desktop/RosterPdf.cs`
- `src/GrimList.Desktop/SmokeChecks.LibrarySync.cs`
- `src/GrimList.Desktop/SyncWindow.xaml`
- `src/GrimList.Desktop/SyncWindow.xaml.cs`
- `src/GrimList.Mobile/MainPage.References.cs`
- `src/GrimList.Mobile/MainPage.Rules.cs`
- `src/GrimList.Mobile/MainPage.Sync.cs`
- `src/GrimList.Mobile/MainPage.Unit.cs`
- `src/GrimList.Mobile/Platforms/Android/AndroidRosterPdf.cs`
- `src/GrimList.Mobile/Ui.cs`
- `src/GrimList.Persistence/ArmyStore.cs`
- `tests/GrimList.Tests/DataPackageChecks.cs`
- `tests/GrimList.Tests/LibrarySyncChecks.cs`
- `tests/GrimList.Tests/Program.cs`
- `tests/fixtures/manifest.json`

Data Library repository: 7

- `AGENTS.md`
- `FORMAT.md`
- `README.md`
- `scripts/build_data_package.py`
- `scripts/mfm_errata.py`
- `scripts/text_fingerprint.py`
- `tests/test_data_package.py`

## Only your earlier work (70)

App repository: 54

- `.claude/settings.local.json`
- `docs/development.md`
- `docs/reference-acquisition.md`
- `docs/rules-packs.md`
- `mReferenceClient.cs` (deleted)
- `plans/DataManage/plan_01_sync_foundation/plan.md`
- `plans/DataManage/plan_01_sync_foundation/state.md`
- `plans/DataManage/plan_02_costs_and_errata/plan.md`
- `plans/DataManage/plan_02_costs_and_errata/state.md`
- `plans/DataManage/plan_03_units_and_closeout/plan.md`
- `plans/DataManage/plan_03_units_and_closeout/prompt-03-datasheets-in-app.md`
- `plans/DataManage/plan_03_units_and_closeout/state.md`
- `plans/DataManage/program.md`
- `plans/DataManage/program_state.md`
- `rClient.cs` (deleted)
- `scripts/Test-WeaponRulesAndroid.py`
- `src/GrimList.Application/BootstrapRelease.cs`
- `src/GrimList.Application/BsDataClient.cs`
- `src/GrimList.Application/DatasheetCredit.cs`
- `src/GrimList.Application/GrimList.Application.csproj`
- `src/GrimList.Application/LibraryDownloadClient.cs`
- `src/GrimList.Application/PointsUpdate.cs`
- `src/GrimList.Application/PublishedPointsRelease.cs`
- `src/GrimList.Application/ReferenceRevisionRecovery.cs`
- `src/GrimList.Application/ReleasePackage.cs`
- `src/GrimList.Application/WahapediaStratagemExport.cs`
- `src/GrimList.Application/WeaponMetadataRecovery.cs`
- `src/GrimList.Core/DatasheetUpdate.cs`
- `src/GrimList.Core/ReferenceCatalogueCompatibility.cs`
- `src/GrimList.Core/ReferenceIndex.cs`
- `src/GrimList.Desktop/App.xaml`
- `src/GrimList.Desktop/App.xaml.cs`
- `src/GrimList.Desktop/DatasheetCreditButton.cs`
- `src/GrimList.Desktop/DetachmentSelector.xaml`
- `src/GrimList.Desktop/ImportWindow.xaml`
- `src/GrimList.Desktop/ImportWindow.xaml.cs`
- `src/GrimList.Desktop/PricingRepairWindow.xaml`
- `src/GrimList.Desktop/PricingRepairWindow.xaml.cs`
- `src/GrimList.Desktop/SmokeChecks.cs`
- `src/GrimList.Mobile/MainPage.DataTools.cs`
- `src/GrimList.Mobile/MainPage.Library.cs`
- `src/GrimList.Mobile/MainPage.Menu.cs`
- `src/GrimList.Mobile/MainPage.cs`
- `src/GrimList.Platform/Contracts.cs`
- `tests/GrimList.Tests/AllArmyChecks.cs`
- `tests/GrimList.Tests/BsDataChecks.cs`
- `tests/GrimList.Tests/BsDataNetworkChecks.cs`
- `tests/GrimList.Tests/DatasheetPackageChecks.cs`
- `tests/GrimList.Tests/LibraryRestoreChecks.cs`
- `tests/GrimList.Tests/MfmPointsChecks.cs`
- `tests/GrimList.Tests/RulesPackChecks.cs`
- `tests/GrimList.Tests/StratagemRefreshChecks.cs`
- `tests/fixtures/data-package/fingerprint-vectors.json`
- `tools/GrimList.Data/Program.cs`

Data Library repository: 16

- `compatibility/40kdc-pin.json`
- `compatibility/40kdc-unit-approvals.json`
- `compatibility/mfm-name-approvals.json`
- `releases/grimlist-data-11e-2026.12.29.1.json`
- `reports/40kdc-version-comparison.md`
- `reports/mfm-costs-review.json`
- `reports/mfm-name-approvals.md`
- `scripts/kdc_datasheets.py`
- `scripts/kdc_source.py`
- `scripts/mfm_costs.py`
- `scripts/poll_official_40k.py`
- `tests/data/fingerprint-vectors.json`
- `tests/test_kdc_datasheets.py`
- `tests/test_kdc_source.py`
- `tests/test_mfm_costs.py`
- `tests/test_mfm_errata.py`
