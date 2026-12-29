# Plan 01: Sync foundation

## Scope

Work packages 1 to 4: shared sync service, Restore, Windows screens, Android screens, and removal of dead downloads. It uses the existing points package (`mfm-points.json`, format 1).

Not in scope: detachment and enhancement costs, errata, 40kdc-data, publishing.

## Findings (verified in source)

- `LibraryWorkflow.Prepare` and `PreparePublishedPointsAsync` each load the library, so two sources cannot share one review.
- `ArmyStore` already refuses a stale review through its library revision and applies in one transaction.
- The Wahapedia importer returns the old pack for an equal revision, and throws on one ambiguous or missing detachment.
- `RulesPacks.Apply` stamps the new pack's source on every card, including carried-over cards.
- Old library versions stay in `sources` and `dataset_snapshots`; nothing deletes them.
- Writes to `settings` keys other than `active_source` do not change the library revision.
- The online points file currently returns 404; the app uses its included copy.

## Locked decisions

- A check runs only when the user presses **Sync data**. Existing **Update data** entries are renamed and start at once.
- A 10th-edition library is not changed by Sync. Its tools live under Advanced; its BSData download is removed.
- Restore offers the 10 most recent earlier versions and deletes nothing.
- Manual Wahapedia import keeps its strict behaviour. Only sync tolerates single bad matches.
- `ImportWindow` stays as the Windows Advanced window, because smoke checks depend on its controls.

## Target architecture

`SyncWindow` / `MainPage.Sync` → `LibrarySync.CheckAsync` → compose points (C1) → compose Stratagems (C3) → review (C2) → user → `LibraryWorkflow.ApplyAsync` → `ArmyStore` transaction. Restore uses C5 → C2 → the same Apply.

## Contracts

Produced: C1, C2, C3, C4, C5 (exact text in `plans/DataManage/program.md`, section 4). Consumed: none.

## Data model

- `settings` key `library_sync_status` (JSON: time and source statuses). Additive; older apps ignore it.
- Rules-pack cards may carry an earlier source from the same provider. No table changes.

## Source inventory

| Path | Action | Step |
| --- | --- | --- |
| `src/GrimList.Application/PointsUpdate.cs`, `src/GrimList.Application/LibraryReview.cs` | create | 01 |
| `src/GrimList.Application/LibraryWorkflow.cs` | modify | 01, 04, 07 |
| `src/GrimList.Application/WahapediaStratagemExport.cs`, `src/GrimList.Core/RulesPacks.cs` | modify | 02 |
| `src/GrimList.Application/LibraryRecoveryVersion.cs` | modify if needed | 02 |
| `src/GrimList.Application/LibrarySync.cs` | create | 03 |
| `src/GrimList.Platform/Contracts.cs`, `src/GrimList.Persistence/ArmyStore.cs` | modify | 03, 04 |
| `src/GrimList.Desktop/SyncWindow.xaml`, `src/GrimList.Desktop/SyncWindow.xaml.cs`, `src/GrimList.Desktop/SmokeChecks.LibrarySync.cs` | create | 05 |
| `src/GrimList.Desktop/MainWindow.xaml`, `src/GrimList.Desktop/MainWindow.xaml.cs`, affected `src/GrimList.Desktop/SmokeChecks*.cs` | modify | 05 |
| `src/GrimList.Application/GrimList.Application.csproj` | modify (`InternalsVisibleTo`) | 05 |
| `src/GrimList.Core/ReferenceCatalogueCompatibility.cs`, `src/GrimList.Core/ReferenceIndex.cs` | modify (text) | 05 |
| `src/GrimList.Mobile/MainPage.Sync.cs` | create | 06 |
| `src/GrimList.Mobile/MainPage.Library.cs` | modify | 06, 07 |
| `src/GrimList.Mobile/MainPage.Menu.cs`, `src/GrimList.Mobile/MainPage.Rules.cs`, `src/GrimList.Mobile/MobileWorkspace.cs` | modify | 06 |
| `src/GrimList.Application/MfmMirrorClient.cs`, `src/GrimList.Application/StratagemReferenceClient.cs` | delete | 07 |
| `src/GrimList.Application/BsDataClient.cs`, `src/GrimList.Application/LibraryDownloadClient.cs` | modify | 07 |
| `src/GrimList.Desktop/ImportWindow.xaml`, `src/GrimList.Desktop/ImportWindow.xaml.cs`, `src/GrimList.Desktop/PricingRepairWindow.xaml.cs`, `src/GrimList.Mobile/MainPage.DataTools.cs`, `tools/GrimList.Data/Program.cs` | modify | 07 |
| `tests/GrimList.Tests/LibrarySyncChecks.cs`, `tests/GrimList.Tests/LibraryRestoreChecks.cs` | create | 01, 04 |
| `tests/GrimList.Tests/Program.cs`, `tests/GrimList.Tests/StratagemRefreshChecks.cs`, `tests/GrimList.Tests/BsDataNetworkChecks.cs`, `tests/GrimList.Tests/MfmPointsChecks.cs` | modify | 01, 02, 07 |

