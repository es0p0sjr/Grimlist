# STEP-02: Read numbers, weapon rows, keywords and ability lists

## 1. Identity and objective

Kit: `plans/Erratas`. Type: Implementation step. Implement this step now. Do not write another plan.

Create exact instructions for characteristics, weapon rows, keywords, and added or removed abilities.

- **Included:** `SetValue`, `SetWeapon`, `AddKeyword`, `RemoveKeyword`, `AddAbility`, `RemoveAbility`, bulk tables.
- **Not included:** replacement wording and rule parts.

**Maintenance policy**

- Correct a still-pending prompt only when repository evidence makes it incorrect or unexecutable. Record the change in `state.md` and report it to the user.
- Never edit a completed prompt retroactively.
- If evidence conflicts with a locked decision, scope, destructive behavior, public contract, material user choice, or safe execution order, stop and request direction.

**Command rule**

- Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish.
- If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts and decisions are authoritative. Read `plans/Erratas/plan.md` only if they conflict with the repository.

- **Instruction (CON-01).** Members that do not apply are left out: `Op`; `TargetKind` (`Unit`, `Card`), `TargetId` (unit `Key` or stored card `Details.Id`), `Faction`, `TargetName`; `Ability`, `Section`; `Weapon`, `WeaponType`, `Model` (empty = all models); `Part`; `Values` (list of `{Field, Old, New}`); `Keyword`; `NewName`; `Find`, `Wording`; `Before`; `SameAs` (`{TargetKind, TargetId, Ability}`).
- `Op` is one of `SetValue`, `SetWeapon`, `SetText`, `EditText`, `AddAbility`, `RemoveAbility`, `AddKeyword`, `RemoveKeyword`, `ReplacePart`, `AddPart`, `RemovePart`.
- `Field` is, for a unit, `M`, `T`, `Sv`, `InSv`, `W`, `LD`, `OC`; for a weapon `Range`, `Attacks`, `Skill`, `Strength`, `Ap`, `Damage`, `Keywords`. No other field is valid, so costs cannot be changed.
- Each instruction has one target. An erratum for three units gives at least three instructions.
- **Copies (DEC-23).** `resolve` also returns proven copies in other non-Marine factions; each gets its own instruction. Compare only the part that changes: the named field, weapon row, keyword or ability. If a copy differs there from the unit in the page's faction, the whole erratum is `review` / `target-ambiguous`, and the explanation names the copy. A difference elsewhere does not matter.
- Every line of the body must be understood. If one line is not, the erratum is `review` / `not-understood`, with that line in the reason.
- Body forms: one line with several changes marked `■`, `▪` or `•`; `Change to`, `Add 'X'`, `Remove 'Y'`; bulk tables such as `Units T6 - A, B` and `Weapon - S5, AP-1 - units`; weapon rows `Name [KEYWORDS] - Melee A Skill S AP D` or with a range in inches; stacked values under `Range`, `A`, `BS`; `Corrections: …`.
- Normalize for comparison: non-breaking hyphen, minus, en dash, curly quotes and inch marks. Accept a missing dash or space only when the row still has one reading.
- Installed weapon names can start with `➤ ` and use a hyphen for an en dash. `Weapon` holds the exact installed name. Installed units keep values in `Characteristics` and in each entry of `Models`; 460 units have no `Characteristics` (454 have only `Models`, 6 have neither). An empty `InSv` is `""`.
- An added ability without its own wording uses `SameAs`: the army rule card, or an installed ability with the same name and only one text. If neither exists, the result is `review` / `rule-not-installed`. A unit that already has the ability or keyword is already correct; never add it twice.
- `Old` is the installed value. When every `New` equals `Old`, the erratum is `already-correct`, with its instructions kept.
- Examples: Knight Despoiler changes A 4, 12, 4, 8 to 5, 15, 5, 10 in four melee profiles, all other official values equal the installed ones. Death Guard `Faction Abilities` gives seven units Strategic Commander; Typhus already has it.
- Tests use invented text and names only. Official text never enters Git, a fixture or a package. A test on real archived pages compares only names, numbers, counts and hashes, and is skipped when `GrimList.DataLibrary/evidence/` is missing.

