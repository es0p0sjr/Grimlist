# Sync data program

Written on 29 December 2026 from repository evidence and the user's answers. No application code was changed, and no build or test was run, while writing it.

## 1. Program scope

**Goal.** One press of **Sync data** on Windows or Android checks two sources, combines the changes into one review that shows the effect on saved armies, and saves everything with one Apply in one transaction, or changes nothing.

**In scope.** Shared sync service; simpler Manage data and one review on both platforms; Restore; a new data package with official detachment points, dispositions, enhancement costs and an errata checklist; the Data Library work that produces it; a dedicated 40kdc-data importer for units; removal of dead BSData and MFM mirror downloads; tests and documents.

**Not in scope.** The app reading official MFM pages or 40kdc-data directly; background or startup checks; a server, account or telemetry; automatic Apply; automatic rewriting of rules text; rules wording in the new package; a copied or forked BSData source; removing local BSData import; publishing, version changes, commits or pushes by sessions.

**User requirements** are listed as R01 to R32 in section 8.

**Verified facts**

- Compared with 30 official v1.7 pages of 9 December 2026, the packaged catalogue has 8 wrong DP, 14 wrong dispositions and 6 missing names among 335 detachments, and 53 wrong costs and 76 unmatched names among 981 enhancements.
- The official pages carry an official ID for every detachment, disposition, enhancement and update entry.
- The points package is not online yet (404), so the app uses its included copy.
- App repository HEAD: `ebf7bc0beff83b1827eccc12db8584bde950f384`. Data Library HEAD: `989bb1fed0c6224b7b57f8dee591a5b69e8e60e8`. Both on `main` with much uncommitted work.

## 2. Plan decomposition

**Count: three.** This is the smallest count that keeps each boundary safe to audit.

| Plan | Responsibility and deliverables | Inputs | Outputs | Gate | Baseline |
| --- | --- | --- | --- | --- | --- |
| 01 `plan_01_sync_foundation` | Work packages 1 to 4: service, Restore, both frontends, dead route removal | committed repositories | C1 to C5 | separate, prompt 08 | yes, prompt 00: first plan, records Known failures |
| 02 `plan_02_costs_and_errata` | Work packages 5 to 7: extraction, package, stored costs, errata, release candidate | C1 to C4 | C6 to C11, bound package | separate, prompt 09 | no: prompt 01 checks the plan 01 contracts cheaply by searching source |
| 03 `plan_03_units_and_closeout` | Work packages 8 and 9: 40kdc units, integration, documents, acceptance | C2 to C11 | C12, C13, accepted program | folded into prompt 05, which is the same integration run; final audit is prompt 07 | no: prompt 01 checks builder and reader names |

Non-goals of each plan are in its `plan.md`.

**Boundary 01 | 02.** Plan 02 changes stored records and adds a producer in a second Git repository. It needs an accepted service, review and importer contract first. Plan 01 is also a useful release alone. Cost of the split: one extra gate session. Merging would put a user interface change, a storage change and a new package format under one gate, and a data problem would block the finished button.

**Boundary 02 | 03.** Plan 03 has a different completion gate: an outside licence answer. It is also the highest-risk change; the 25 December test changed 9 of 12 army totals. Costs and errata must be publishable and recoverable without it. Cost of the split: one extra gate, already folded into the integration step.

**Rejected alternatives**

- One plan: no accepted checkpoint before storage changes, and the licence question would block everything.
- Two plans (01 with 02): the most widely used contracts would change while their consumers are being built.
- Nine plans, one per work package: about six more gates without a new contract or release boundary. Restore, Windows and Android share one service and are accepted together.
- A separate plan for the Data Library: producer and consumer of the package change together (steps 02 to 06). Separate gates would delay finding format errors.
- A separate close-out plan: it would add a gate over evidence that plan 03 just produced.

## 3. Program architecture

```text
Official MFM pages + /updates ─┐
40kdc-data (pinned, local) ────┤  GrimList.DataLibrary (offline tools)
                               └─> grimlist-data-11e.json ──(user publishes)──> GitHub release `data-points`
                                                                                  │
Wahapedia 11e export ───────────────────────────────┐                             │
                                                    v                             v
Windows SyncWindow / Android MainPage.Sync ──> LibrarySync.CheckAsync (checks, downloads)
        working copy: units -> costs -> Stratagems -> errata checklist
                                                    v
                          LibraryReview.Create (original against finished)
                                                    v  user presses Apply
                          LibraryWorkflow.ApplyAsync -> ArmyStore (one transaction, stale review refused)
```

