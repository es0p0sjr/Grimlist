# Prompt 04: Attribution and unit review on both platforms

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_03_units_and_closeout`. Step: `04` (step).

Implement this step now. Do not produce another plan. Show the source credit and make unit changes easy to review in both apps.

**Included:** attribution with a link, unit groups in the review, and the "Wording unavailable" label.

**Excluded:** shared rules, package content, and publishing.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- **Publishing block:** the 40kdc-data licence does not name `data/core`. Build and test locally only. Nothing that contains 40kdc unit data may be published, embedded in the app, or put in a release until the maintainer confirms the licence and the user says so. The user contacts the maintainer.
- Required credit, wherever 40kdc data is used: `Powered by 40kdc-data`, linking to `https://40kdc.alpacasoft.dev`. Show it in Manage data and on the review whenever the installed or reviewed library has any `StatsSource` from 40kdc-data. Hide it otherwise.
- `LibraryPreview.Summary` counts `Datasheets` and lists `NeedsCheck`. The review groups by kind and opens on demand (plan 02 step 07).
- An army whose total changes must show why: name the units, detachments or enhancements whose cost changed. Compute that text in shared code, not in a frontend.
- Provisional and left-out entries must never look like confirmed data.

## 3. Required reading

- `AGENTS.md`: repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan and its producer plans, Global handoff, and Known failures.
- `plans/DataManage/plan_03_units_and_closeout/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `src/GrimList.Desktop/SyncWindow.xaml.cs`, `src/GrimList.Mobile/MainPage.Sync.cs`: review and Manage data.
- `src/GrimList.Application/LibraryReview.cs`: army impact.
- `src/GrimList.Desktop/MainWindow.EffectiveDatasheet.cs`, `src/GrimList.Mobile/MainPage.Unit.cs`: datasheet display.
- `src/GrimList.Desktop/SmokeChecks.LibrarySync.cs`: smoke pattern.

## 4. Preconditions

- Step `03` is `complete`.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- See how each platform opens an external link today, and reuse it.

## 6. Concrete work

1. Extend C2's army impact with a short list of causes per army (`ArmyImpact` gets an optional `Causes` list). Add a check that every changed total has at least one cause.
2. Show causes, attribution and the `Wording unavailable` label on both platforms.
3. Extend the smoke check with an invented units package: credit visible after Apply and absent before, a changed total with its cause, and a new unit with its warning.
4. Build Android. If the emulator is available, check with the separate `com.grimlist.standalonetest` identity only.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --library-sync-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --datasheet-package-only --lf-json
dotnet build GrimList.slnx -m:1 -nr:false
$smoke = Join-Path $PWD (".local\sync-smoke-" + [Guid]::NewGuid().ToString("N")); New-Item -ItemType Directory $smoke | Out-Null
dotnet run --project src/GrimList.Desktop/GrimList.Desktop.csproj -- --data-dir $smoke --smoke-test "$smoke\desktop.png" --library-sync-only
Get-Content "$smoke\desktop.png.result.txt"
dotnet build src/GrimList.Mobile/GrimList.Mobile.csproj -m:1 -nr:false -p:JavaSdkDirectory="C:\Program Files\Microsoft\jdk-21.0.12.101-hotspot" -p:AndroidSdkDirectory="$env:LOCALAPPDATA\Android\Sdk"
```

- Look at the captured image. Size exception: both frontends change together, so the credit and labels stay identical.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Add the credit to `README.md` and `docs/user-guide.md`.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- everything in `GrimList.DataLibrary/`
- `scripts/Test-StandaloneAndroid.py` must not be run: it clears `com.grimlist.mobile`

## 10. Exit, state, and handoff

- Credit and link are visible on both platforms when 40kdc data is used.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: evidence for both platforms and the next prompt `prompt-05-integration-gate.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
