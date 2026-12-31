# Plan 03: Units and close-out

## Scope

Work packages 8 and 9: a dedicated 40kdc-data importer for units, weapons and keywords, then program-wide integration, documentation and acceptance.

Not in scope: publishing the units package, equipment prices, ability texts, conversion of equipment options.

## Findings (verified in the 1.6.2 archive and in source)

- 1,122 units: 106 are Combat Patrol, 3 are marked pre-launch provisional. 1,018 `bsdata` and 1,127 `mfm` references exist.
- `bsdata` references equal the installed source entry IDs, and `mfm` references equal the official IDs, so names are not needed for matching.
- The 25 December test through the BSData importer loaded no Stratagems, changed 9 of 12 army totals and left 2 entries unresolved.
- Startup recovery finds datasheets by the content hash in `ProfileSource`.
- 40kdc marks every equipment option as free. 99 possible price differences are unverified.
- The licence file does not name `data/core`.

## Locked decisions

- Start with 1.6.2; use 1.6.3 only if it brings no new error.
- Update matched units, add new ones, keep the missing ones; list every difference.
- Exclude provisional and Combat Patrol units. Keep the 19 official datasheets.
- Ability names only. Installed texts stay; otherwise "Wording unavailable".
- Installed equipment options, attachment rules and equipment prices stay.
- The units package stays separate and unpublished until the licence is confirmed.
- One real sync on Windows and one on the emulator, with disposable data only.

## Target architecture

Pinned archive → `kdc_source.py` → `kdc_datasheets.py` → local units package → `DataPackageRelease` → `DatasheetUpdate.Apply` (first in the sync order) → costs, Stratagems, errata → one review → Apply.

## Contracts

Consumed: C2 to C11. Produced: C12, C13 (exact text in `plans/DataManage/program.md`, section 4). C2 gets an optional addition: causes per army.

## Data model

- `StatsSource` on units; optional and omitted when empty. No table changes.

## Source inventory

| Path | Action | Step |
| --- | --- | --- |
| `GrimList.DataLibrary/scripts/kdc_source.py`, `GrimList.DataLibrary/tests/test_kdc_source.py`, `GrimList.DataLibrary/compatibility/40kdc-pin.json`, `GrimList.DataLibrary/reports/40kdc-version-comparison.md` | create | 01 |
| `GrimList.DataLibrary/scripts/kdc_datasheets.py`, `GrimList.DataLibrary/tests/test_kdc_datasheets.py`, `GrimList.DataLibrary/dist/units-local/<revision>/` | create | 02 |
| `GrimList.DataLibrary/scripts/build_data_package.py` | modify (handed over by plan 02) | 02 |
| `src/GrimList.Core/DatasheetUpdate.cs`, `tests/GrimList.Tests/DatasheetPackageChecks.cs` | create | 03 |
| `src/GrimList.Core/Models.cs`, `src/GrimList.Core/DatasetMerge.cs`, `src/GrimList.Application/DataPackageRelease.cs`, `src/GrimList.Application/DataPackageUpdate.cs`, `src/GrimList.Application/LibraryRecoveryVersion.cs` | modify (handed over by plan 02) | 03 |
| `src/GrimList.Application/EffectiveDatasheetRecovery.cs`, `src/GrimList.Application/WeaponMetadataRecovery.cs` | modify if needed | 03 |
| `tests/GrimList.Tests/Program.cs` | modify | 03 |
| `src/GrimList.Application/LibraryReview.cs`, `src/GrimList.Application/LibraryWorkflow.cs` (`ArmyImpact`) | modify | 04 |
| `src/GrimList.Desktop/SyncWindow.xaml`, `src/GrimList.Desktop/SyncWindow.xaml.cs`, `src/GrimList.Desktop/MainWindow.EffectiveDatasheet.cs`, `src/GrimList.Desktop/SmokeChecks.LibrarySync.cs`, `src/GrimList.Mobile/MainPage.Sync.cs`, `src/GrimList.Mobile/MainPage.Unit.cs` | modify | 04 |
| `AGENTS.md`, `README.md`, affected files in `docs/`, `GrimList.DataLibrary/README.md`, `GrimList.DataLibrary/FORMAT.md` | modify | 06 |