Rules and parsing stay in Core. The service and package reading are in Application. Both frontends only display and call.

**Edition 10.** Sync changes nothing and points to the tools under Advanced.

## 4. Cross-plan contracts

Compatibility rule for all: names and meaning are fixed after the producer's gate. Later plans may only add optional members. Any other change needs the user's direction.

| ID | Interface | Producer | Consumers | Verification |
| --- | --- | --- | --- | --- |
| C1 | `PointsUpdate.Compose(Dataset current, PublishedPointsRelease release, string origin, CancellationToken)` returns dataset, count, warnings, `ReviewItem`s; changes only units | plan 01 step 01 | plan 02 | `--library-sync-only`, `--published-points-only` |
| C2 | `LibraryReview.Create(LoadedLibrary original, Dataset finished, IReadOnlyList<ArmyList> armies, IReadOnlyList<string> warnings, IReadOnlyList<ReviewItem> needsCheck, SourceInfo? incoming, CancellationToken)` returns `LibraryPreview` with `Summary` (`Counts`, `NeedsCheck`); `ReviewItem(Kind, Faction, Name, Detail)` | plan 01 step 01 | plans 02, 03 (03 adds optional `Causes` on `ArmyImpact`) | `--library-sync-only` |
| C3 | `WahapediaStratagemExport.ReadForSync(byte[] archive, Dataset working, CancellationToken)` returns `Import` (null when nothing to do) and `NeedsCheck`; carried cards keep their source | plan 01 step 02 | plans 02, 03 | `--stratagem-refresh-only`, `--rules-packs-only` |
| C4 | `LibrarySync(IArmyRepository)`: `CheckAsync(IProgress<string>?, CancellationToken)`, `LastCheck()`; `LibrarySyncResult(CheckedAt, Sources, Preview, Message)`; source IDs `grimlist-data`, `wahapedia-stratagems`; states `UpToDate`, `Changes`, `Failed`, `IncludedCopy`, `NotApplicable`; never writes the library | plan 01 step 03 | plans 02, 03 | `--library-sync-only` |
| C5 | `IArmyRepository.LibraryVersions(int limit)`, `LoadLibraryVersion(string id)`; `LibraryWorkflow.PrepareRestoreAsync(string id, CancellationToken)`; deletes nothing | plan 01 step 04 | plan 03 | `--library-sync-only` |
| C6 | `CostSource` on `DetachmentDefinition` and `ReferenceCard`; `OfficialCosts.Apply(...)`, `OfficialCosts.Preserve(before, after)`; `Source` and IDs never change; newer official date wins | plan 02 step 03 | plan 03 | `--data-package-only` |
| C7 | `grimlist-data-11e.json`: `{"FormatVersion":2,"Sha256":...,"Data":...}`, at most 16 MiB, revision `grimlist-data-11e-YYYY.MM.DD.N`; sections `Units`, `Detachments`, `Enhancements`, `Review`, `Warnings`, optional `Errata`, `Datasheets`; format 1 unchanged | plan 02 step 02 | plans 02, 03 | Data Library tests |
| C8 | `DataPackageRelease.AcquireAsync`/`ReadAsync`; `DataPackageUpdate.Compose(Dataset working, DataPackageRelease release, string origin, CancellationToken)`; ignores unknown optional sections | plan 02 step 04 | plan 03 | `--data-package-only` |
| C9 | Fingerprint modes `Words` (at least 8 words) and `Exact`; ASCII-only upper case; same vectors in Python and C# | plan 02 step 05 | plan 02 step 06 | shared vectors |
| C10 | `Errata` row: `Id`, `MfmVersion`, `Date`, `Faction`, `Kind`, `TargetKind`, `TargetId`, `TargetName`, `Field`, `Fingerprint`; no rules or question text | plan 02 step 05 | plan 02 step 06 | no-text check |
| C11 | `Dataset.OfficialChanges`; `OfficialChanges.Status(change, data)` returns `Updated`, `WordingUnavailable`, `Information` or `Unmatched`; `ForObject(data, faction, targetId)` | plan 02 step 06 | plan 02 step 07, plan 03 | `--data-package-only` |
| C12 | `Datasheets` section: `Source` with `Attribution`, `Units`, `Differences`; no ability text; units package only | plan 03 step 02 | plan 03 | Data Library tests |
| C13 | `DatasheetUpdate.Apply(Dataset current, DatasheetSection section, out issues)`; `StatsSource` on `UnitDefinition`; `ProfileSource` and IDs never change | plan 03 step 03 | plan 03 | `--datasheet-package-only` |

