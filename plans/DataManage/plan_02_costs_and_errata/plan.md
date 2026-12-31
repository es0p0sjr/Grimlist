# Plan 02: Costs and errata

## Scope

Work packages 5 to 7: complete official costs in the Data Library, app support for the new package, and the errata checklist.

Not in scope: unit profiles, weapons and keywords from 40kdc-data; publishing; rules wording.

## Findings (verified in saved pages and source)

- The rendered points pages have no IDs, but the streamed page data gives an official UUID for each detachment, disposition and enhancement.
- 335 detachments: 8 wrong DP, 14 wrong dispositions, 6 not found by name. 981 enhancements: 53 wrong costs, 76 unmatched. 870 update entries: 740 errata, 130 FAQ.
- FAQ headings contain the question text, so they cannot be stored.
- `DatasetMerge` and `DetachmentCatalogue` replace whole records and would drop official costs.
- `DetachmentLifecycle` and `EnhancementLibraryRepair` depend on `Source`, so cost provenance needs its own field.
- Marine chapters share detachment IDs with Space Marines, so inheriting costs by ID is exact.
- "Deathwatch Support" is missing for five Space Marine factions. The included Stratagem export has 4 rows for it.

## Locked decisions

- Official MFM values win. 40kdc-data is a cross-check only.
- The user approves each spelling-only match. Until then the installed value stays and the row is listed.
- Missing detachments are added with official IDs. Missing enhancements are only listed.
- New file `grimlist-data-11e.json` on the existing `data-points` release tag. `mfm-points.json` (format 1) stays available, and the app keeps its reader under Advanced.
- The errata checklist holds names, dates and one-way fingerprints. A warning clears only when installed text provably matches; otherwise it stays.
- Development uses saved pages. One fresh official check happens in step 08.
- The app includes a copy of the costs and errata package. The user publishes.

## Target architecture

Saved official pages → `mfm_costs.py`, `mfm_errata.py` → `build_data_package.py` → `grimlist-data-11e.json` → `DataPackageRelease` → `DataPackageUpdate.Compose` (C1 + C6 + C11) → Stratagems (C3) → review (C2) → Apply.

## Contracts

Consumed: C1, C2, C3, C4. Produced: C6 to C11 (exact text in `plans/DataManage/program.md`, section 4).

## Data model

- `CostSource` on detachments and reference cards; `OfficialChanges` on the dataset. All optional and omitted when empty, so older snapshots stay readable. No table changes.

## Source inventory

| Path | Action | Step |
| --- | --- | --- |
| `GrimList.DataLibrary/scripts/mfm_costs.py`, `GrimList.DataLibrary/tests/test_mfm_costs.py`, `GrimList.DataLibrary/compatibility/mfm-name-approvals.json`, `GrimList.DataLibrary/reports/mfm-name-approvals.md` | create | 01 |
| `GrimList.DataLibrary/scripts/build_data_package.py`, `GrimList.DataLibrary/tests/test_data_package.py` | create, then modify | 02, 05 |
| `GrimList.DataLibrary/scripts/build_mfm_points.py` | modify only if output stays identical | 02 |
| `src/GrimList.Core/OfficialCosts.cs` | create | 03 |
| `src/GrimList.Core/Models.cs`, `src/GrimList.Core/DatasetMerge.cs`, `src/GrimList.Application/FactionLibrary.Header.cs`, `src/GrimList.Application/FactionLibrary.Dependencies.cs`, `src/GrimList.Application/LibraryRecoveryVersion.cs` | modify | 03, 06 |
| `src/GrimList.Core/DetachmentCatalogue.cs` | modify | 03 |
| `src/GrimList.Application/DataPackageRelease.cs`, `src/GrimList.Application/DataPackageUpdate.cs` | create, then modify | 04, 06 |
| `src/GrimList.Application/LibrarySync.cs`, `src/GrimList.Application/LibraryWorkflow.cs`, `src/GrimList.Application/GrimList.Application.csproj` | modify (handed over by plan 01) | 04, 06 |
| `src/GrimList.Application/PublishedPointsRelease.cs` | modify (shared download code) | 04 |
| `src/GrimList.Application/Resources/updates/grimlist-data-11e.json` | create, then replace | 04, 06, 08 |
| `GrimList.DataLibrary/scripts/mfm_errata.py`, `GrimList.DataLibrary/scripts/text_fingerprint.py`, `GrimList.DataLibrary/tests/test_mfm_errata.py`, `GrimList.DataLibrary/tests/data/fingerprint-vectors.json` | create | 05 |
| `src/GrimList.Core/OfficialChanges.cs`, `src/GrimList.Core/TextFingerprint.cs`, `tests/fixtures/data-package/fingerprint-vectors.json` | create | 06 |
| `src/GrimList.Persistence/CatalogueStorage.cs` | modify if needed | 06 |
| `src/GrimList.Desktop/SyncWindow.xaml`, `src/GrimList.Desktop/SyncWindow.xaml.cs`, `src/GrimList.Desktop/MainWindow.References.cs`, `src/GrimList.Desktop/RuleReferenceWindow.xaml.cs`, `src/GrimList.Desktop/SmokeChecks.LibrarySync.cs`, `src/GrimList.Mobile/MainPage.Sync.cs`, `src/GrimList.Mobile/MainPage.References.cs`, `src/GrimList.Mobile/MainPage.Rules.cs` | modify | 07 |
| `tests/GrimList.Tests/DataPackageChecks.cs` | create | 03, then 04, 06, 08 |
| `tests/GrimList.Tests/LibrarySyncChecks.cs`, `tests/GrimList.Tests/Program.cs` | modify | 03, 04, 06 |
| `GrimList.DataLibrary/dist/<revision>/`, `GrimList.DataLibrary/releases/<revision>.json` | create | 08 |

