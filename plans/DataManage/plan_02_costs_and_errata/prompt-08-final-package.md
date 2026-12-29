# Prompt 08: Fresh official check and final package

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_02_costs_and_errata`. Step: `08` (integration).

Carry out this integration step now. Do not produce another plan. Refresh the official pages once, build the reviewed release candidate, and put it in the app.

**Included:** one live check, approved name matches, the final package, the included copy, and publishing instructions for the user.

**Excluded:** publishing, uploading, version changes, and new features.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- The user agreed to one fresh official check here. If it fails, use the saved 9 December pages and say so clearly.
- The check is `python scripts/poll_official_40k.py --all-factions`. It fetches public pages and keeps the previous capture when a page fails. Its `User-Agent` is now `GrimListDataLibrary/1.0`; no personal or project detail may go to outside services, so change it to a generic name such as `data-check/1.0` first.
- Use only spelling matches with `"approved": true` in `compatibility/mfm-name-approvals.json`. Unapproved rows keep the installed value and stay listed. Do not wait for approvals and do not approve on the user's behalf.
- If official values changed since 9 December, the newer official value replaces the measured correction. Record evidence for each measured row that is superseded.
- The package has unit points, costs and errata only. No `Datasheets` section.
- Publishing is the user's action: attach `grimlist-data-11e.json` to the existing GitHub release tag `data-points`, and leave `mfm-points.json` there for installed apps.

## 3. Required reading

- `AGENTS.md` and `GrimList.DataLibrary/AGENTS.md`: repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan and its producer plans, Global handoff, and Known failures.
- `plans/DataManage/plan_02_costs_and_errata/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `GrimList.DataLibrary/README.md`: official check and package commands.
- `GrimList.DataLibrary/scripts/build_data_package.py`: release options.
- `tests/GrimList.Tests/DataPackageChecks.cs`: assertions about the included package.

## 4. Preconditions

- Steps `01` to `07` are `complete`.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Ask nothing. Read the approval file and record how many rows are approved.
- Record the current `batch-latest.json` time and hash before the live check.

## 6. Concrete work

1. Change the `User-Agent` in `scripts/poll_official_40k.py`, run its tests, then run the live check once. Compare version, dates and values with the 9 December capture, and list what changed.
2. If a page layout changed so that parsing fails, keep the saved capture and report it. Fix the parser only if the change is small and tested with a synthetic page.
3. Build without `--draft`, with a new revision dated by the capture: `grimlist-data-11e-<YYYY.MM.DD>.<N>`, in `dist/<revision>/`. Rebuild once to a second directory and confirm identical bytes.
4. Replace `src/GrimList.Application/Resources/updates/grimlist-data-11e.json` with this file. Update the expected values in `DataPackageChecks.cs` only where official evidence supports it.
5. Write `dist/<revision>/PUBLISHING.md`: file, hash, size, what changed, unresolved items, the exact manual upload steps, and how to check the download afterwards.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
Push-Location GrimList.DataLibrary
python scripts/poll_official_40k.py --all-factions
python -B scripts/build_data_package.py --library ../src/GrimList.Application/Resources/packaged/library.json.gz --revision <new revision> --output dist/<new revision> --kdc "$env:USERPROFILE/Downloads/40kdc-data-main.zip"
python -B -m unittest discover -s tests -v
python -B -m grimdata validate master
Pop-Location
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --data-package-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --library-sync-only --lf-json
dotnet build GrimList.slnx -m:1 -nr:false
```

- Replace `<new revision>` with the value from item 3.
- Say separately what the live check proved and what the fixture tests proved.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Record the revision in `GrimList.DataLibrary/README.md` and the included package in `docs/data-and-storage.md`.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- in `GrimList.DataLibrary/`: `preview/`, `baselines/`, `.work/`, `.validation/`, existing `releases/` and `dist/` items, and existing `evidence/` files

## 10. Exit, state, and handoff

- The candidate is bound in `releases/`, included in the app, and ready for the user to review.
- Record the package as an accepted C7 artifact, with its hash, in `program_state.md`.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: revision, hash, live-check result, approved row count, and the next prompt `prompt-09-gate.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.
- **Tree fingerprint** (required, in this row of local `state.md`, for the app repository and for `GrimList.DataLibrary/`): `git rev-parse HEAD`; every path from `git status --porcelain=v1 -uall` with its `git hash-object <path>` value (write `deleted` for removed paths); each command run with its exact result.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