## 5. Execution order

**Plan manifest:** 1. `plan_01_sync_foundation` · 2. `plan_02_costs_and_errata` · 3. `plan_03_units_and_closeout`

**Prompt manifest**

| Order | Prompt | Name |
| --- | --- | --- |
| 1 | `plan_01_sync_foundation/prompt-00-baseline.md` | Baseline |
| 2 | `plan_01_sync_foundation/prompt-01-shared-review.md` | Shared review builder and points composition |
| 3 | `plan_01_sync_foundation/prompt-02-stratagem-sync-import.md` | Stratagem import for sync |
| 4 | `plan_01_sync_foundation/prompt-03-sync-service.md` | Shared sync service |
| 5 | `plan_01_sync_foundation/prompt-04-restore-version.md` | Restore a previous version (shared code) |
| 6 | `plan_01_sync_foundation/prompt-05-windows-screens.md` | Windows screens |
| 7 | `plan_01_sync_foundation/prompt-06-android-screens.md` | Android screens |
| 8 | `plan_01_sync_foundation/prompt-07-remove-dead-downloads.md` | Remove dead online downloads |
| 9 | `plan_01_sync_foundation/prompt-08-gate.md` | Plan 01 gate |
| 10 | `plan_02_costs_and_errata/prompt-01-official-extraction.md` | Official costs with official IDs |
| 11 | `plan_02_costs_and_errata/prompt-02-package-format-2.md` | Package format 2 builder |
| 12 | `plan_02_costs_and_errata/prompt-03-cost-storage.md` | Store official costs in the app |
| 13 | `plan_02_costs_and_errata/prompt-04-package-in-sync.md` | Use the new package in sync |
| 14 | `plan_02_costs_and_errata/prompt-05-errata-extraction.md` | Errata checklist in the package |
| 15 | `plan_02_costs_and_errata/prompt-06-errata-in-app.md` | Errata checklist in the shared app code |
| 16 | `plan_02_costs_and_errata/prompt-07-screens-for-changes.md` | Show costs and official changes on both platforms |
| 17 | `plan_02_costs_and_errata/prompt-08-final-package.md` | Fresh official check and final package |
| 18 | `plan_02_costs_and_errata/prompt-09-gate.md` | Plan 02 gate |
| 19 | `plan_03_units_and_closeout/prompt-01-kdc-pin.md` | Choose and pin the 40kdc-data version |
| 20 | `plan_03_units_and_closeout/prompt-02-datasheet-section.md` | Datasheet section and difference report |
| 21 | `plan_03_units_and_closeout/prompt-03-datasheets-in-app.md` | Apply datasheets in the shared app code |
| 22 | `plan_03_units_and_closeout/prompt-04-attribution-and-review.md` | Attribution and unit review on both platforms |
| 23 | `plan_03_units_and_closeout/prompt-05-integration-gate.md` | Integration, real sync and plan 03 gate |
| 24 | `plan_03_units_and_closeout/prompt-06-documentation.md` | Documentation roll-up |
| 25 | `plan_03_units_and_closeout/prompt-07-final-audit.md` | Final acceptance audit |

**Dependencies.** Plan 01 gate → plan 02 step 01. Plan 02 gate → plan 03 step 01. Inside each plan every step depends only on lower numbers (tables in each `plan.md`), so the graph has no cycle. Run the prompts strictly in this order; there is no parallel work.

## 6. Source ownership inventory

Exact paths and actions are in each plan's "Source inventory". Paths used by more than one plan change hands only at a gate:

| Path | Order of ownership |
| --- | --- |
| `src/GrimList.Application/LibrarySync.cs`, `tests/GrimList.Tests/LibrarySyncChecks.cs` | 01 creates; 02 modifies |
| `src/GrimList.Application/LibraryWorkflow.cs` | 01 (compose, restore, dead routes); 02 (local package import); 03 (`ArmyImpact` only) |
| `src/GrimList.Application/GrimList.Application.csproj` | 01 (`InternalsVisibleTo`); 02 (embedded package) |
| `src/GrimList.Application/LibraryReview.cs` | 01 creates; 03 modifies |
| `src/GrimList.Application/LibraryRecoveryVersion.cs` | 01, 02, 03: contract bumps only |
| `src/GrimList.Core/Models.cs`, `src/GrimList.Core/DatasetMerge.cs` | 02 (`CostSource`, `OfficialChanges`); 03 (`StatsSource`) |
| `src/GrimList.Application/DataPackageRelease.cs`, `src/GrimList.Application/DataPackageUpdate.cs`, `GrimList.DataLibrary/scripts/build_data_package.py` | 02 creates; 03 modifies |
| `src/GrimList.Desktop/SyncWindow.xaml`, `src/GrimList.Desktop/SyncWindow.xaml.cs`, `src/GrimList.Desktop/SmokeChecks.LibrarySync.cs`, `src/GrimList.Mobile/MainPage.Sync.cs` | 01 creates; 02, then 03 modify |
| `src/GrimList.Mobile/MainPage.Rules.cs` | 01 (text); 02 (notices) |
| `tests/GrimList.Tests/Program.cs`, `docs/`, `AGENTS.md`, `README.md` | 01, 02, 03 for their own changes; the final roll-up is plan 03 step 06 |

**Uncertain until the step inspects them:** `src/GrimList.Persistence/CatalogueStorage.cs` (02), `src/GrimList.Application/EffectiveDatasheetRecovery.cs` and `src/GrimList.Application/WeaponMetadataRecovery.cs` (03), and which `src/GrimList.Desktop/SmokeChecks*.cs` files name old controls (01).

**Protected:** `.local/`; existing `tests/fixtures/` files; version fields; `deletelater/`; the CSV files in the repository root; `artifacts/database-backups/`; `src/GrimList.Application/Resources/updates/mfm-points.json`; in `GrimList.DataLibrary/`: `preview/`, `baselines/`, `.work/`, `.validation/`, and existing evidence, releases and packages.

## 7. Program acceptance

Decided by the final audit (plan 03 step 07) on 2026-12-29: all 14 accepted. Logs are in `artifacts/sync-evidence/`; names in quotes are checks in `plan-03-regression.log` there.