## Protected paths

`.local/`; `artifacts/database-backups/`; existing `tests/fixtures/` files; version fields; the included `grimlist-data-11e.json`; in `GrimList.DataLibrary/`: `preview/`, `baselines/`, `.work/`, `.validation/`, existing evidence, releases and packages.

## Ordered steps

| Step | Prompt | Depends on | Boundary | Exit evidence |
| --- | --- | --- | --- | --- |
| 01 | `prompt-01-kdc-pin.md` | plan 02 gate | source pinned | comparison report, Data Library tests |
| 02 | `prompt-02-datasheet-section.md` | 01 | units package | `differences.md`, Data Library tests |
| 03 | `prompt-03-datasheets-in-app.md` | 02 | shared app support | `--datasheet-package-only`, `--effective-only` |
| 04 | `prompt-04-attribution-and-review.md` | 03 | display | focused smoke, Android build |
| 05 | `prompt-05-integration-gate.md` | 01 to 04 | integration and plan gate | army comparison, live syncs, full regression, fingerprint |
| 06 | `prompt-06-documentation.md` | 05 | documents | label and claim list |
| 07 | `prompt-07-final-audit.md` | 01 to 06 | final audit | acceptance decision, fingerprint |

The gate is folded into step 05, because it would only repeat the same integration run. Step 06 is separate from step 07, because documents in two repositories are too large to combine safely with acceptance. Size exception: step 04 changes both frontends so that wording stays identical.

## Acceptance checklist

- [x] One 40kdc version is pinned by commit and hash, with a comparison against official values. Evidence: step 01.
- [x] Existing armies keep their units and IDs, and no entry becomes unresolved. Evidence: step 05: `open.log`, `import.log`, `kept.log`.
- [x] Every changed army total has a stated cause. Evidence: step 05: the package changed no total of the 12 armies; `open.log` for the two totals that the included catalogue changes; harness check of the causes.
- [x] Provisional and Combat Patrol units are left out and reported. Evidence: step 02: `differences.md`, 20 provisional and 106 Combat Patrol units left out.
- [x] The 19 official datasheets, equipment prices, options and attachments are kept, and differences are listed. Evidence: step 05: `kept.log`; step 02: `differences.md`.
- [x] The credit and link are visible on both platforms when 40kdc data is used. Evidence: step 04 captures.
- [x] The units package is not embedded or published, and the licence blocker is recorded. Evidence: step 05; `program_state.md`, Global handoff.
- [x] One real sync per platform is recorded, with disposable data. Evidence: step 05: `windows-live.log`, `android/run1.txt` to `run3.txt`.
- [x] Documents match the code. Evidence: step 06: label and claim list in `state.md`.
- [x] The final audit decided every program acceptance item. Evidence: step 07; `plans/DataManage/program.md`, section 7.

## Test strategy

Invented archives in the Data Library, invented packages in the app, then the real local package on a copy of the 12-army backup. The final audit reuses evidence whose files are unchanged.

## Risks

| Risk | Severity | Likelihood | Mitigation |
| --- | --- | --- | --- |
| Changed weapons no longer fit equipment options | high | medium | keep installed names and IDs; list unmatched weapons |
| Startup recovery undoes new stats | high | medium | checked first in step 03; `StatsSource` respected |
| The licence is not confirmed | high for release | unknown | units package stays local; the costs package is independent |
| 1.6.3 cannot be downloaded | low | medium | pin 1.6.2 and say so |
| New units look complete without options | medium | medium | profile warning |

## Traceability

R21: step 01. R22, R24: step 02. R23: steps 03, 05. R25: step 04. R26: steps 02, 05, 07. R28: step 06. R30: step 06. R31: steps 05, 07.
