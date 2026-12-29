# Prompt 07: Show costs and official changes on both platforms

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_02_costs_and_errata`. Step: `07` (step).

Implement this step now. Do not produce another plan. Show the new review content and official-change notices in both apps, with the same wording.

**Included:** review sections and item notices on Windows and Android.

**Excluded:** shared rules, package format, and attribution for 40kdc-data.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- Shared data is ready: `LibraryPreview.Summary` has `Counts` (now including `Detachments`, `Enhancements`, `Official changes`) and `NeedsCheck`. `OfficialChanges.ForObject` and `Status` (C11) work on the open library.
- Notice text for `WordingUnavailable`: `The official wording of this rule changed on <date>. The new wording is not available in GrimList yet.` For `Information`: `An official FAQ covers this rule (<date>).` Show nothing for `Updated`.
- Show notices where a unit, enhancement, Stratagem, detachment or army rule is read. Do not hide or alter the rule itself.
- The review must stay readable with hundreds of items: group by kind, show counts first, let the user open a group.
- Never show rules text from the checklist; it contains none.

## 3. Required reading

- `AGENTS.md`: repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan and its producer plans, Global handoff, and Known failures.
- `plans/DataManage/plan_02_costs_and_errata/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `src/GrimList.Desktop/SyncWindow.xaml.cs` and `src/GrimList.Mobile/MainPage.Sync.cs`: review views.
- `src/GrimList.Desktop/MainWindow.References.cs`, `src/GrimList.Desktop/RuleReferenceWindow.xaml.cs`: Windows rule display.
- `src/GrimList.Mobile/MainPage.References.cs`, `src/GrimList.Mobile/MainPage.Rules.cs`: Android rule display.
- `src/GrimList.Core/OfficialChanges.cs`: C11.

## 4. Preconditions

- Step `06` is `complete`.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Find the smallest shared place in each frontend where rule cards and datasheets are drawn.

## 6. Concrete work

1. Put the notice wording in one shared class in `src/GrimList.Application`, used by both frontends.
2. Add notices to both frontends, and grouped sections to both reviews.
3. Extend `SmokeChecks.LibrarySync.cs`: a cost change, an added detachment, an unmatched row and an official-change notice are visible, and the notice disappears after updated wording is applied.
4. Build Android. If the emulator is available, install the separate `com.grimlist.standalonetest` identity as recorded in plan 01 step 06 and check the review and one notice.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
dotnet build GrimList.slnx -m:1 -nr:false
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --data-package-only --lf-json
$smoke = Join-Path $PWD (".local\sync-smoke-" + [Guid]::NewGuid().ToString("N")); New-Item -ItemType Directory $smoke | Out-Null
dotnet run --project src/GrimList.Desktop/GrimList.Desktop.csproj -- --data-dir $smoke --smoke-test "$smoke\desktop.png" --library-sync-only
Get-Content "$smoke\desktop.png.result.txt"
dotnet build src/GrimList.Mobile/GrimList.Mobile.csproj -m:1 -nr:false -p:JavaSdkDirectory="C:\Program Files\Microsoft\jdk-21.0.12.101-hotspot" -p:AndroidSdkDirectory="$env:LOCALAPPDATA\Android\Sdk"
```

- Look at the captured image. Size exception: the same small display change is made on two platforms; keeping them together keeps the wording identical.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Update the review and notice sections of `docs/user-guide.md`.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- everything in `GrimList.DataLibrary/`
- `scripts/Test-StandaloneAndroid.py` must not be run: it clears `com.grimlist.mobile`

## 10. Exit, state, and handoff

- Both platforms show the same notices and groups.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: evidence for both platforms and the next prompt `prompt-08-final-package.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
