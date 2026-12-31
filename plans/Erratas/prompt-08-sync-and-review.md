# STEP-08: Apply errata during Sync data

## 1. Identity and objective

Kit: `plans/Erratas`. Type: Implementation step. Implement this step now. Do not write another plan.

Read the package section and apply the errata in the existing review and Apply.

- **Included:** package reading, order in Sync data, local package import, review lines.
- **Not included:** wording downloads, other import paths, recovery, screens' layout.

**Maintenance policy**

- Correct a still-pending prompt only when repository evidence makes it incorrect or unexecutable. Record the change in `state.md` and report it to the user.
- Never edit a completed prompt retroactively.
- If evidence conflicts with a locked decision, scope, destructive behavior, public contract, material user choice, or safe execution order, stop and request direction.

**Command rule**

- Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish.
- If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts and decisions are authoritative. Read `plans/Erratas/plan.md` only if they conflict with the repository.

- **Package section (CON-05).** `Data.Corrections = {Format: 1, Errata: [{Page, EntryId, Version, Published, Heading, Instructions}]}`, optional. It is complete and in the order of application: oldest first, then page order. An erratum is identified by `Page` and `EntryId`. A missing erratum is withdrawn. A missing *section* leaves the installed layer unchanged.
- **App layer (CON-06).** `Dataset.Errata` is an optional `ErrataLayer(Revision, Errata, Originals, Texts)`, left out of JSON when null. `Errata` holds every erratum with `State` (`Applied`, `AlreadyCorrect`, `WaitingForWording`, `DoesNotFit`) and `Reason`.
- `OfficialErrata.Remove(Dataset)` restores the originals and returns a library without a layer. `OfficialErrata.Apply(Dataset, ErrataLayer)` returns the corrected library. `Remove(Apply(x)) == x`. Repeated use gives the same content.
- Order, last wins: datasheets, MFM points and costs, Wahapedia Stratagems, official errata, then the checklist (`ComposeChecklist`).
- At the start of the composition use `OfficialErrata.Remove`. At the end apply: the new package's errata if the package is newer, otherwise the installed layer's errata again. A package without the section leaves the installed layer.
- One preview and one **Apply**. Cancel, a failed download or an error leaves the library unchanged. Sync data never writes the library itself.
- A second sync without new data reports no change. Compare finished libraries, not intermediate ones.
- The review shows a new kind, `Official errata`: target, old value, new value and official date, for example `Autarch: OC 1 → 2 (official erratum of 2026-12-09)`. Also show: withdrawn errata (`original restored`), errata that do not fit (in the needs-check list, with the reason), and new source text under an applied erratum. Copies of one rule are one line with a count.
- An erratum must not appear a second time as a general `Datasheets` change.
- Saved armies keep units and selections. Changed totals or validity appear in the affected armies, as today.
- A local package file (Advanced) takes the same path without any extra download.
- `DataPackageRelease` ignores unknown sections; `Corrections` itself refuses unknown members, like `DatasheetSection`.
- Tests use disposable data directories and invented text. New fixtures get their SHA-256 in `tests/fixtures/manifest.json`; existing fixtures never change.

## 3. Required reading

- `AGENTS.md`: app repository rules.
- `src/GrimList.Core/OfficialErrata.cs`: from STEP-07.
- `src/GrimList.Application/DataPackageRelease.cs`: optional sections and `Validate`.
- `src/GrimList.Application/DataPackageUpdate.cs`: `Compose`, `ComposeDatasheets`, `ComposeChecklist`.
- `src/GrimList.Application/LibrarySync.cs`: `RunAsync`.
- `src/GrimList.Application/LibraryReview.cs`: `ReviewKinds`, `Compare`, `Create`, `ReviewGroups`.
- `src/GrimList.Application/LibraryWorkflow.cs`: only `PrepareDataPackage`.
- `tests/GrimList.Tests/LibrarySyncChecks.cs`: local HTTP fixtures.
- `docs/data-and-storage.md`: section GrimList data package.
- `plans/Erratas/state.md`: only the rows of STEP-07 and STEP-08, Current handoff, and Known failures.

Read only the named parts of large files. Follow a call into another file only when needed.

## 4. Preconditions

- STEP-07 is `complete` in `plans/Erratas/state.md`, and its output exists: `OfficialErrata`, `--official-errata-only`.
- If a condition fails, stop, change no source file, and report it.

## 5. Initial actions

1. Run `git status --short` in both repositories. Keep all existing changes; most belong to the user.
2. Check that the named outputs of earlier steps exist and pass their focused check if in doubt.
3. Set only STEP-08 to `in_progress`.

## 6. Concrete work

1. Read and validate `Corrections` in `DataPackageRelease`.
2. Add `ComposeErrata` to `DataPackageUpdate` and use it in `LibrarySync` and `PrepareDataPackage` in the order above.
3. Before a unit is changed, store its recovered evidence as `ComposeDatasheets` does, and only for units that change. A unit without a real change stays the same object.
4. Add the review lines to `LibraryReview`; both frontends already show `ReviewGroups`.
5. Extend `OfficialErrataChecks.cs`: first sync, second sync without change, withdrawal, missing section, older package, cancel, failed package download, offline, new datasheet under an erratum, Stratagem update in the same sync, prices unchanged, a saved army before and after.

## 7. Focused verification

PowerShell, from the app repository root:

```powershell
dotnet build GrimList.slnx -m:1 -nr:false
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --official-errata-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --library-sync-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --data-package-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --datasheet-package-only --lf-json
```

- Expected: all pass; earlier counts were 26, 21 and 9 for the last three.
- Compare each failure with Known failures first. Report exactly what ran and what did not.

## 8. Documentation sync

`docs/data-and-storage.md`, `docs/architecture.md` (sync order).

## 9. Forbidden paths

- `.local/` (live user data); only new folders in `.local/tests/` or `.local/sync-*` are allowed
- existing files in `tests/fixtures/`; only `manifest.json` may get new rows
- `GrimList.DataLibrary/`: `preview/`, `baselines/`, `evidence/`, `.validation/`, existing files in `.work/` (except `.work/errata-review/`), `dist/` and `releases/`
- `plans/DataManage/`, completed prompts, `Directory.Build.props`, version fields, `.claude/settings.local.json`
- `scripts/Test-StandaloneAndroid.py` and `scripts/Publish-StandaloneAndroidTest.ps1` must not be run: they clear app data or delete older builds
- no commit, push, stash, reset, checkout, clean, publish or upload; no destructive command
- `GrimList.DataLibrary/`
- `src/GrimList.Application/Resources/updates/`

## 10. Exit, state, and handoff

- An invented package applies value errata through Sync data with one review and one Apply.
- Set the STEP-08 row to `complete` or `blocked`, with changed paths and each command with its result. Never rewrite the row of a completed step.
- Replace Current handoff (150 words at most): result, facts the next step needs, open problems, and the next prompt, `prompt-09-merge-and-recovery.md`.

## 11. Final response

Report the outcome, changed files, commands with results, risks or blockers, state changes, and every pending prompt you changed. Do not claim that later steps are done.
