# Codebase structure

A map of the repository. For how the parts work together, see [architecture.md](architecture.md). Paths are relative to the repository root.

## Top level

| Path | Contents |
| --- | --- |
| `src/` | Application source: seven projects, described below. |
| `tests/` | `GrimList.Tests` console harness and pinned `fixtures/`. See [testing.md](testing.md). |
| `tools/` | Developer tools: data CLI, catalogue bootstrap, performance hosts, reference pipeline. |
| `scripts/` | PowerShell and Python scripts for publishing, verification and resource generation. |
| `data/` | Versioned source data: mission decks, rules packs, catalogue corrections. |
| `samples/` | Three historical Death Guard import files. Required by the full test suite; not current rules. |
| `sync/` | The two files that **Sync data** downloads from the `main` branch on GitHub. A push to `main` publishes them. See [deployment.md](deployment.md#publish-data-for-sync-data). |
| `docs/` | Documentation, release notes and dated evidence. |
| `Icon/` | Application icon source artwork. |
| `GrimList.slnx` | Desktop solution: Core, Application, Platform, Persistence, Platform.Windows, Desktop, Tests, `tools/GrimList.Data`. |
| `GrimList.Mobile.slnx` | Android solution: Core, Application, Platform, Persistence, Mobile. |
| `Directory.Build.props` | Shared compiler settings and the shared release version. |
| `Directory.Build.targets` | Hashes embedded resources into assembly metadata, used to invalidate caches. |
| `Start-GrimList.ps1`, `Start-GrimList.cmd` | Launch Desktop from source against the live `.local` library. |
| `Start-GrimList-QR-Test.cmd` | Alias for the normal launcher. |
| `TODO.txt` | Feature roadmap and acceptance criteria, mainly for the battle tracker. Partly historical. |

`tools/GrimList.Bootstrap`, `tools/GrimList.Performance` and `tools/GrimList.WindowsPerformance` are in neither solution. Build them by project path.

### Not source

| Path | Contents |
| --- | --- |
| `.local/` | Git-ignored. **Live** database, downloaded sources and battles, plus old local evidence. Never delete it wholesale. |
| `artifacts/` | Git-ignored. Build output, installers and release evidence. |
| `0.2.43/` | Git-ignored local delivery folder with installers, instructions and hashes. |
| `GrimList.DataLibrary/` | Git-ignored, separate project for editing library data, with its own Git repository and `AGENTS.md`. |
| `AndroidDetachFixExport/` | Git-ignored exported dataset used by some historical audit commands. |
| `Factions.csv`, `Stratagems.csv`, `Last_update.csv` | Untracked Wahapedia export files. TODO: confirm whether they should stay in the root. |
| `package-lock.json` | Untracked empty stub; there is no `package.json`. TODO: confirm whether it can go. |
| `deletelater/` | Untracked images. TODO: confirm whether it can go. |
| `Open-GrimList-Data-Preview.cmd` | Untracked launcher for the preview in `GrimList.DataLibrary/`. |

## `src/`

### `GrimList.Core`

Pure domain code: .NET only, no UI or SQLite dependency.

| Files | Purpose |
| --- | --- |
| `Models.cs` | Main records, `Dataset.Validate`, `ArmyCalculator`, `UnitCategories`, `DataJson`. |
| `BsData*.cs` | BSData document reading and extraction of armies, profiles, prices, loadouts, rules and detachments. |
| `MfmImporter.cs`, `MfmPoints.cs`, `MfmDetachmentImporter.cs` | Points text parsing, price overlay and detachment tables. |
| `OfficialCosts.cs` | Official detachment and enhancement costs: apply, and preserve across imports. |
| `DatasheetUpdate.cs` | Datasheets of a units package: records, validation, update of matched units and new units. |
| `OfficialChanges.cs`, `TextFingerprint.cs` | The official errata checklist, its status against installed text and errata, the errata of one object, the one-way fingerprints behind it, and the search for a text reference. |
| `OfficialErrata.cs` | The errata layer: records, validation, and exact apply and undo of approved official errata. |
| `OfficialUpdatesPage.cs` | Reads the entries of an official updates page, with the same result as the Data Library. |
| `RuleParts.cs` | Finds, adds and removes a named part of a rule text for the official errata. |
| `OfficialErrataEffects.cs` | Switches off stored effects of a rule that an erratum changes, and the warnings about it. |
| `DatasetMerge.cs`, `ReferenceMerge.cs`, `DatasetChanges.cs`, `RulesPacks.cs` | Merging incoming data, conflicts, change lists and rule overrides. |
| `DetachmentRules.cs`, `MusterRules.cs`, `MusterEffects.cs`, `AlliedRules.cs`, `WarlordRules.cs`, `Enhancements.cs`, `LeaderRules*.cs`, `AssociationRules.cs`, `UnitAvailability.cs` | Army-building rules and validation. |
| `Loadouts.cs`, `LoadoutOptions.cs`, `SelectionComposition.cs` | Equipment selection and model composition. |
| `FormulaPricing.cs`, `WargearPricing.cs`, `PricingRepair.cs` | Conditional prices, equipment prices and missing-price repair. |
| `Effective*.cs`, `RuleEvaluation.cs`, `RuleDependencies.cs`, `CompiledRuleText.cs`, `DatasheetRuleText*.cs` | Conditional rules and derived datasheets. |
| `RosterExport.cs`, `YellowscribeExport.cs` | Text and `.ros` export. |
| `Resources/` | Embedded core stratagems, Space Marine references and the detachment catalogue. |

### `GrimList.Application`

Use cases shared by both frontends.

| Files | Purpose |
| --- | --- |
| `ArmySession*.cs`, `ArmyWorkspace.cs`, `ArmyChanges.cs` | Editing session, undo/redo, change notifications. |
| `LibraryWorkflow.cs`, `LibraryDownloadClient.cs`, `LibrarySourceLinks.cs` | Import, preview, apply and source links. |
| `LibrarySync.cs` | Checks the online sources and returns one combined review. |
| `DataPackageUpdate.cs`, `PointsUpdate.cs`, `LibraryReview.cs` | Data package and points composition on a working copy; the shared review of a finished library, with the groups both review screens show. |
| `ArmyCostCauses.cs` | The costs that changed an army total, as text for the review. |
| `OfficialUpdatesClient.cs` | Downloads official updates pages within fixed limits, for `LibrarySync`. |
| `ErrataReview.cs` | The review lines and count of the official errata. |
| `DatasheetCredit.cs` | Text, link and condition of the 40kdc-data credit, used by both frontends. |
| `OfficialNotices.cs` | The wording of official-change notices for cards, units and detachments, each marked as applied or not, and the warnings about effects that are not calculated. Used by both frontends. |
| `DataPackageRelease.cs`, `PublishedPointsRelease.cs`, `ReleasePackage.cs` | The GrimList data package (format 2), the points package (format 1), and their shared download and safety rules. |
| `OfficialMfmClient.cs`, `WahapediaStratagemExport.cs` | Source downloads: official 10th-edition points and the stratagem export. |
| `BsDataClient.cs`, `MfmMirrorParser.cs`, `StratagemHtmlReader.cs` | Offline readers: saved BSData archives, mirror YAML and stratagem pages. |
| `LibraryBootstrap.cs`, `PackagedLibraryRelease.cs`, `IncludedLibraryRelease.cs`, `BootstrapRelease.cs` | Bundled catalogues. |
| `*Recovery*.cs`, `EnhancementLibraryRepair.cs`, `CustodesLibraryUpgrade.cs` | Source-pinned repair of older libraries. |
| `FactionLibrary*.cs`, `ImportProjection.cs`, `RecoveryProjectionCache.cs` | Rebuildable derived caches. |
| `BattleRecord.cs`, `BattleDiscards.cs`, `BattleExchange.cs`, `BattleExchangeStore.cs`, `BattleQr.cs` | Battle tracking and exchange. |
| `BugReports.cs` | Local bug report packages. |
| `Resources/` | Embedded catalogues, recovery evidence and updates. See [data-model.md](data-model.md#bundled-resources). |

`Resources/effective-datasheets.json.gz` is a build input for `scripts/Build-RecoveryIndex.py`; the project file does not embed it.

### Other source projects

| Project | Key files |
| --- | --- |
| `GrimList.Platform` | `Contracts.cs` holds every platform interface. |
| `GrimList.Persistence` | `ArmyStore.cs`, `CatalogueStorage.cs`, `DatasetStorage.cs`, `LibraryPreservation.cs`. |
| `GrimList.Platform.Windows` | `WindowsSqliteConnection.cs`, `WindowsPdfTextExtractor.cs`, `WindowsServices.cs`. |
| `GrimList.Desktop` | `App.xaml.cs` (entry point), `MainWindow*.cs`, `BattleWindow*.cs`, `SyncWindow` (Manage data and Sync data), `OfficialNotice.cs` (the notice inside rule cards, with its two styles), `LineList.cs` (long review lists without a freeze), `DatasheetCreditButton.cs` (the 40kdc-data credit), `ImportWindow` (Advanced), `ExportWindow`, `RosterPdf.cs`, `SmokeChecks*.cs`. |
| `GrimList.Mobile` | `MauiProgram.cs` (composition), `MobileWorkspace.cs`, `MainPage*.cs`, `BattlePage*.cs`, `Platforms/Android/` (entry point `MainActivity.cs`, SQLite, PDF, file saving). |

## `tools/`

| Path | Purpose |
| --- | --- |
| `GrimList.Data` | Data inspection, export and repair CLI. See [interfaces.md](interfaces.md#data-cli). |
| `GrimList.Bootstrap` | Builds and validates bundled catalogue resources. |
| `GrimList.Performance` | Shared-command performance harness. See its [README](../tools/GrimList.Performance/README.md). |
| `GrimList.WindowsPerformance` | WPF performance host. |
| `reference_acquisition/` | Python pipeline that acquires, parses and matches reference rules. See [reference-acquisition.md](reference-acquisition.md). |
| `reference_audit/` | Offline diagnostic audit of reference coverage. See its [README](../tools/reference_audit/README.txt). |
| `qr_reference/` | Independent QR implementation used as a test oracle, with its license. |

## `scripts/`

| Group | Scripts |
| --- | --- |
| Test | `Test-Regression.ps1`, `Test-ReferenceFixtures.ps1`, `Test-BundledEnhancements.ps1`, `Test-BuildRetention.ps1` |
| Publish | `Publish-StandaloneAndroid.ps1`, `Publish-StandaloneAndroidTest.ps1`, `Publish-StandaloneWindows.ps1`, `Build-WindowsInstaller.py`, `Complete-Build.ps1` |
| Publish data | `update_sync_data.py` prepares the files in `sync/`; `test_update_sync_data.py` has its tests |
| Verify a package | `Verify-AndroidRelease.py`, `check_android_startup.py`, `Test-StandaloneAndroid.py`, `Test-WindowsInstaller.py`, `Test-WindowsInstallerUi.ps1`, `Test-StandaloneWindows.ps1` |
| Verify exports | `check_pdf_exports.py`, `check_yellowscribe_export.py` |
| Generate resources | `Build-IncludedLibrary.py`, `Build-RecoveryIndex.py`, `Build-CustodesUpgrade.py`, `Build-DetachmentCatalogueRepair.py`, `Build-SpaceMarineArmyRule.py`, `Build-SpaceMarineStratagems.py`, `Build-AppIcons.ps1`, `build_core_stratagems.py`, `build_enhancement_recovery.py`, `Collect-PrimaryMissions.py`, `Collect-SecondaryMissions.py`, `Acquire-ReferenceSources.ps1` |
| Performance | `Measure-*.py`, `Summarize-*.py`, `Check-AndroidPerformanceApp.py` |
| Android feature checks | The remaining `Test-*Android.py` scripts |
| Diagnosis | `trace_attachment_source.py` |

## `docs/`

The maintained set is listed in the documentation index of [AGENTS.md](../AGENTS.md). The rest is context:

- `docs/distribution/`: release notes and installer documentation.
- `docs/performance/`, `docs/history/` and most `docs/*.txt`: dated investigations and measurements.
- `docs/runbooks/`: phone installation and fixture verification steps.
- `docs/design/`: requirements and reference images.

Treat dated files as evidence for their date, not as current behavior.
