# Prompt 05: Integration, real sync and plan 03 gate

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_03_units_and_closeout`. Step: `05` (integration).

Carry out this integration step now. Do not produce another plan. Prove the whole feature works together, including one real sync per platform, and close plan 03's implementation work.

**Included:** cross-plan checks, a 12-army comparison, one live sync on Windows and one on the emulator, the full regression, and both builds.

**Excluded:** new features, publishing, and the user's real library. Fix only defects found here, and keep each fix small.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- **Publishing block:** the 40kdc-data licence does not name `data/core`. Build and test locally only. Nothing that contains 40kdc unit data may be published, embedded in the app, or put in a release until the maintainer confirms the licence and the user says so. The user contacts the maintainer.
- The 25 December test through the BSData importer failed in three ways: no Stratagems loaded, 9 of 12 army totals changed, and 2 Death Guard entries were left unresolved. The new path must load Stratagems, leave no entry unresolved, and explain every changed total.
- The 12-army backup is in `artifacts/database-backups/40kdc-pre-update-20261225-150206/`. Work only on a copy: opening a database with `ArmyStore` can migrate it. Do not print army names in state files; number the armies.
- Agreed live check: one real sync on Windows and one on the emulator, with disposable data and the separate test app only. Until the user publishes, the package address returns 404, so the app must say that it used the included copy. Wahapedia is a real download.
- Release builds run one at a time. This gate builds no release package.
- The full smoke run is needed because the shell and shared screens changed across plans. If plan 02 or 03 fingerprints show that the shell is unchanged since the plan 01 full run, the focused run is enough. Record the decision.

## 3. Required reading

- `AGENTS.md` and `GrimList.DataLibrary/AGENTS.md`: repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan and its producer plans, Global handoff, and Known failures.
- `plans/DataManage/plan_03_units_and_closeout/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `plans/DataManage/plan_03_units_and_closeout/plan.md`: "Acceptance checklist" only.
- `docs/development.md`: "Desktop smoke checks" only.
- `plans/DataManage/plan_01_sync_foundation/prompt-06-android-screens.md`: the test-identity publish command in section 7 only.

## 4. Preconditions

- Steps `01` to `04` are `complete`.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Copy `windows-installed.sqlite` from that backup to `grimlist.db` in a new `.local/sync-armies-<id>/` directory, and check the copy's hash against `windows-installed.json`.

## 6. Concrete work

1. On the copy, import the units package through Advanced, review, Apply and reopen. Record per army: total before and after, causes, unresolved entries, and that army and entry IDs are unchanged.
2. Exercise edges end to end: a stale review, cancel during each phase, offline, one source failing, an interrupted Apply, restore after a units update followed by sync, a 10th-edition library, and an empty library.
3. Run one real sync on Windows with a new `--data-dir`. Press **Sync data**, record what each source reported, Apply, and sync again.
4. Do the same on `Medium_Phone_API_35` with `com.grimlist.standalonetest`, built with the plan 01 command.
5. Check that nothing embedded or publishable contains 40kdc data.
6. Tick the acceptance items with named evidence.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
dotnet build GrimList.slnx -m:1 -nr:false
dotnet build src/GrimList.Mobile/GrimList.Mobile.csproj -m:1 -nr:false -p:JavaSdkDirectory="C:\Program Files\Microsoft\jdk-21.0.12.101-hotspot" -p:AndroidSdkDirectory="$env:LOCALAPPDATA\Android\Sdk"
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-Regression.ps1 -LogPath artifacts/sync-evidence/plan-03-regression.log
Push-Location GrimList.DataLibrary
python -B -m unittest discover -s tests -v
python -B -m grimdata validate master
Pop-Location
```

- If the full smoke run is needed, use the sequence in `docs/development.md`.
- Report the live results as what happened that day, not as a guarantee.
- The gate is folded into this step because plan 03's gate evidence is the same integration run.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Fix only statements that this run proves wrong. The full roll-up is the next prompt.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- in `GrimList.DataLibrary/`: `preview/`, `baselines/`, `.work/`, `.validation/`, existing `releases/` and `dist/` items, and existing `evidence/` files
- `artifacts/database-backups/` (copy from it only)
- `scripts/Test-StandaloneAndroid.py` must not be run: it clears `com.grimlist.mobile`

## 10. Exit, state, and handoff

- Every changed army total has a cause and no entry is unresolved, or the step is `blocked` and the user decides.
- Record C12 and C13 as accepted in `program_state.md`.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: comparison table, live results, smoke decision, and the next prompt `prompt-06-documentation.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.
- **Tree fingerprint** (required, in this row of local `state.md`, for the app repository and for `GrimList.DataLibrary/`): `git rev-parse HEAD`; every path from `git status --porcelain=v1 -uall` with its `git hash-object <path>` value (write `deleted` for removed paths); each command run with its exact result.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
