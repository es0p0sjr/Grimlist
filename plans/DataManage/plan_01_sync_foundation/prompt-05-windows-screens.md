# Prompt 05: Windows screens

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_01_sync_foundation`. Step: `05` (step).

Implement this step now. Do not produce another plan. Give Windows one Sync data button, a simple Manage data window, one review, and Restore.

**Included:** a new sync window, menu and toolbar changes, and a desktop smoke check.

**Excluded:** Android, removal of download code, and changes to shared services.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- Main Manage data shows only: last check time, one status line per source, **Sync data**, **Restore previous version**, and **Advanced**. No provider, layer, version, date or source field there.
- Pressing any **Sync data** entry starts the check at once. Nothing is checked at startup or in the background.
- The review shows counts by type, affected armies with before and after totals, items needing a check, and each source's status. One **Apply** saves everything. **Cancel** changes nothing.
- If there is nothing to apply, show the result message (for example `Everything is up to date`) and no review or Apply button.
- Shared services, already built: `LibrarySync.CheckAsync`/`LastCheck` (C4), `LibraryWorkflow.ApplyAsync`, `IArmyRepository.LibraryVersions(10)` and `LibraryWorkflow.PrepareRestoreAsync` (C5). `LibraryPreview.Summary` holds counts and `NeedsCheck`. Put no rule or merge logic in the frontend.
- Keep `ImportWindow` as the **Advanced** window with its present control names; many smoke checks find controls such as `RawText`, `PreviewButton` and `ApplyButton` by name.
- The `HttpClient` overload of `CheckAsync` is internal, and `GrimList.Application` shows its internals only to the tests. Add `InternalsVisibleTo` for `GrimList.Desktop` in `src/GrimList.Application/GrimList.Application.csproj`, for the smoke check only.
- Entries to change in `MainWindow`: the home toolbar and roster **Update data** buttons become **Sync data** and start at once; **Manage data** opens the new window; the **BSData ↗** link is removed.

## 3. Required reading

- `AGENTS.md`: repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan, Global handoff, and Known failures.
- `plans/DataManage/plan_01_sync_foundation/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `src/GrimList.Desktop/MainWindow.xaml` and `src/GrimList.Desktop/MainWindow.xaml.cs`: `GlobalTools`, `RosterUpdateButton`, `ManageData`, `CheckUpdates`, `OpenCommunity`.
- `src/GrimList.Desktop/ImportWindow.xaml.cs`: busy, stop, apply and refresh pattern.
- `src/GrimList.Desktop/SmokeChecks.Menus.cs`, `src/GrimList.Desktop/SmokeChecks.cs`: checks that use these entries.
- `docs/development.md` ("Desktop smoke checks").

## 4. Preconditions

- Steps `03` and `04` are `complete`; C4 and C5 exist.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Search `src` for `Update data`, `CheckUpdates` and `OpenCommunity` to list every text and caller.

## 6. Concrete work

1. Add `src/GrimList.Desktop/SyncWindow.xaml` and `.xaml.cs`, styled like the other windows, with states: idle, checking (with Stop), review, restore list, message.
2. Rewire `MainWindow` as listed. Unsaved roster changes must be handled exactly as the current import entry does. Refresh the open library after Apply.
3. Change user texts that say "Update data", including `src/GrimList.Core/ReferenceCatalogueCompatibility.cs` and `src/GrimList.Core/ReferenceIndex.cs`, to name **Sync data**.
4. Add `src/GrimList.Desktop/SmokeChecks.LibrarySync.cs` with focus flag `--library-sync-only`. Inject a fixture HTTP handler; the smoke check must not use the network. Cover start on press, review, Apply, up-to-date message, one failed source, restore, and Advanced opening `ImportWindow`. Update checks that named the old entries.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
dotnet build GrimList.slnx -m:1 -nr:false
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --library-sync-only --lf-json
$smoke = Join-Path $PWD (".local\sync-smoke-" + [Guid]::NewGuid().ToString("N")); New-Item -ItemType Directory $smoke | Out-Null
dotnet run --project src/GrimList.Desktop/GrimList.Desktop.csproj -- --data-dir $smoke --smoke-test "$smoke\desktop.png" --library-sync-only
Get-Content "$smoke\desktop.png.result.txt"
```

- Look at the captured image. If no desktop session is available, record the smoke check as not run.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Update the data sections of `docs/user-guide.md` and `README.md` for Windows, and the smoke flag list in `docs/testing.md`.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- everything in `GrimList.DataLibrary/`
- `src/GrimList.Mobile/`

## 10. Exit, state, and handoff

- No **Update data** or **BSData ↗** entry remains on Windows.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: the wording used on screen, smoke evidence, and the next prompt `prompt-06-android-screens.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