## Protected paths

`.local/`; existing `tests/fixtures/` files; version fields; in `GrimList.DataLibrary/`: `preview/`, `baselines/`, `.work/`, `.validation/`, existing evidence, releases and packages.

## Ordered steps

| Step | Prompt | Depends on | Boundary | Exit evidence |
| --- | --- | --- | --- | --- |
| 01 | `prompt-01-official-extraction.md` | plan 01 gate | official rows matched | Data Library tests, review file |
| 02 | `prompt-02-package-format-2.md` | 01 | package format | draft package, `review.md` |
| 03 | `prompt-03-cost-storage.md` | 02 | stored costs | `--data-package-only`, `--detachments-only`, `--stats-retirement-only` |
| 04 | `prompt-04-package-in-sync.md` | 02, 03 | app reads package | `--data-package-only`, `--library-sync-only` |
| 05 | `prompt-05-errata-extraction.md` | 02, 04 | errata section | Data Library tests, draft package |
| 06 | `prompt-06-errata-in-app.md` | 04, 05 | stored checklist | `--data-package-only`, `--factions-only` |
| 07 | `prompt-07-screens-for-changes.md` | 06 | display | focused smoke, Android build |
| 08 | `prompt-08-final-package.md` | 01 to 07 | release candidate | live check result, bound package |
| 09 | `prompt-09-gate.md` | 01 to 08 | gate | full regression, fingerprint |

Size exceptions: step 07 changes both frontends, so the wording stays identical. Step 04 is long because the package's safety rules must travel with it.

## Acceptance checklist

- [x] The 8 DP, 14 disposition and 53 enhancement errors are corrected, or superseded with newer official evidence. Evidence: `KnownPoints`, `KnownDispositions` and `KnownEnhancements` in the check "The included package corrects the known costs and gives Deathwatch Support its Stratagems", final regression.
- [x] Unmatched official entries are listed and keep their installed values. Evidence: "Rows that do not fit are reported and keep the installed values" and the included package check.
- [x] Only approved spelling matches are used. Evidence: 0 of 19 spelling matches approved; the included package check confirms that two unapproved ones keep their installed value; "another spelling" in the name fallback check.
- [x] Deathwatch Support exists in five factions and has its Stratagems from the already installed export. Evidence: the included package check: five factions, four Wahapedia Stratagems each.
- [x] Official costs survive close and reopen, a later local BSData import, and the bundled supplement. Evidence: `artifacts/sync-evidence/plan-02-gate-final/sequence-full.log` and `sequence-subset.log`; "Local BSData reimports and the older supplement keep official costs, also after reopening"; "A bundled detachment supplement refreshes a definition without its official cost".
- [x] Retired detachments are still recognised after a cost update. Evidence: "Added detachments stay visible, and retired ones stay retired".
- [x] Format 1 is still built, and the app still reads it. Evidence: Data Library tests (step 02 rebuilt format 1); `plan-02-gate-final/sequence-subset.log`: the published format 1 file previews and applies with 1,625 price changes.
- [x] Every `/updates` entry is matched or listed as unmatched, and the package has no rules text. Evidence: 870 of 870 entries, of which 160 `Unmatched`, in the included package check; Data Library no-text tests; the 20 longest package strings are generated review messages, at most 208 characters.
- [x] The app says when official wording changed but is not available, and stops saying so when the installed text matches. Evidence: "Only installed text that provably matches clears a wording warning"; desktop smoke `--library-sync-only`, which clears a Stratagem notice by new wording.
- [x] A bound release candidate, review report and publishing instructions exist. Evidence: `GrimList.DataLibrary/dist/grimlist-data-11e-2026.12.29.1/` (package, `review.md`, `PUBLISHING.md`), bound in `releases/`; same SHA-256 as the included file.
- [x] Data Library tests, both builds and the full regression pass, apart from Known failures. Evidence: step 09 row in `state.md`.

## Test strategy

Synthetic pages in the Data Library; synthetic datasets and HTTP fixtures in the app; one check of the real included package against the packaged library; shared fingerprint vectors for both languages.

## Risks

| Risk | Severity | Likelihood | Mitigation |
| --- | --- | --- | --- |
| Official page layout changes | medium | medium | strict parser, saved pages stay usable |
| An unseen path drops official costs | high | medium | search for record rebuilds; reimport checks |
| Python and C# fingerprints differ | medium | medium | shared vectors, ASCII-only case rule |
| Many unproved warnings remain | low | high | accepted by the user; counts are reported |
| Rules wording leaks into the package | high | low | automatic check and gate review |

## Traceability

R06, R15: steps 02, 04. R13, R14: steps 01, 08. R16: step 03. R17: steps 04, 08. R18: step 05. R19: steps 06, 07. R20: step 08. R07, R08, R27: extended in steps 04 and 07.
