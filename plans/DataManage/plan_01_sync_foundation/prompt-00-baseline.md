# Prompt 00: Baseline

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_01_sync_foundation`. Step: `00` (baseline).

Run this readiness check now. Do not implement features or produce another plan. Check that both repositories are ready and record failures that already exist.

**Included:** branch and commit check; one desktop build; one Android build; representative tests; Known failures.

**Excluded:** any change to source, tests, docs, packages or Git state.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- The user agreed to commit the earlier uncommitted work on a new branch **in both repositories** before implementation. When this program was written, both were on `main` with that work uncommitted: app HEAD `ebf7bc0beff83b1827eccc12db8584bde950f384`, Data Library HEAD `989bb1fed0c6224b7b57f8dee591a5b69e8e60e8`.
- `GrimList.DataLibrary/` is a separate Git repository that the app repository ignores. Check it with `git -C GrimList.DataLibrary`.
- `plans/DataManage` may be untracked. That is not a failure.
- There is no linter and no separate typecheck. Tests are a console harness; `--*-only` flags are early exits, and earlier checks in `tests/GrimList.Tests/Program.cs` still run.

## 3. Required reading

- `AGENTS.md` and `GrimList.DataLibrary/AGENTS.md`: repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan, Global handoff, and Known failures.
- `plans/DataManage/plan_01_sync_foundation/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `docs/testing.md` ("Regression harness" only): how to run the harness.

## 4. Preconditions

- None. This is the first prompt of the program.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- In each repository run `git branch --show-current`, `git rev-parse HEAD`, `git log -3 --oneline`, `git status --porcelain=v1 -uall`.
- **Stop as `blocked`** if either branch is `main`, if either HEAD still equals the value above, or if any tracked file has uncommitted changes. Also stop if an untracked path outside `plans/` remains, unless the user already said it stays out of Git. Ask the user to commit first. Do not do it for them.
- Set plan 01 to `in_progress` in `program_state.md`.

## 6. Concrete work

1. Record both branches and HEADs in local `state.md`.
2. Check the tools: `dotnet --version` (expects .NET 10), `python --version` (3.12), `Get-Command pdftotext`, `Test-Path` for the JDK and SDK folders used below, and `& "$env:LOCALAPPDATA\Android\Sdk\emulator\emulator.exe" -list-avds` (expects `Medium_Phone_API_35`).
3. Run the commands in section 7. If one fails, do not repair it.
4. Fill the Known failures table in `program_state.md`: one row per failing check with its exact command, a short signature, a classification (`pre-existing`, `environment-gated` or `flaky`) and evidence. Write a single `None` row if nothing failed.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
dotnet build GrimList.slnx -m:1 -nr:false
dotnet build src/GrimList.Mobile/GrimList.Mobile.csproj -m:1 -nr:false -p:JavaSdkDirectory="C:\Program Files\Microsoft\jdk-21.0.12.101-hotspot" -p:AndroidSdkDirectory="$env:LOCALAPPDATA\Android\Sdk"
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --published-points-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --stratagem-refresh-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --packaged-library-only --lf-json
Push-Location GrimList.DataLibrary
python -B -m unittest discover -s tests -v
python -B -m grimdata validate master
Pop-Location
```

- The full regression is not run here. It first runs at this plan's gate.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

None. If `AGENTS.md` names a command that does not work, record it; do not fix it in this step.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- in `GrimList.DataLibrary/`: `preview/`, `baselines/`, `.work/`, `.validation/`, existing `releases/` and `dist/` items, and existing `evidence/` files
- every source, test, resource and documentation file

## 10. Exit, state, and handoff

- Both repositories are on a committed, non-`main` branch.
- Known failures is filled.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: both HEADs, tool availability, and the next prompt `prompt-01-shared-review.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.
- **Tree fingerprint** (required, in this row of local `state.md`, for the app repository and for `GrimList.DataLibrary/`): `git rev-parse HEAD`; every path from `git status --porcelain=v1 -uall` with its `git hash-object <path>` value (write `deleted` for removed paths); each command run with its exact result.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