## Protected paths

`.local/`, existing `tests/fixtures/` files, version fields, `GrimList.DataLibrary/`, `deletelater/`, and the CSV files in the repository root.

## Ordered steps

| Step | Prompt | Depends on | Boundary | Exit evidence |
| --- | --- | --- | --- | --- |
| 00 | `prompt-00-baseline.md` | none | read-only readiness | branches, builds, Known failures |
| 01 | `prompt-01-shared-review.md` | 00 | compose and review split | `--library-sync-only`, `--published-points-only`, `--reference-conflicts-only` |
| 02 | `prompt-02-stratagem-sync-import.md` | 01 | importer sync mode | `--stratagem-refresh-only`, `--rules-packs-only` |
| 03 | `prompt-03-sync-service.md` | 01, 02 | sync service | `--library-sync-only`, `--import-storage-only` |
| 04 | `prompt-04-restore-version.md` | 01 (runs after 03) | restore | `--library-sync-only`, `--startup-only` |
| 05 | `prompt-05-windows-screens.md` | 03, 04 | Windows UI | build and focused smoke |
| 06 | `prompt-06-android-screens.md` | 05 | Android UI | Android build and emulator walk-through |
| 07 | `prompt-07-remove-dead-downloads.md` | 05, 06 | dead routes | import checks, all builds |
| 08 | `prompt-08-gate.md` | 01 to 07 | gate | full regression, smoke, fingerprint |

Size exceptions: step 07 edits more than eight files, because one dead route has callers on both platforms and in tools.

## Acceptance checklist

- [ ] One press on either platform checks both sources, with at most one review and one Apply.
- [ ] A failed, cancelled or offline sync, a failed Apply, and a stale review leave the library unchanged.
- [ ] One failing source is shown, and the other stays applicable.
- [ ] Nothing changed shows "Everything is up to date" without Apply.
- [ ] The review shows counts by type, army totals before and after, and items to check.
- [ ] A detachment with no Stratagem scope receives its Stratagems from an already installed export revision.
- [ ] One ambiguous or missing detachment does not block the others.
- [ ] Restore returns to an earlier version through review and Apply, and armies are kept.
- [ ] Main screens show no provider, layer, version, date or source field; those tools are under Advanced.
- [ ] No button, link or download uses the removed BSData repositories; local BSData import works.
- [ ] Desktop and Android builds and the full regression pass, apart from Known failures.

## Test strategy

Pure composition and importer checks first, then service checks over a fixture HTTP handler and disposable stores, then UI smoke. The full regression runs once, at the gate.

## Risks

| Risk | Severity | Likelihood | Mitigation |
| --- | --- | --- | --- |
| Extracting the review builder changes current imports | high | medium | existing checks must pass unmodified in step 01 |
| Pack registration rejects carried cards | medium | medium | explicit carry-over checks in step 02 |
| Restoring detaches roster entries | high | low | entry-ID checks in step 04 |
| Smoke checks depend on old controls | medium | high | keep `ImportWindow` and its names |

## Traceability

R01, R04, R07, R11: steps 03, 05, 06. R02, R03, R05, R06: steps 01, 03. R08, R09: step 02. R10: steps 04 to 06. R12: step 07. R27: step 03. R32: step 00.
