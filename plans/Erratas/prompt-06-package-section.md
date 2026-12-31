# STEP-06: Add approved errata to the data package

## 1. Identity and objective

Kit: `plans/Erratas`. Type: Implementation step. Implement this step now. Do not write another plan.

Write approved instructions to a new optional package section, and nothing else.

- **Included:** section `Corrections`, validation, build output, format document.
- **Not included:** the app; a release build; binding a revision.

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
- **Instruction (CON-01).** Members that do not apply are left out: `Op`; `TargetKind` (`Unit`, `Card`), `TargetId` (unit `Key` or stored card `Details.Id`), `Faction`, `TargetName`; `Ability`, `Section`; `Weapon`, `WeaponType`, `Model` (empty = all models); `Part`; `Values` (list of `{Field, Old, New}`); `Keyword`; `NewName`; `Find`, `Wording`; `Before`; `SameAs` (`{TargetKind, TargetId, Ability}`).
- `Op` is one of `SetValue`, `SetWeapon`, `SetText`, `EditText`, `AddAbility`, `RemoveAbility`, `AddKeyword`, `RemoveKeyword`, `ReplacePart`, `AddPart`, `RemovePart`.
- `Field` is, for a unit, `M`, `T`, `Sv`, `InSv`, `W`, `LD`, `OC`; for a weapon `Range`, `Attacks`, `Skill`, `Strength`, `Ap`, `Damage`, `Keywords`. No other field is valid, so costs cannot be changed.
- Format 2 stays. Installed apps ignore an unknown section, but the content hash covers it. Format 1, the existing `Errata` rows and all other sections keep their content.
- Only approvals with `Decision` `apply` and a matching `Sha256` enter the section. Each approval row in `compatibility/errata-approvals.json` holds the complete erratum without rules text, so a disappeared entry can still be written until it is withdrawn.
- The build fails if an approval no longer matches, unless the entry has disappeared from its page. It lists the errata that are not approved; it does not include them.
- `validate` now requires `set(data) - {"Datasheets"} == DATA_FIELDS`. Allow `Corrections` in the same way.
- `NewName` is a text reference: `{Literal}` up to 7 words, otherwise `{Words, WordsSha256, ExactSha256, Lead, Trail}`, like `Find` and `Wording`.
- `refuse_rules_text` must cover the whole new section. The package limit is 16 MiB.
- Revisions `grimlist-data-11e-2026.12.29.1` and `.2026.12.29.2` are used. A bound revision never gets other content. `--draft` does not bind.
- Tests use invented text and names only. Official text never enters Git, a fixture or a package. A test on real archived pages compares only names, numbers, counts and hashes, and is skipped when `GrimList.DataLibrary/evidence/` is missing.

## 3. Required reading

- `AGENTS.md`: app repository rules.
- `GrimList.DataLibrary/AGENTS.md`: Data Library rules.
- `GrimList.DataLibrary/scripts/build_data_package.py`: `compose`, `validate`, `build`, `markdown`, `write`, `main`.
- `GrimList.DataLibrary/scripts/review_errata.py`: loading and checking approvals.
- `GrimList.DataLibrary/scripts/errata_instructions.py`: instruction validation.
- `GrimList.DataLibrary/tests/test_data_package.py`: existing package tests.
- `GrimList.DataLibrary/FORMAT.md`: sections `GrimList data package format 2` and `Errata checklist`.
- `plans/Erratas/state.md`: only the rows of STEP-05 and STEP-06, Current handoff, and Known failures.

Read only the named parts of large files. Follow a call into another file only when needed.

## 4. Preconditions

- STEP-05 is `complete` in `plans/Erratas/state.md`, and its output exists: Approval files and their loader.
- If a condition fails, stop, change no source file, and report it.

## 5. Initial actions

1. Run `git status --short` in both repositories. Keep all existing changes; most belong to the user.
2. Check that the named outputs of earlier steps exist and pass their focused check if in doubt.
3. Set only STEP-06 to `in_progress`.

## 6. Concrete work

1. Add the section to `compose`, `validate` and `build`. Validate every member; refuse unknown ones, duplicate `Page` and `EntryId`, wrong order, and a target that is not in the library.
2. Add a short part to the review output: errata per faction, included, not approved, withdrawn.
3. Leave the section out when the approval file is missing or its `Errata` list is empty (STEP-05 creates it empty). A list with only `withdrawn` rows still gives a section. Then the package must be byte-identical to the one built before this change.
4. Extend `test_data_package.py`: valid section, unapproved erratum absent, changed content refused, disappeared entry kept, withdrawn entry absent, rules text refused, unknown member refused, no section without approvals.
5. Describe the section in `FORMAT.md`.

## 7. Focused verification

PowerShell, from the app repository root:

```powershell
Push-Location GrimList.DataLibrary
python -B -m unittest tests.test_data_package tests.test_review_errata
python -B scripts/build_data_package.py --library ../src/GrimList.Application/Resources/packaged/library.json.gz --revision grimlist-data-11e-2026.12.30.90 --output ".work/errata-draft-$([Guid]::NewGuid().ToString('N'))" --draft
python -B -m unittest discover -s tests
python -B -m grimdata validate master
Pop-Location
```

- Expected: all pass. The draft build proves the real path; `releases/` has no new file.
- Compare each failure with Known failures first. Report exactly what ran and what did not.

## 8. Documentation sync

`GrimList.DataLibrary/FORMAT.md`.

## 9. Forbidden paths

- `.local/` (live user data); only new folders in `.local/tests/` or `.local/sync-*` are allowed
- existing files in `tests/fixtures/`; only `manifest.json` may get new rows
- `GrimList.DataLibrary/`: `preview/`, `baselines/`, `evidence/`, `.validation/`, existing files in `.work/` (except `.work/errata-review/`), `dist/` and `releases/`
- `plans/DataManage/`, completed prompts, `Directory.Build.props`, version fields, `.claude/settings.local.json`
- `scripts/Test-StandaloneAndroid.py` and `scripts/Publish-StandaloneAndroidTest.ps1` must not be run: they clear app data or delete older builds
- no commit, push, stash, reset, checkout, clean, publish or upload; no destructive command
- `src/`, `tests/` and `docs/` of the app
- `GrimList.DataLibrary/releases/`

## 10. Exit, state, and handoff

- The new section is validated and tested, and old output is unchanged without approvals.
- Set the STEP-06 row to `complete` or `blocked`, with changed paths and each command with its result. Never rewrite the row of a completed step.
- Replace Current handoff (150 words at most): result, facts the next step needs, open problems, and the next prompt, `prompt-07-core-layer.md`.

## 11. Final response

Report the outcome, changed files, commands with results, risks or blockers, state changes, and every pending prompt you changed. Do not claim that later steps are done.
