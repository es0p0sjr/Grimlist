# Prompt 07: Final acceptance audit

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_03_units_and_closeout`. Step: `07` (audit).

Run this audit now. Do not produce another plan, and do not add features. Judge the finished program against its acceptance list, using recorded evidence where it is still valid.

**Included:** evidence reuse, affected re-runs, acceptance, and a clear final report.

**Excluded:** new features and publishing. Fix only small defects; anything larger blocks acceptance and goes to the user.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- **Publishing block:** the 40kdc-data licence does not name `data/core`. Build and test locally only. Nothing that contains 40kdc unit data may be published, embedded in the app, or put in a release until the maintainer confirms the licence and the user says so. The user contacts the maintainer.
- **Evidence reuse:** compare the current tree with the fingerprints in the state rows of plan 01 step 08, plan 02 step 09 and plan 03 step 05. If the paths that a check covers have the same `git hash-object` values, reuse its result and name it. Find changes with `git diff --name-only <recorded HEAD>` in each repository, then compare the hashes of the recorded paths. A new commit ID alone does not invalidate evidence. Re-run only checks whose paths changed.
- **UI scope:** repeat the full desktop smoke run or the emulator walk-through only if shared layout, global styling, the shell, a screen or shared fixtures changed after step 05. Record the decision.
- **Documentation scope:** re-check only documents changed after step 06, plus five random entries of its label and claim list. If that list is missing, check all affected documents.
- Compare every failure with Known failures. A failure that is not listed blocks acceptance.
- Items that stay open by decision: the 40kdc licence confirmation (release blocker for the units package), publishing by the user, included rules text, and no physical phone test.

## 3. Required reading

- `AGENTS.md` and `GrimList.DataLibrary/AGENTS.md`: repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan and its producer plans, Global handoff, and Known failures.
- `plans/DataManage/plan_03_units_and_closeout/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `plans/DataManage/program.md`: sections 7 and 8 only.
- State rows named in the digest.
- `plans/DataManage/plan_03_units_and_closeout/state.md`: label and claim list.

## 4. Preconditions

- Steps `01` to `06` are `complete`; plans 01 and 02 are `complete`.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Compute the current tree fingerprint and compare it with the three recorded ones. List changed paths.

## 6. Concrete work

1. Go through every item in `program.md` section 7. Tick it only with a named result, file or test. Leave an unproved item unticked and say why.
2. Check every requirement in section 8 for its evidence.
3. Re-run what the changed paths affect, from the list below.
4. Confirm that version fields, existing fixtures and `mfm-points.json` are unchanged since the baseline commit, and that no 40kdc unit data is embedded in the app.
5. Confirm that no commit, push, upload or release was made by the sessions.
6. Set plan 03 and the program to `complete` or `blocked` in `program_state.md`.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
dotnet build GrimList.slnx -m:1 -nr:false
dotnet build src/GrimList.Mobile/GrimList.Mobile.csproj -m:1 -nr:false -p:JavaSdkDirectory="C:\Program Files\Microsoft\jdk-21.0.12.101-hotspot" -p:AndroidSdkDirectory="$env:LOCALAPPDATA\Android\Sdk"
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-Regression.ps1 -LogPath artifacts/sync-evidence/final-regression.log
Push-Location GrimList.DataLibrary
python -B -m unittest discover -s tests -v
python -B -m grimdata validate master
Pop-Location
```

- Run only the commands whose covered paths changed since their fingerprint; record which results were reused and which were repeated.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Fix only mismatches found within the documentation scope above.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- in `GrimList.DataLibrary/`: `preview/`, `baselines/`, `.work/`, `.validation/`, existing `releases/` and `dist/` items, and existing `evidence/` files

## 10. Exit, state, and handoff

- `program.md` section 7 is fully decided, and Global handoff says what the user must do next.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: the final result, open items and user actions; there is no next prompt.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.
- **Tree fingerprint** (required, in this row of local `state.md`, for the app repository and for `GrimList.DataLibrary/`): `git rev-parse HEAD`; every path from `git status --porcelain=v1 -uall` with its `git hash-object <path>` value (write `deleted` for removed paths); each command run with its exact result.

## 11. Final response

Report: accepted or blocked; each acceptance item with its evidence; which evidence was reused and which was repeated; failures compared with Known failures; everything not run; open items (licence, publishing, included rules text, no physical phone); and the exact steps left for the user. Do not present fixture tests as proof of live downloads.