- [x] A1. One press on either platform checks all sources, with at most one review and one Apply. (01; 03 step 05) **Evidence:** Regression: "Sync combines both sources in one review, applies once, and is then up to date"; `plan-03-gate/windows-live.log`; `plan-03-gate/android/run1.txt` to `run3.txt`.
- [x] A2. Failed, cancelled, offline or stale: the library is unchanged. One failing source is shown, and the other can still be applied. (01; 03 step 05) **Evidence:** `plan-03-gate/` `cancel.log`, `stale.log`, `kill.log`, `sources.log`; regression: "One failing source is shown and does not block the other", "A sync review is refused after another import, and a failed Apply changes nothing".
- [x] A3. "Everything is up to date" appears without Apply when nothing changed. (01) **Evidence:** `plan-03-gate/restore.log` (110 s: up to date, no review); smoke `--library-sync-only` and its up-to-date capture. Not seen on Android.
- [x] A4. The review shows counts by type, army totals before and after, and items needing a check. (01, 02, 03) **Evidence:** `plan-03-gate/import.log`; capture `desktop.png.sync-units-review.png` of step 04; Android captures 03 and 04 of step 04; `plan-03-gate/android/run1.txt`.
- [x] A5. A detachment added in the same sync receives its Stratagems, also from an already installed export revision; one bad match does not block others. (01, 02) **Evidence:** `plan-03-gate/sources.log` and `restore.log` (20 Stratagems from the installed export revision); regression: "The included package corrects the known costs and gives Deathwatch Support its Stratagems", "Sync import lists ambiguous and missing detachments, keeps their cards and source, and updates the rest".
- [x] A6. The 8 DP, 14 disposition and 53 enhancement errors are corrected, or superseded by newer official evidence; unmatched rows are listed and keep their values. (02) **Evidence:** Regression: "The included package corrects the known costs and gives Deathwatch Support its Stratagems", "Rows that do not fit are reported and keep the installed values"; fresh official check in plan 02 step 08.
- [x] A7. Synced costs survive close and reopen; retired detachments are still recognised; a format 1 file still works in installed apps. (02) **Evidence:** `plan-02-gate-final/sequence-full.log`; regression: "Added detachments stay visible, and retired ones stay retired". `mfm-points.json` is unchanged, and the reader of 0.2.43 accepted it at `c44731d` (plan 01 step 00, `--published-points-only`). An installed 0.2.43 app was not run.
- [x] A8. Every `/updates` entry is matched or listed; missing new wording is stated; the checklist has no rules text. (02) **Evidence:** Regression: 870 entries, 217 updated, 363 wording unavailable, 130 information, 160 unmatched; "Only installed text that provably matches clears a wording warning"; Data Library `test_every_entry_is_counted`, `test_official_text_is_refused_in_any_output`.
- [x] A9. Armies keep units and IDs; every changed total is explained; provisional entries are never shown as confirmed; the credit and link are visible. (03) **Evidence:** `plan-03-gate/` `open.log`, `import.log`, `kept.log`; Data Library `test_provisional_and_combat_patrol_units_are_left_out`; credit captures of step 04 on both platforms.
- [x] A10. Restore returns to an earlier version through review and Apply without losing armies. (01; 03 step 05) **Evidence:** `plan-03-gate/restore.log`; regression: "Restore replaces the library, survives reopening, and can be undone with armies unchanged". Applying a restore was not seen on Android.
- [x] A11. The main screen has no technical fields; tools are under Advanced; nothing links to removed BSData repositories; local BSData import works. (01) **Evidence:** Captures `desktop.png.sync-main.png` and Android 06 of step 04; no code opens a BSData address (the source URL box under Advanced only has one as its default text); regression: "A local BSData ZIP previews without saving and then applies points and datasheets".
- [x] A12. New automated tests exist; desktop and Android build; the full regression passes apart from Known failures; anything not run is reported. (03 steps 05, 07) **Evidence:** `LibrarySyncChecks.cs`, `LibraryRestoreChecks.cs`, `DataPackageChecks.cs`, `DatasheetPackageChecks.cs`; `plan-03-gate/build-slnx.log`, `build-mobile.log`; `plan-03-regression.log`: 644 PASS, 1 FAIL, known. Run in parallel segments, not through `Test-Regression.ps1`.
- [x] A13. Documents match the code. (03 step 06) **Evidence:** Label and claim list of step 06; five random entries checked again; one correction in `docs/deployment.md`.
- [x] A14. No session published, uploaded, committed, pushed or changed a version; the units package is not embedded or published without a confirmed licence. (03 step 07) **Evidence:** Reflogs, remote branches and the public release list: nothing after 2026-11-07; version files equal `c44731d`; a scan of all embedded resources finds no 40kdc data. One exception: the two baseline commits (`c44731d`, `5c8ca24`) were made by the agent on the user's one-time authorization (plan 01 step 00).

## 8. Traceability

