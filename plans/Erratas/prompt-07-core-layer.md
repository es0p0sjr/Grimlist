# STEP-07: Errata layer in Core

## 1. Identity and objective

Kit: `plans/Erratas`. Type: Implementation step. Implement this step now. Do not write another plan.

Add the errata layer to the shared library model, with exact apply and undo for values.

- **Included:** types, validation, `Apply` and `Remove` for `SetValue`, `SetWeapon`, keywords, `AddAbility` with `SameAs`, `RemoveAbility`.
- **Not included:** Sync data, wording, rule parts, computed effects, screens.

**Maintenance policy**

- Correct a still-pending prompt only when repository evidence makes it incorrect or unexecutable. Record the change in `state.md` and report it to the user.
- Never edit a completed prompt retroactively.
- If evidence conflicts with a locked decision, scope, destructive behavior, public contract, material user choice, or safe execution order, stop and request direction.

**Command rule**

- Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish.
- If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts and decisions are authoritative. Read `plans/Erratas/plan.md` only if they conflict with the repository.

- **App layer (CON-06).** `Dataset.Errata` is an optional `ErrataLayer(Revision, Errata, Originals, Texts)`, left out of JSON when null. `Errata` holds every erratum with `State` (`Applied`, `AlreadyCorrect`, `WaitingForWording`, `DoesNotFit`) and `Reason`.
- `OfficialErrata.Remove(Dataset)` restores the originals and returns a library without a layer. `OfficialErrata.Apply(Dataset, ErrataLayer)` returns the corrected library. `Remove(Apply(x)) == x`. Repeated use gives the same content.
- **Instruction (CON-01).** Members that do not apply are left out: `Op`; `TargetKind` (`Unit`, `Card`), `TargetId` (unit `Key` or stored card `Details.Id`), `Faction`, `TargetName`; `Ability`, `Section`; `Weapon`, `WeaponType`, `Model` (empty = all models); `Part`; `Values` (list of `{Field, Old, New}`); `Keyword`; `NewName`; `Find`, `Wording`; `Before`; `SameAs` (`{TargetKind, TargetId, Ability}`).
- `Op` is one of `SetValue`, `SetWeapon`, `SetText`, `EditText`, `AddAbility`, `RemoveAbility`, `AddKeyword`, `RemoveKeyword`, `ReplacePart`, `AddPart`, `RemovePart`.
- `Field` is, for a unit, `M`, `T`, `Sv`, `InSv`, `W`, `LD`, `OC`; for a weapon `Range`, `Attacks`, `Skill`, `Strength`, `Ap`, `Damage`, `Keywords`. No other field is valid, so costs cannot be changed.
- If one part of an erratum does not fit the installed data, none of it is applied and it is listed with a reason. Never guess.
- `Originals` holds only changed members. `Texts` holds long texts once, by SHA-256. Do not store whole profiles; an army rule can change 86 units in two factions. `Faction` is the faction of the target and can differ from the erratum's `Page`.
- Fits: the target exists once, and the named ability, weapon, model or keyword is found. If the result is already there, the instruction counts as correct. If `Old` differs from the installed value but the new value is complete, apply it and set a `Reason` that the source text has changed (the review lists it).
- Update `Profile.Characteristics` and every matching entry in `Profile.Models`; 460 units have no `Characteristics` (454 have only `Models`, 6 have neither).
- `Op`s of later steps (`SetText`, `EditText`, parts) give `WaitingForWording` for now, and nothing of that erratum is applied.
- `NewName`, `Find` and `Wording` are text references: `Literal` or `{Words, WordsSha256, ExactSha256, Lead, Trail}`. Define and validate the record `TextReference` here; STEP-11 adds the search.
- Never change IDs, aliases, `ProfileSource`, `StatsSource`, card `Source` or any price. `Characteristics` must keep its order and keys.
- A scoped dataset (`Dataset.IsScoped`) is refused.
- Card IDs differ between Windows and Android; use `ReferenceModel.PlatformIds` as `OfficialChanges` does.
- Tests use disposable data directories and invented text. New fixtures get their SHA-256 in `tests/fixtures/manifest.json`; existing fixtures never change.

