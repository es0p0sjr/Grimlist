# Prompt 06: Android screens

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_01_sync_foundation`. Step: `06` (step).

Implement this step now. Do not produce another plan. Give Android the same Sync data flow as Windows, using the same shared services and wording.

**Included:** the Library page, the menu entries, the review, and Restore on Android.

**Excluded:** Windows, removal of download code, and changes to shared services.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- Main Manage data shows only: last check time, one status line per source, **Sync data**, **Restore previous version**, and **Advanced**. No provider, layer, version, date or source field there.
- Pressing any **Sync data** entry starts the check at once. Nothing is checked at startup or in the background.
- The review shows counts by type, affected armies with before and after totals, items needing a check, and each source's status. One **Apply** saves everything. **Cancel** changes nothing.
- If there is nothing to apply, show the result message (for example `Everything is up to date`) and no review or Apply button.
- Shared services, already built: `LibrarySync.CheckAsync`/`LastCheck` (C4), `LibraryWorkflow.ApplyAsync`, `IArmyRepository.LibraryVersions(10)` and `LibraryWorkflow.PrepareRestoreAsync` (C5). `LibraryPreview.Summary` holds counts and `NeedsCheck`. Put no rule or merge logic in the frontend.
- Android applies through `ArmyWorkspace.ApplyLibraryAsync`, which can raise `LibraryRefreshException` after a successful save. Keep that handling.
- Menu entries: `menu-update` becomes **Sync data** and starts at once; `menu-library` opens Manage data; `menu-community` (BSData link) is removed.
- Keep automation IDs that still have a control. New IDs: `sync-data`, `sync-stop`, `sync-apply`, `sync-cancel`, `restore-version`, `library-advanced`.

## 3. Required reading

- `AGENTS.md`: repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan, Global handoff, and Known failures.
- `plans/DataManage/plan_01_sync_foundation/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `src/GrimList.Mobile/MainPage.Library.cs`: current library page and review.
- `src/GrimList.Mobile/MainPage.Menu.cs`: menu entries.
- `src/GrimList.Mobile/MainPage.Rules.cs`: texts that say "Update data".
- `src/GrimList.Mobile/MobileWorkspace.cs`: repository and apply access.
- `src/GrimList.Desktop/SyncWindow.xaml.cs`: wording and states to mirror.
- `docs/android-architecture.md` (UI section only).

## 4. Preconditions

- Step `05` is `complete`.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Search `src/GrimList.Mobile` for `Update data`, `menu-community` and `UpdatePublishedPoints`.

## 6. Concrete work

1. Add `src/GrimList.Mobile/MainPage.Sync.cs` with the main page, checking, review, restore and message states. Move today's tools to an **Advanced** view inside `MainPage.Library.cs`.
2. Rewire the menu and texts.
3. Keep work off the UI thread, keep Stop working, and handle the Back button: leaving a review changes nothing.
4. Check on the emulator with the separate identity only. Start `Medium_Phone_API_35` if it is not running, publish the test identity with the commands below, install it with `adb -s <emulator> install -r`, and walk through: Sync data, Stop, review, Cancel, Advanced, Restore list. This uses real sources, so describe it as a manual check of what happened that day. Never drive or clear `com.grimlist.mobile`.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
dotnet build src/GrimList.Mobile/GrimList.Mobile.csproj -m:1 -nr:false -p:JavaSdkDirectory="C:\Program Files\Microsoft\jdk-21.0.12.101-hotspot" -p:AndroidSdkDirectory="$env:LOCALAPPDATA\Android\Sdk"
$env:JAVA_HOME = "C:\Program Files\Microsoft\jdk-21.0.12.101-hotspot"
dotnet publish src/GrimList.Mobile/GrimList.Mobile.csproj -p:PublishProfile=Standalone "-p:PublishDir=$PWD/artifacts/sync-evidence/android-test/" "-p:JavaSdkDirectory=C:\Program Files\Microsoft\jdk-21.0.12.101-hotspot" "-p:AndroidSdkDirectory=$env:LOCALAPPDATA/Android/Sdk" -p:ApplicationId=com.grimlist.standalonetest "-p:ApplicationTitle=GrimList Standalone Test" -p:IntermediateOutputPath=obj/StandalonePhone/ -p:OutputPath=bin/StandalonePhone/ -p:NuGetAudit=false -p:UseSharedCompilation=false -m:1 -nr:false -v:minimal
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --library-sync-only --lf-json
```

- Before installing, confirm that the APK package is `com.grimlist.standalonetest`.
- A physical phone is not tested. Say so.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Update the Android data sections of `docs/user-guide.md` and `docs/android-architecture.md`.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- everything in `GrimList.DataLibrary/`
- `src/GrimList.Desktop/`
- `scripts/Test-StandaloneAndroid.py` must not be run: it clears `com.grimlist.mobile`
- `scripts/Publish-StandaloneAndroidTest.ps1` must not be run: it deletes older test builds

## 10. Exit, state, and handoff

- Windows and Android show the same states and wording.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: emulator evidence and the next prompt `prompt-07-remove-dead-downloads.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
