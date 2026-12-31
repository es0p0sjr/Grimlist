# Program state

Statuses: `pending`, `in_progress`, `complete`, `blocked`. Never rewrite completed history.

## Plans

| Plan | Status | Current prompt | Gate evidence | Latest outcome |
| --- | --- | --- | --- | --- |
| `plan_01_sync_foundation` | complete | none; all steps complete | step 08 row in `plan_01_sync_foundation/state.md` | 2026-12-29: gate passed. Both builds pass; full regression 610 PASS, 1 known failure; full desktop smoke stops on known pre-existing failures. C1 to C5 accepted |
| `plan_02_costs_and_errata` | complete | none; all steps complete | step 09 row in `plan_02_costs_and_errata/state.md` | 2026-12-29: gate passed. Both builds pass; regression 634 PASS, 1 known failure; the full desktop smoke stops on known failures. Enhancement costs now also match by exact name. C6 to C11 accepted |
| `plan_03_units_and_closeout` | complete | none; all steps complete | step 05 and 07 rows in `plan_03_units_and_closeout/state.md` | 2026-12-29: final audit accepted all 14 program items. No code changed after the step 05 gate, so its builds, regression (644 PASS, 1 known failure), smoke run and live syncs were reused. C12 and C13 accepted |

## Global handoff

Plans 01 and 02 are complete. Accepted contracts of plan 01, with signatures in `plan_01_sync_foundation/state.md`: C1 `PointsUpdate.Compose`; C2 `LibraryReview.Create`, `ReviewItem`, `LibraryPreview.Summary`; C3 `WahapediaStratagemExport.ReadForSync`; C4 `LibrarySync.CheckAsync`, `LastCheck` and statuses; C5 `LibraryVersions`, `LoadLibraryVersion`, `PrepareRestoreAsync`.

Accepted contracts of plan 02, checked against the source: C6 `OfficialCosts`, `CostSource`; C7 the package file; C8 `DataPackageRelease`, `DataPackageUpdate.Compose` and `ComposeChecklist`; C9 the text fingerprint, `TextFingerprint`; C10 the errata rows; C11 `OfficialChanges`. Signatures are in the source; notes on C8 and C11 are in `plan_02_costs_and_errata/state.md`.

Accepted contracts of plan 03: C12, the `Datasheets` section with its optional `Models` list (`GrimList.DataLibrary/FORMAT.md`), and C13, `DatasheetUpdate.Apply` with `StatsSource` (`src/GrimList.Core/DatasheetUpdate.cs`).

Publishing block: the 40kdc-data licence does not name `data/core`. Nothing with 40kdc unit data may be published, embedded or released until the maintainer confirms the licence and the user says so. The user contacts the maintainer.

Accepted C7 artifact: `grimlist-data-11e-2026.12.29.1`, SHA-256 `817a855827faa02beb82438a44a043655ab62bdae292590d853fe6939e98305c`, 2,091,052 bytes, in `GrimList.DataLibrary/dist/grimlist-data-11e-2026.12.29.1/`, bound in `releases/` and included in the app. Not published. Before publishing, check the memory use and duration of Apply on a real phone: on the emulator, Apply of the included copy with new Stratagems took about 2.5 minutes, and the app used about 780 MB afterwards.

**Program status: complete (2026-12-29).** All 14 acceptance items are decided in `program.md`, section 7. There is no next prompt.

What the user must do next:

1. Review and commit `sync-data-baseline` in both repositories; sessions made no commit after the baseline. Leave out `.claude/settings.local.json`. `GrimList.DataLibrary/dist/` is ignored by Git: keep the folder.
2. Before publishing the costs package, measure memory and duration of Apply on a real phone.
3. To publish it, create the GitHub release `data-points` first. It does not exist publicly, although `PUBLISHING.md` and the locked decision call it existing; both asset addresses answer 404. Then follow the rest of `PUBLISHING.md`.
4. Optional: decide the 19 spelling matches in `GrimList.DataLibrary/compatibility/mfm-name-approvals.json`. None is approved. A decision needs a new package revision.
5. Ask the 40kdc-data maintainer about the licence of `data/core`. Until it is confirmed, the units package stays local.
6. Decide about the included rules text before a public release (`docs/data-and-storage.md`, "Open data risks").

The local units package `grimlist-data-11e-2026.12.29.2` must not be published; the next published package needs a higher revision.

Before a full regression set `GRIMLIST_PDFTOTEXT` to `C:\Program Files\Git\mingw64\bin\pdftotext.exe`. One sequential full run takes more than 10 minutes; `.local/sync-plan02-gate/generate.py` creates the parallel driver, described in the plan 01 step 08 row.

## Known failures

The baseline (plan 01 prompt 00) fills this table. Classifications: `pre-existing`, `environment-gated`, `flaky`.

