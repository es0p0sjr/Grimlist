# STEP-15: Android screens

## 1. Identity and objective

Kit: `plans/Erratas`. Type: Implementation step. Implement this step now. Do not write another plan.

Give Android the same review, notices and dates as Windows.

- **Included:** review page, notices with dates, emulator check.
- **Not included:** Windows; any rule or merge logic.

**Maintenance policy**

- Correct a still-pending prompt only when repository evidence makes it incorrect or unexecutable. Record the change in `state.md` and report it to the user.
- Never edit a completed prompt retroactively.
- If evidence conflicts with a locked decision, scope, destructive behavior, public contract, material user choice, or safe execution order, stop and request direction.

**Command rule**

- Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish.
- If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts and decisions are authoritative. Read `plans/Erratas/plan.md` only if they conflict with the repository.

- Both platforms use the same shared texts (`ReviewGroups`, `OfficialNotices`) and show the same results. Put no rule logic in the frontend.
- Applied or already correct: `Official erratum of <date> applied.` in a quiet style. Not applied: `This rule changed officially on <date>. The official rule applies; the text here may be out of date.` in the present notice style (`Ui.WithNotice`). Lore-only: nothing.
- Places: units, abilities, Stratagems, enhancements, detachment rules and army rules, in `MainPage.Unit.cs`, `MainPage.Rules.cs` and `MainPage.References.cs`.
- The review is in `MainPage.Sync.cs`: old and new value, date, errata that were not applied with their reasons. One **Apply**. Back or **Cancel** changes nothing.
- Long text wraps and scrolls on a phone. Large lists load in parts, as the page does today. Keep work off the UI thread. Attach round-swipe gestures only to the fixed heading.
- The warning about an effect that is not calculated must be visible on the unit. Existing automation IDs stay.
- Use only the test identity `com.grimlist.standalonetest` on the emulator `Medium_Phone_API_35`. Never start, clear or install over `com.grimlist.mobile`.
- Apply on the emulator took about 2.5 minutes in the earlier work.
- Until STEP-16 the app's included package has no errata. Show invented errata with a local package file through **Advanced**; put it in a disposable folder.

## 3. Required reading

- `AGENTS.md`: app repository rules.
- `src/GrimList.Application/OfficialNotices.cs`: texts.
- `src/GrimList.Desktop/SyncWindow.xaml.cs`: wording and order to match.
- `src/GrimList.Mobile/MainPage.Sync.cs`: review.
- `src/GrimList.Mobile/MainPage.Unit.cs`: notices on a unit.
- `src/GrimList.Mobile/MainPage.Rules.cs`: notices on rules.
- `src/GrimList.Mobile/MainPage.References.cs`: notices on references.
- `docs/android-architecture.md`: only its UI part.
- `plans/Erratas/state.md`: only the rows of STEP-14 and STEP-15, Current handoff, and Known failures.

Read only the named parts of large files. Follow a call into another file only when needed.

## 4. Preconditions

- STEP-14 is `complete` in `plans/Erratas/state.md`, and its output exists: Shared texts; Windows layout as reference.
- If a condition fails, stop, change no source file, and report it.

## 5. Initial actions

1. Run `git status --short` in both repositories. Keep all existing changes; most belong to the user.
2. Check that the named outputs of earlier steps exist and pass their focused check if in doubt.
3. Set only STEP-15 to `in_progress`.

## 6. Concrete work

1. Show the errata group and the not-applied list as on Windows.
2. Add the two notice styles in every place above.
3. Publish the test identity with the command below. Before installing, check that the package name of the APK is `com.grimlist.standalonetest`. Install with `adb -s <emulator> install -r <apk>`.
4. On the emulator: import an invented package, read the review, Cancel, Apply, open a changed unit and rule, close and open the app. Compare texts with Windows.
5. If the emulator cannot run, report what is not proven. The build alone is not a screen check.

## 7. Focused verification

PowerShell, from the app repository root:

```powershell
dotnet build src/GrimList.Mobile/GrimList.Mobile.csproj -m:1 -nr:false -p:JavaSdkDirectory="C:\Program Files\Microsoft\jdk-21.0.12.101-hotspot" -p:AndroidSdkDirectory="$env:LOCALAPPDATA\Android\Sdk"
$env:JAVA_HOME = "C:\Program Files\Microsoft\jdk-21.0.12.101-hotspot"
dotnet publish src/GrimList.Mobile/GrimList.Mobile.csproj -p:PublishProfile=Standalone "-p:PublishDir=$PWD/artifacts/errata-evidence/android-test/" "-p:JavaSdkDirectory=C:\Program Files\Microsoft\jdk-21.0.12.101-hotspot" "-p:AndroidSdkDirectory=$env:LOCALAPPDATA/Android/Sdk" -p:ApplicationId=com.grimlist.standalonetest "-p:ApplicationTitle=GrimList Standalone Test" -p:IntermediateOutputPath=obj/StandalonePhone/ -p:OutputPath=bin/StandalonePhone/ -p:NuGetAudit=false -p:UseSharedCompilation=false -m:1 -nr:false -v:minimal
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --official-errata-only --lf-json
```

- Expected: build and check pass. No physical phone is tested; say so.
- Compare each failure with Known failures first. Report exactly what ran and what did not.

## 8. Documentation sync

`docs/user-guide.md` (Android parts), `docs/android-architecture.md` if the page structure changes.

## 9. Forbidden paths

- `.local/` (live user data); only new folders in `.local/tests/` or `.local/sync-*` are allowed
- existing files in `tests/fixtures/`; only `manifest.json` may get new rows
- `GrimList.DataLibrary/`: `preview/`, `baselines/`, `evidence/`, `.validation/`, existing files in `.work/` (except `.work/errata-review/`), `dist/` and `releases/`
- `plans/DataManage/`, completed prompts, `Directory.Build.props`, version fields, `.claude/settings.local.json`
- `scripts/Test-StandaloneAndroid.py` and `scripts/Publish-StandaloneAndroidTest.ps1` must not be run: they clear app data or delete older builds
- no commit, push, stash, reset, checkout, clean, publish or upload; no destructive command
- `GrimList.DataLibrary/`
- `src/GrimList.Desktop/`
- `src/GrimList.Core/`, except for a defect that this step proves

## 10. Exit, state, and handoff

- Android shows the same states and texts as Windows, or the missing proof is named.
- Set the STEP-15 row to `complete` or `blocked`, with changed paths and each command with its result. Never rewrite the row of a completed step.
- Replace Current handoff (150 words at most): result, facts the next step needs, open problems, and the next prompt, `prompt-16-integration-gate.md`.

## 11. Final response

Report the outcome, changed files, commands with results, risks or blockers, state changes, and every pending prompt you changed. Do not claim that later steps are done.