## 3. Required reading

- `AGENTS.md`: app repository rules.
- `src/GrimList.Core/Models.cs`: `Dataset`, `UnitDefinition`, `UnitProfile`, `WeaponProfile`, `AbilityProfile`, `Dataset.Validate`.
- `src/GrimList.Core/OfficialChanges.cs`: style, card lookup, validation.
- `src/GrimList.Core/TextFingerprint.cs`: `OfficialFingerprint`.
- `src/GrimList.Core/ReferenceModel.cs`: only `PlatformIds` and `ExportDataset`.
- `tests/GrimList.Tests/Program.cs`: early-exit flags.
- `tests/GrimList.Tests/LibrarySyncChecks.cs`: test style.
- `docs/data-model.md`: section Domain records.
- `plans/Erratas/state.md`: only the rows of STEP-06 and STEP-07, Current handoff, and Known failures.

Read only the named parts of large files. Follow a call into another file only when needed.

## 4. Preconditions

- STEP-06 is `complete` in `plans/Erratas/state.md`, and its output exists: Section format from STEP-06.
- If a condition fails, stop, change no source file, and report it.

## 5. Initial actions

1. Run `git status --short` in both repositories. Keep all existing changes; most belong to the user.
2. Check that the named outputs of earlier steps exist and pass their focused check if in doubt.
3. Set only STEP-07 to `in_progress`.

## 6. Concrete work

1. Add `src/GrimList.Core/OfficialErrata.cs` with the records and `Validate`, `Apply`, `Remove`. Pure functions: no time, no network, no storage.
2. Add the optional member `Errata` to `Dataset` with `JsonIgnore` when null, and validate it in `Dataset.Validate`.
3. Add `tests/GrimList.Tests/OfficialErrataChecks.cs` and the isolated flag `--official-errata-only` in `Program.cs`, and register it in the full run.
4. Checks: apply and undo are exact for each operation; second apply gives the same JSON; one misfit stops the whole erratum; several units; units with only `Models`; no duplicate ability or keyword; prices and IDs unchanged; a library without a layer gives the same JSON as before; store, close, reopen in a temporary SQLite library.

## 7. Focused verification

PowerShell, from the app repository root:

```powershell
dotnet build GrimList.slnx -m:1 -nr:false
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --official-errata-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --data-package-only --lf-json
```

- Expected: all pass. `--data-package-only` had 21 passes in the baseline.
- Compare each failure with Known failures first. Report exactly what ran and what did not.

## 8. Documentation sync

`docs/data-model.md` (new member), `docs/testing.md` (new flag).

## 9. Forbidden paths

- `.local/` (live user data); only new folders in `.local/tests/` or `.local/sync-*` are allowed
- existing files in `tests/fixtures/`; only `manifest.json` may get new rows
- `GrimList.DataLibrary/`: `preview/`, `baselines/`, `evidence/`, `.validation/`, existing files in `.work/` (except `.work/errata-review/`), `dist/` and `releases/`
- `plans/DataManage/`, completed prompts, `Directory.Build.props`, version fields, `.claude/settings.local.json`
- `scripts/Test-StandaloneAndroid.py` and `scripts/Publish-StandaloneAndroidTest.ps1` must not be run: they clear app data or delete older builds
- no commit, push, stash, reset, checkout, clean, publish or upload; no destructive command
- `GrimList.DataLibrary/`

## 10. Exit, state, and handoff

- `Remove(Apply(x))` equals `x` in JSON for every operation.
- Set the STEP-07 row to `complete` or `blocked`, with changed paths and each command with its result. Never rewrite the row of a completed step.
- Replace Current handoff (150 words at most): result, facts the next step needs, open problems, and the next prompt, `prompt-08-sync-and-review.md`.

## 11. Final response

Report the outcome, changed files, commands with results, risks or blockers, state changes, and every pending prompt you changed. Do not claim that later steps are done.