| ID | Requirement | Owner | Steps and evidence | Integration |
| --- | --- | --- | --- | --- |
| R01 | One **Sync data** button on both platforms, starts at once | 01 | 05, 06: smoke, emulator | 03/05 |
| R02 | Check both sources; continue if one fails | 01 | 03: service checks | 03/05 |
| R03 | Fixed order, one review, one transaction, stale review refused | 01 | 01, 03: service checks | 03/05 |
| R04 | Last check and status per source | 01 | 03, 05, 06 | 03/05 |
| R05 | Up-to-date message without review | 01 | 03 | 03/05 |
| R06 | Offline: keep data, offer a newer included package | 01 | 03; extended in 02/04 | 03/05 |
| R07 | Review content | 01 | 01, 05, 06; extended in 02/07, 03/04 | 03/05 |
| R08 | Stratagems for newly available detachments at the same revision | 01 | 02; real case in 02/04 | 02/09 |
| R09 | One bad detachment match does not block others | 01 | 02 | 02/09 |
| R10 | Restore one of the last 10 versions | 01 | 04, 05, 06 | 03/05 |
| R11 | Technical tools only under Advanced | 01 | 05, 06 | 03/07 |
| R12 | Remove dead downloads and links; keep local import and 10e points | 01 | 07 | 01/08 |
| R13 | Official costs with official IDs, matched by ID and never guessed | 02 | 01 | 02/09 |
| R14 | User approves spelling matches | 02 | 01, 08 | 02/09 |
| R15 | New package file; format 1 stays | 02 | 02, 04 | 02/09 |
| R16 | Cost source stored separately; survives later imports | 02 | 03 | 02/09 |
| R17 | Measured errors corrected; missing detachments added; missing enhancements listed | 02 | 04, 08 | 02/09 |
| R18 | Errata checklist, names and dates only, all entries accounted for | 02 | 05 | 02/09 |
| R19 | App says when official wording changed; clears only on proof | 02 | 06, 07 | 03/05 |
| R20 | One fresh official check; the user publishes | 02 | 08 | 03/07 |
| R21 | Pin 1.6.2 or a proven better 1.6.3 | 03 | 01 | 03/07 |
| R22 | Inclusion rules and full difference list | 03 | 02 | 03/05 |
| R23 | Armies keep units and IDs; totals explained; missing wording shown | 03 | 03, 04, 05 | 03/05 |
| R24 | Equipment prices kept; differences reported | 03 | 02 | 03/05 |
| R25 | Credit "Powered by 40kdc-data" with link | 03 | 04 | 03/07 |
| R26 | Units package separate until the licence is confirmed | 03 | 01, 02, 05, 07 | 03/07 |
| R27 | HTTPS, limits, timeouts, redirects, integrity; no personal details sent | 01 | 03; extended in 02/04, 02/08 | 03/05 |
| R28 | Record the risk of included rules text | 03 | 06 | 03/07 |
| R29 | New automated checks with local fixtures; pinned fixtures unchanged | 01 | 01 to 04; extended in 02/03 to 02/06 and 03/01 to 03/03 | 03/07 |
| R30 | Documents updated with each change | 03 | 06; every step updates its own | 03/07 |
| R31 | Final verification, builds, one real sync per platform | 03 | 05, 07 | 03/07 |
| R32 | Earlier uncommitted work protected; the user commits | 01 | 00; rule in every prompt | 03/07 |

## 9. Risks, decisions, open questions

**Locked decisions** (the user's answers)

- Checks run only on press. Existing **Update data** entries become **Sync data**.
- Sources: official MFM for costs, 40kdc-data for units, Wahapedia for Stratagem wording, `/updates` for the checklist.
- New file `grimlist-data-11e.json` on the existing release tag `data-points`.
- The included app copy holds costs and errata only.
- Sessions make no commits. The user reviews, commits and publishes.
- Android checks use the emulator and the identity `com.grimlist.standalonetest`; no physical phone.

**Design decisions made while planning** (repository evidence, changeable only by the maintenance policy)

- Separate source fields (`CostSource`, `StatsSource`), because recovery and retirement rules identify records by the original source.
- A local BSData import replaces synced datasheets until the next sync, but does not replace newer official prices.
- `ImportWindow` stays as the Windows Advanced window.
- `scripts/Test-StandaloneAndroid.py` and `scripts/Publish-StandaloneAndroidTest.ps1` are not used: the first clears the real app's data, the second deletes older test builds.

**Risks**

| Risk | Severity | Likelihood | Plans | Mitigation | Decision point |
| --- | --- | --- | --- | --- | --- |
| The licence for 40kdc `data/core` stays unclear | high for release | unknown | 03 | units package local only; costs package independent | user, before publishing units |
| The app includes rules text and downloads Wahapedia wording | high (legal) | unknown | all | kept unchanged by the user's decision; recorded | user, before a public release |
| Official costs lost through an overlooked merge path | high | medium | 02 | search for record rebuilds; reimport and reopen checks | 02/09 |
| Unit update breaks equipment choices or totals | high | medium | 03 | keep IDs, options and prices; 12-army comparison | 03/05 |
| Official page layout changes | medium | medium | 02 | saved pages stay usable | 02/08 |
| Full regression exceeds the tool's time limit | medium | medium | all gates | higher limit; otherwise `blocked`, never background | each gate |
| Many official-change warnings cannot be proved | low | high | 02 | accepted; counts reported | none |

**Resolved questions.** All questions from both rounds are answered. Official IDs for detachments and enhancements are confirmed in the saved pages.

**Open, not blocking.** The maintainer's licence answer. Whether 1.6.3 is reachable and better (03/01). The user's spelling approvals (02/01). Whether the app's existing download identifier `GrimList/1.0` should become neutral; the program leaves it unchanged.
