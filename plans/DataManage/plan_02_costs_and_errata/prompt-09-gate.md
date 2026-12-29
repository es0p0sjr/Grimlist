# Prompt 09: Plan 02 gate

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_02_costs_and_errata`. Step: `09` (gate).

Run this gate now. Do not produce another plan, and do not add features. Prove that costs and errata are complete, safe, and ready for plan 03 to extend.

**Included:** the full regression, both builds, Data Library checks, and contract checks.

**Excluded:** new features. Fix only defects this gate finds in plan 02 work, and keep each fix small.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- Contracts to confirm: C6 `OfficialCosts`, `CostSource`; C7 package file; C8 `DataPackageRelease`, `DataPackageUpdate.Compose`; C9 fingerprint; C10 errata rows; C11 `OfficialChanges`.
- Expected corrections, unless superseded by newer official evidence: 8 DP, 14 dispositions, 53 enhancement costs. Deathwatch Support added to five factions, with Stratagems.
- The full regression is required because stored records and merge paths changed. The full desktop smoke run is needed only if step 07 changed the shell, global styling or shared fixtures; otherwise the focused run is enough. Record the decision.

## 3. Required reading

- `AGENTS.md` and `GrimList.DataLibrary/AGENTS.md`: repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan and its producer plans, Global handoff, and Known failures.
- `plans/DataManage/plan_02_costs_and_errata/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `plans/DataManage/plan_02_costs_and_errata/plan.md`: "Acceptance checklist" only.
- `docs/development.md`: "Desktop smoke checks" only if the full smoke run is needed.

## 4. Preconditions

- Steps `01` to `08` are `complete`.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Verify that the included package is byte-identical to the bound release in `GrimList.DataLibrary/dist/`.

## 6. Concrete work

1. Confirm contract signatures against source. Correct pending plan 03 prompts only where names differ, and record it.
2. In a disposable library, through a temporary check in the harness or an existing one, confirm: sync, Apply, close, reopen, import a local BSData file, then sync again. Costs stay official.
3. Confirm that a format 1 file still previews and applies through Advanced.
4. Search the package for sentences: list the 20 longest strings and confirm that none is rules text.
5. Run the commands. Tick acceptance items only with named evidence.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
dotnet build GrimList.slnx -m:1 -nr:false
dotnet build src/GrimList.Mobile/GrimList.Mobile.csproj -m:1 -nr:false -p:JavaSdkDirectory="C:\Program Files\Microsoft\jdk-21.0.12.101-hotspot" -p:AndroidSdkDirectory="$env:LOCALAPPDATA\Android\Sdk"
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-Regression.ps1 -LogPath artifacts/sync-evidence/plan-02-regression.log
Push-Location GrimList.DataLibrary
python -B -m unittest discover -s tests -v
python -B -m grimdata validate master
Pop-Location
```

- The regression wrapper deletes its own test data only on success.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Check that the documents changed in steps 01 to 08 match the code and the package. Fix mismatches.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- in `GrimList.DataLibrary/`: `preview/`, `baselines/`, `.work/`, `.validation/`, existing `releases/` and `dist/` items, and existing `evidence/` files

## 10. Exit, state, and handoff

- Every acceptance item is ticked with evidence, or the gate is `blocked`.
- Set plan 02 to `complete`, record C6 to C11 as accepted, and replace Global handoff.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: gate evidence and the next prompt `plan_03_units_and_closeout/prompt-01-kdc-pin.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.
- **Tree fingerprint** (required, in this row of local `state.md`, for the app repository and for `GrimList.DataLibrary/`): `git rev-parse HEAD`; every path from `git status --porcelain=v1 -uall` with its `git hash-object <path>` value (write `deleted` for removed paths); each command run with its exact result.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
