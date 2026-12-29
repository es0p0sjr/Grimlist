# Prompt 02: Datasheet section and difference report

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_03_units_and_closeout`. Step: `02` (step).

Implement this step now. Do not produce another plan. Build a separate units package from the pinned source, with every difference listed.

**Included:** the `Datasheets` section, inclusion rules, reports, and a local build.

**Excluded:** publishing, app code, and changes to the costs and errata package.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- **Publishing block:** the 40kdc-data licence does not name `data/core`. Build and test locally only. Nothing that contains 40kdc unit data may be published, embedded in the app, or put in a release until the maintainer confirms the licence and the user says so. The user contacts the maintainer.
- Contract **C12** (`Datasheets` section, only in a units package): `Source` (`Name` `40kdc-data`, `Version`, `Commit`, `Url`, `Attribution`), `Units`, `Differences`. Unit row: `Id` (installed ID, or a new stable ID), `SourceId`, `OfficialId`, `Faction`, `Name`, `New`, `Characteristics`, `Weapons` (fields of `WeaponProfile`, with the installed `SourceId` when matched), `Keywords`, `AbilityNames`, and for new units official `Options` and `PointsSource`. No ability or rules text.
- Matched units: update stats, weapon profiles and keywords. Keep installed equipment options and attachment rules unless the source matches them exactly. Installed units missing from 40kdc stay.
- New units: add them. Ability names only; keep installed text where it exists, otherwise the app shows that the wording is unavailable. Never copy ability text from 40kdc.
- Leave out provisional entries (`points_provisional`, or a dataslate of `pre-launch-provisional` on the unit or a used record) and Combat Patrol units (`game_modes` contains `combat-patrol`; 106 of 1,122 in 1.6.2). List the first group as needing a check, and state the count of the second.
- The 19 installed datasheets whose `ProfileSource` is an official Warhammer Community page keep their values; list each difference.
- Keep installed equipment prices. 40kdc marks all equipment as free, which must not be used as a price. Report known differences (99 possible, unverified).
- The package uses the format 2 envelope (C7), with the same costs and errata plus `Datasheets`. It goes to `dist/units-local/<revision>/`, with revision `grimlist-data-11e-<date>.<N>` higher than the included one. Without `Datasheets`, the builder's output must stay byte-identical.
- A new unit's ID must be stable: derive it from the faction and the 40kdc `id`, and refuse a clash with any installed ID or alias. New units need official points; without them, options stay empty (unknown), never zero.

## 3. Required reading

- `GrimList.DataLibrary/AGENTS.md` (governs this step; run Python from `GrimList.DataLibrary`): repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan and its producer plans, Global handoff, and Known failures.
- `plans/DataManage/plan_03_units_and_closeout/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `GrimList.DataLibrary/scripts/kdc_source.py`: matching.
- `GrimList.DataLibrary/scripts/build_data_package.py`: package builder.
- `src/GrimList.Core/Models.cs`: `UnitDefinition`, `UnitProfile`, `WeaponProfile` text formats.

## 4. Preconditions

- Step `01` is `complete`; `compatibility/40kdc-pin.json` exists.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Read three matched units (one vehicle, one squad, one character) from both sources and write down the value formats: `10"`, `2+`, `-`, `Melee`, and keyword parameters.

## 6. Concrete work

1. Add `scripts/kdc_datasheets.py`: convert stats, weapons and keywords into the app's text formats. Reject a value that cannot be converted, and list it. Do not drop it silently.
2. Match weapons within a matched unit by ID, then by unique normalised name. Keep the installed weapon name and `SourceId`, because equipment choices refer to them. A new weapon that no installed option uses is listed, not added.
3. Apply the inclusion rules above.
4. Add `--datasheets <archive>` to the builder. It must refuse to write to a normal release directory while `licenceConfirmed` is false, and write `NOT-FOR-PUBLISHING.txt` beside the file.
5. Write `differences.md`: per unit, each old and new value; units kept, added, left out and why; Combat Patrol count; official datasheets kept; equipment price differences.
6. Add `tests/test_kdc_datasheets.py` for every rule, using invented data.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
Push-Location GrimList.DataLibrary
python -B scripts/build_data_package.py --library ../src/GrimList.Application/Resources/packaged/library.json.gz --revision <next revision> --output dist/units-local/<next revision> --datasheets "<pinned archive>"
python -B -m unittest discover -s tests -v
python -B -m grimdata validate master
Pop-Location
```

- Replace the two bracketed values: the revision after the included one, and the archive path from the pin file.
- Read 20 random differences against both sources by hand and record the result.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Add C12 to `GrimList.DataLibrary/FORMAT.md`.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- everything outside `GrimList.DataLibrary/` except this program's state files
- in `GrimList.DataLibrary/`: `preview/`, `baselines/`, `.work/`, `.validation/`, existing `releases/` and `dist/` items, and existing `evidence/` files

## 10. Exit, state, and handoff

- Every installed and source unit appears in the report exactly once.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: package path, hash, counts, and the next prompt `prompt-03-datasheets-in-app.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