| Test and exact command | Signature | Classification | Evidence |
| --- | --- | --- | --- |
| None | none | none | 2026-12-29 baseline: both builds, three focused harness runs, Data Library unit tests and master validation all exited 0. The full regression was not run |
| `New source archives bypass an existing enhancement recovery marker`; `dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --rules-packs-only --lf-json` | `Archive evidence was hidden behind cached recovery marker`, `StartupRecoveryChecks.cs:111` | `pre-existing` | 2026-12-29, plan 01 step 02: the test expects zero `HasLibraryCheck` calls, but `EnhancementLibraryRepair.RestoreLibrary` always makes one through `PackagedLibraryRelease.IsActive`. All three files are unchanged since `c44731d`. Found by reading the code; not rerun on the old commit. The baseline did not run this suite. The full regression runs the same check |
| Full desktop smoke, `CheckMenus`; harness, then `dotnet run --project src/GrimList.Desktop/GrimList.Desktop.csproj -- --data-dir <fixtures>/ui --smoke-test <fixtures>/desktop.png` | `Roster menu retained duplicate actions or lost a unique action`, `SmokeChecks.Menus.cs:49` | `pre-existing` | 2026-12-29, plan 01 gate: the check expects no `Battle tracker` entry, but the menu has had it since the first commit. Same failure on `c44731d`. It stops the full smoke run, so later checks do not run |
| Full desktop smoke, new-army flow (hidden behind the row above) | `Name screen missing.`, `SmokeChecks.cs:106` | `pre-existing` | 2026-12-29, plan 01 gate: same failure on `c44731d` in a side-by-side probe. Cause not investigated |
| Full desktop smoke, import windows (hidden behind the rows above) | `A points-only unit needs an explicit missing datasheet message.`, `SmokeChecks.cs:216` | `pre-existing` | 2026-12-29, plan 01 gate: same failure on `c44731d` in the same probe. Cause not investigated. The repair-import and BSData ZIP parts after it are therefore unproven in the smoke run |
| Live sync on the emulator without a DNS option | `Wahapedia Stratagems: Could not be checked. The connection failed.`; `ping: unknown host` | `environment-gated` | 2026-12-29, plan 03 step 05: the DNS server of this PC did not answer plain queries. `-dns-server 1.1.1.1,8.8.8.8` on the emulator command line fixes it |

## Program changes (append only)

| Date | Artifact | Change | Evidence |
| --- | --- | --- | --- |
| 2026-12-29 | Contract C1, `PointsUpdate.Compose` | Optional last parameter `coverage` added by plan 02 step 04; existing calls are unchanged | `src/GrimList.Application/PointsUpdate.cs` |
| 2026-12-29 | Contract C2, `ReviewSummary` | Optional property `Changes` (change lines by kind) added by plan 02 step 07, so that a review group can be opened; existing members and constructor calls are unchanged | `src/GrimList.Application/LibraryReview.cs` |
| 2026-12-29 | Contract C7, accepted artifact | `grimlist-data-11e-2026.12.29.1`, SHA-256 `817a855827faa02beb82438a44a043655ab62bdae292590d853fe6939e98305c`. The format is unchanged | `GrimList.DataLibrary/releases/grimlist-data-11e-2026.12.29.1.json`, plan 02 step 08 |
| 2026-12-29 | `program_state.md`, plan 02 row and Global handoff | The next prompt still named step 02; corrected to step 09 | rows 02 to 08 in `plan_02_costs_and_errata/state.md` |
| 2026-12-29 | Contract C6, `OfficialCosts.Apply` | User decision at the plan 02 gate: an enhancement whose ID is not installed is matched by exact faction, detachment and name, if one row and one card have that name. Signatures are unchanged; no plan 03 prompt needed a correction | `src/GrimList.Core/OfficialCosts.cs`, plan 02 step 09 |
| 2026-12-29 | Contract C12, unit rows | User decision in plan 03 step 02: optional `Models` list (`Name`, `Characteristics`) for units whose models have different statlines; `Characteristics` is then null. `Differences` rows are defined. Pending prompt 03 of plan 03 was corrected | `GrimList.DataLibrary/FORMAT.md`, "Datasheets" |
| 2026-12-29 | Contract C8, `DataPackageRelease` and `DataPackageComposition` | Optional `Datasheets` on both, added by plan 03 step 03; packages without the section are read as before. Unknown fields inside the section are refused | `src/GrimList.Application/DataPackageRelease.cs`, `src/GrimList.Application/DataPackageUpdate.cs` |
| 2026-12-29 | Contract C2, `ArmyImpact`, `LibraryPreview`, `ReviewGroups` | Optional `ArmyImpact.Causes`, new `LibraryPreview.NeedsDatasheetCredit` and `ReviewGroups.Armies`, added by plan 03 step 04; existing constructor calls are unchanged. An added unit is now one review line with its warnings | `src/GrimList.Application/LibraryWorkflow.cs`, `src/GrimList.Application/LibraryReview.cs` |
| 2026-12-29 | Locked decision "existing release tag `data-points`" | Premise corrected by the final audit, decision and address unchanged: GitHub has no public release or tag with this name. The user creates it with the first upload. `docs/deployment.md` now says so; `PUBLISHING.md` is protected and was not changed | public release list and `git ls-remote origin`, 2026-12-29 |