## 3. Required reading

- `AGENTS.md`: app repository rules.
- `GrimList.DataLibrary/AGENTS.md`: Data Library rules.
- `GrimList.DataLibrary/scripts/errata_targets.py`: targets from STEP-01.
- `GrimList.DataLibrary/scripts/errata_ledger.py`: results from STEP-01.
- `GrimList.DataLibrary/scripts/mfm_errata.py`: `UNIT_VALUES`, `WEAPON_VALUES`, `INSTRUCTION`.
- `GrimList.DataLibrary/tests/test_errata_targets.py`: helpers to share.
- `plans/Erratas/state.md`: only the rows of STEP-01 and STEP-02, Current handoff, and Known failures.

Read only the named parts of large files. Follow a call into another file only when needed.

## 4. Preconditions

- STEP-01 is `complete` in `plans/Erratas/state.md`, and its output exists: `resolve`, `Ledger`.
- If a condition fails, stop, change no source file, and report it.

## 5. Initial actions

1. Run `git status --short` in both repositories. Keep all existing changes; most belong to the user.
2. Check that the named outputs of earlier steps exist and pass their focused check if in doubt.
3. Set only STEP-02 to `in_progress`.

## 6. Concrete work

1. Add `GrimList.DataLibrary/scripts/errata_instructions.py` with `read_values(entry, targets, installed)`. It returns instructions, or a reason with the line that was not understood.
2. Validate each instruction in one place: known `Op`, only its own members, valid fields, one target.
3. Connect it to the ledger, so each erratum is `change`, `already-correct` or `review`.
4. Add `GrimList.DataLibrary/tests/test_errata_values.py`: each body form, malformed separators, a row with two readings (goes to review), units with only `Models`, hyphenated weapon names, duplicate keyword, an equal copy, a copy that differs in the changed part, a copy that differs elsewhere, `SameAs`, one line not understood.
5. Extend the real-page test with the Knight Despoiler and Death Guard examples, comparing numbers and names only.

## 7. Focused verification

PowerShell, from the app repository root:

```powershell
Push-Location GrimList.DataLibrary
python -B -m unittest tests.test_errata_values tests.test_errata_targets
python -B -m unittest discover -s tests
Pop-Location
```

- Expected: all pass. Report counts for `change`, `already-correct` and `review`.
- Compare each failure with Known failures first. Report exactly what ran and what did not.

## 8. Documentation sync

None yet. STEP-05 documents the reader.

## 9. Forbidden paths

- `.local/` (live user data); only new folders in `.local/tests/` or `.local/sync-*` are allowed
- existing files in `tests/fixtures/`; only `manifest.json` may get new rows
- `GrimList.DataLibrary/`: `preview/`, `baselines/`, `evidence/`, `.validation/`, existing files in `.work/` (except `.work/errata-review/`), `dist/` and `releases/`
- `plans/DataManage/`, completed prompts, `Directory.Build.props`, version fields, `.claude/settings.local.json`
- `scripts/Test-StandaloneAndroid.py` and `scripts/Publish-StandaloneAndroidTest.ps1` must not be run: they clear app data or delete older builds
- no commit, push, stash, reset, checkout, clean, publish or upload; no destructive command
- `src/`, `tests/` and `docs/` of the app

## 10. Exit, state, and handoff

- Both examples give the exact instructions above.
- Set the STEP-02 row to `complete` or `blocked`, with changed paths and each command with its result. Never rewrite the row of a completed step.
- Replace Current handoff (150 words at most): result, facts the next step needs, open problems, and the next prompt, `prompt-03-wording.md`.

## 11. Final response

Report the outcome, changed files, commands with results, risks or blockers, state changes, and every pending prompt you changed. Do not claim that later steps are done.
