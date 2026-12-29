# Prompt 08: Plan 01 gate

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_01_sync_foundation`. Step: `08` (gate).

Run this gate now. Do not produce another plan, and do not add features. Prove that the sync foundation is complete and safe for plan 02 to build on.

**Included:** the full regression, both builds, the smoke check, and a contract check.

**Excluded:** new features. Fix only defects that this gate finds in plan 01 work, and keep each fix small.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- Contracts to confirm in source: C1 `PointsUpdate.Compose`; C2 `LibraryReview.Create`, `ReviewItem`, `LibraryPreview.Summary`; C3 `WahapediaStratagemExport.ReadForSync`; C4 `LibrarySync.CheckAsync`, `LastCheck` and statuses; C5 `LibraryVersions`, `LoadLibraryVersion`, `PrepareRestoreAsync`.
- The full regression is required because shared import code and shared test registration changed. The full desktop smoke run is required because the main window's toolbar changed.
- Locked behaviour: one press, at most one review, one Apply in one transaction, nothing saved on failure, cancel or a stale review; one failing source does not block the other; no background check.

## 3. Required reading

- `AGENTS.md` and `GrimList.DataLibrary/AGENTS.md`: repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan, Global handoff, and Known failures.
- `plans/DataManage/plan_01_sync_foundation/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `plans/DataManage/plan_01_sync_foundation/plan.md`: "Acceptance checklist" only.
- `docs/development.md`: "Desktop smoke checks" only.

## 4. Preconditions

- Steps `01` to `07` are `complete`.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Compare the changed paths of both repositories with the paths recorded in local `state.md`. Explain any extra path before you continue.

## 6. Concrete work

1. Confirm each contract's signature against source. Correct pending plan 02 prompts only if a name differs, and record it.
2. Run the commands below. For the full desktop smoke run, follow the sequence in `docs/development.md`: a direct harness run first, then the smoke run on its generated `ui` directory. That harness run can serve as the full regression, so do not also run the wrapper script.
3. Tick each item in the acceptance checklist only with evidence, and name it.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
dotnet build GrimList.slnx -m:1 -nr:false
dotnet build src/GrimList.Mobile/GrimList.Mobile.csproj -m:1 -nr:false -p:JavaSdkDirectory="C:\Program Files\Microsoft\jdk-21.0.12.101-hotspot" -p:AndroidSdkDirectory="$env:LOCALAPPDATA\Android\Sdk"
$log = dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --lf-json; $code = $LASTEXITCODE; New-Item -ItemType Directory -Force artifacts/sync-evidence | Out-Null; $log | Set-Content artifacts/sync-evidence/plan-01-regression.log -Encoding utf8; "exit $code"
$fixtures = ($log | Where-Object { $_ -like "Artifacts: *" } | Select-Object -Last 1).Substring(11)
dotnet run --project src/GrimList.Desktop/GrimList.Desktop.csproj -- --data-dir (Join-Path $fixtures "ui") --smoke-test (Join-Path $fixtures "desktop.png")
Get-Content (Join-Path $fixtures "desktop.png.result.txt")
```

- Run the last four commands in one shell session, because they share variables.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Check that the documents changed in steps 01 to 07 match the code. Fix mismatches.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- in `GrimList.DataLibrary/`: `preview/`, `baselines/`, `.work/`, `.validation/`, existing `releases/` and `dist/` items, and existing `evidence/` files

## 10. Exit, state, and handoff

- Every acceptance item is ticked with evidence, or the gate is `blocked`.
- Set plan 01 to `complete` in `program_state.md`, record C1 to C5 as accepted, and replace Global handoff.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: gate evidence and the next prompt `plan_02_costs_and_errata/prompt-01-official-extraction.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.
- **Tree fingerprint** (required, in this row of local `state.md`, for the app repository and for `GrimList.DataLibrary/`): `git rev-parse HEAD`; every path from `git status --porcelain=v1 -uall` with its `git hash-object <path>` value (write `deleted` for removed paths); each command run with its exact result.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
