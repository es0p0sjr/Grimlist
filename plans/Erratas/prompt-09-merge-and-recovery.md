# STEP-09: Protect errata in every other library path

## 1. Identity and objective

Kit: `plans/Erratas`. Type: Implementation step. Implement this step now. Do not write another plan.

Keep applied errata correct through imports, repairs, new packaged catalogues, restarts and restores.

- **Included:** merges, persisted and displayed recovery, packaged catalogue, restore, faction loading, export.
- **Not included:** new instruction types and screens.

**Maintenance policy**

- Correct a still-pending prompt only when repository evidence makes it incorrect or unexecutable. Record the change in `state.md` and report it to the user.
- Never edit a completed prompt retroactively.
- If evidence conflicts with a locked decision, scope, destructive behavior, public contract, material user choice, or safe execution order, stop and request direction.

**Command rule**

- Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish.
- If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts and decisions are authoritative. Read `plans/Erratas/plan.md` only if they conflict with the repository.

- **Invariant.** Any code that merges, imports, repairs or recovers library data sees the library without the layer. The layer is applied again afterwards.
- **App layer (CON-06).** `Dataset.Errata` is an optional `ErrataLayer(Revision, Errata, Originals, Texts)`, left out of JSON when null. `Errata` holds every erratum with `State` (`Applied`, `AlreadyCorrect`, `WaitingForWording`, `DoesNotFit`) and `Reason`.
- `OfficialErrata.Remove(Dataset)` restores the originals and returns a library without a layer. `OfficialErrata.Apply(Dataset, ErrataLayer)` returns the corrected library. `Remove(Apply(x)) == x`. Repeated use gives the same content.
- Paths to cover: `DatasetMerge.Prepare`; `ArmyStore.KeepOfficialData` (new packaged catalogue); `CustodesLibraryUpgrade`; `EnhancementLibraryRepair.RestoreLibrary`; `ReferenceLibraryRecovery.RestoreLibrary`; `PricingRepairService`; `ImportProjection` (`Restore…` then the displayed library); `ArmySession` start; `FactionLibrary`; `PrepareRestoreAsync`.
- Recovery finds data by exact installed values, by source ID and by `ProfileSource`. On a corrected unit it may find nothing, or bring back old data. Persisted recovery therefore runs on the library without the layer. Displayed recovery (`EffectiveDatasheetRecovery`) must not change a unit that the layer changed; STEP-08 stored that unit's evidence.
- `DatasetMerge.Prepare` ends with `OfficialCosts.Preserve` and `OfficialChanges.Preserve`. Do the same for the layer: undo first, merge, apply last.
- An imported dataset file with its own layer: undo its layer. Keep the current library's layer; if there is none, use the imported one.
- An earlier library version has its own layer. Restore brings back exactly that version. An older snapshot without a layer stays readable.
- `FactionLibrary` clears `OfficialChanges` for its global hash and filters it by faction in `ForArmy`. Decide the same for `Errata`: the notices of a faction must be available, and a change must refresh the cached parts.
- Raise only the contracts in `LibraryRecoveryVersion.cs` whose result depends on corrected data, and add new resources to the `Stamp` that uses them. Say which and why.
- No SQLite schema change is needed. Never edit a live SQLite file.
- Tests use disposable data directories and invented text. New fixtures get their SHA-256 in `tests/fixtures/manifest.json`; existing fixtures never change.

## 3. Required reading

- `AGENTS.md`: app repository rules.
- `src/GrimList.Core/OfficialErrata.cs`: layer.
- `src/GrimList.Core/DatasetMerge.cs`: `Prepare`.
- `src/GrimList.Persistence/ArmyStore.cs`: `KeepOfficialData`, `InstallPackagedLibrary`.
- `src/GrimList.Application/ImportProjection.cs`: order of recovery.
- `src/GrimList.Application/ReferenceLibraryRecovery.cs`: `RestoreLibrary`.
- `src/GrimList.Application/EnhancementLibraryRepair.cs`: `RestoreLibrary`.
- `src/GrimList.Application/EffectiveDatasheetRecovery.cs`: matching; also the `.Indexed.cs` part.
- `src/GrimList.Application/CustodesLibraryUpgrade.cs`: rebuild.
- `src/GrimList.Application/FactionLibrary.cs`: `Build`, `ForArmy`.
- `src/GrimList.Application/LibraryRecoveryVersion.cs`: contracts.
- `docs/effective-datasheets.md`: section Source import and existing libraries.
- `plans/Erratas/state.md`: only the rows of STEP-08 and STEP-09, Current handoff, and Known failures.

Read only the named parts of large files. Follow a call into another file only when needed.

## 4. Preconditions

- STEP-08 is `complete` in `plans/Erratas/state.md`, and its output exists: `ComposeErrata`, stored evidence.
- If a condition fails, stop, change no source file, and report it.

## 5. Initial actions

1. Run `git status --short` in both repositories. Keep all existing changes; most belong to the user.
2. Check that the named outputs of earlier steps exist and pass their focused check if in doubt.
3. Set only STEP-09 to `in_progress`.

## 6. Concrete work

1. Add one shared helper in `OfficialErrata` that runs a change on the library without the layer and applies the layer again. Use it in every path above that changes library data.
2. Write a failing check before each fix. If a path already behaves correctly, keep the check and leave the code.
3. Extend `OfficialErrataChecks.cs`: import of a new datasheet and of BSData-style data, repair at start, reopen twice, new packaged catalogue, export and import, restore of a version with, without and with another layer, faction loading, a unit with computed modifiers. After each: errata still applied once, original still known, saved army unchanged.

## 7. Focused verification

PowerShell, from the app repository root:

```powershell
dotnet build GrimList.slnx -m:1 -nr:false
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --official-errata-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --library-sync-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --reference-recovery-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --packaged-library-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --startup-revisions-only --lf-json
```

- `--startup-revisions-only` has one known failure: `New source archives bypass an existing enhancement recovery marker`.
- The full regression stays in STEP-16.
- Compare each failure with Known failures first. Report exactly what ran and what did not.

## 8. Documentation sync

`docs/effective-datasheets.md`, `docs/architecture.md`, `docs/data-and-storage.md` (merge and restore).

## 9. Forbidden paths

- `.local/` (live user data); only new folders in `.local/tests/` or `.local/sync-*` are allowed
- existing files in `tests/fixtures/`; only `manifest.json` may get new rows
- `GrimList.DataLibrary/`: `preview/`, `baselines/`, `evidence/`, `.validation/`, existing files in `.work/` (except `.work/errata-review/`), `dist/` and `releases/`
- `plans/DataManage/`, completed prompts, `Directory.Build.props`, version fields, `.claude/settings.local.json`
- `scripts/Test-StandaloneAndroid.py` and `scripts/Publish-StandaloneAndroidTest.ps1` must not be run: they clear app data or delete older builds
- no commit, push, stash, reset, checkout, clean, publish or upload; no destructive command
- `GrimList.DataLibrary/`

## 10. Exit, state, and handoff

- No covered path undoes, repeats or hides an applied erratum.
- Set the STEP-09 row to `complete` or `blocked`, with changed paths and each command with its result. Never rewrite the row of a completed step.
- Replace Current handoff (150 words at most): result, facts the next step needs, open problems, and the next prompt, `prompt-10-computed-effects.md`.

## 11. Final response

Report the outcome, changed files, commands with results, risks or blockers, state changes, and every pending prompt you changed. Do not claim that later steps are done.
