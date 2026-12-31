# STEP-14: Windows screens

## 1. Identity and objective

Kit: `plans/Erratas`. Type: Implementation step. Implement this step now. Do not write another plan.

Show errata clearly in the Windows review and on each changed rule.

- **Included:** review window, notices with dates, smoke checks.
- **Not included:** Android; any rule or merge logic.

**Maintenance policy**

- Correct a still-pending prompt only when repository evidence makes it incorrect or unexecutable. Record the change in `state.md` and report it to the user.
- Never edit a completed prompt retroactively.
- If evidence conflicts with a locked decision, scope, destructive behavior, public contract, material user choice, or safe execution order, stop and request direction.

**Command rule**

- Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish.
- If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts and decisions are authoritative. Read `plans/Erratas/plan.md` only if they conflict with the repository.

- The process stays: **Sync data**, one review with old and new values, one **Apply**. No new window and no second confirmation.
- The shared code gives all texts: `ReviewGroups` (kind `Official errata`, needs-check list, notes) and `OfficialNotices`. Put no rule logic in the frontend.
- Applied or already correct: `Official erratum of <date> applied.` in a quiet style. Not applied: `This rule changed officially on <date>. The official rule applies; the text here may be out of date.` in the present notice style. Lore-only: nothing.
- Places: units, abilities, Stratagems, enhancements, detachment rules and army rules, in the roster, in Play mode and in the references, wherever `OfficialNotice` is used today.
- Long old and new wording must wrap and scroll. The window must work at its minimum size and with the keyboard. Many errata must not freeze it; keep work off the UI thread.
- The warning about an effect that is not calculated comes from `Profile.Warnings` and must be visible on the unit.
- Existing automation IDs stay.
- Smoke checks use a disposable data directory. `.local` itself is the user's live library.

## 3. Required reading

- `AGENTS.md`: app repository rules.
- `src/GrimList.Application/OfficialNotices.cs`: texts.
- `src/GrimList.Desktop/SyncWindow.xaml.cs`: review; also `SyncWindow.xaml`.
- `src/GrimList.Desktop/OfficialNotice.cs`: notice control.
- `src/GrimList.Desktop/MainWindow.xaml.cs`: only the uses of `OfficialNotice`.
- `src/GrimList.Desktop/MainWindow.Enhancements.cs`: only the uses of `OfficialNotice`.
- `src/GrimList.Desktop/DetachmentSelector.xaml.cs`: only the uses of `OfficialNotice`.
- `src/GrimList.Desktop/SmokeChecks.LibrarySync.cs`: sync and notice checks.
- `docs/user-guide.md`: sections Update your library with Sync data and Official change notices.
- `plans/Erratas/state.md`: only the rows of STEP-13 and STEP-14, Current handoff, and Known failures.

Read only the named parts of large files. Follow a call into another file only when needed.

## 4. Preconditions

- STEP-13 is `complete` in `plans/Erratas/state.md`, and its output exists: `ReviewGroups`, `OfficialNotices`.
- If a condition fails, stop, change no source file, and report it.

## 5. Initial actions

1. Run `git status --short` in both repositories. Keep all existing changes; most belong to the user.
2. Check that the named outputs of earlier steps exist and pass their focused check if in doubt.
3. Set only STEP-14 to `in_progress`.

## 6. Concrete work

1. Show the errata group with old value, new value and date, and the list of errata that were not applied with their reasons.
2. Give `OfficialNotice` the two styles and use it in every place above.
3. Extend `SmokeChecks.LibrarySync.cs` with invented errata: review lines, long text, Cancel, Apply, notice in both styles, unit warning.
4. Look at the created screenshot and correct cut-off or overlapping text.

## 7. Focused verification

PowerShell, from the app repository root:

```powershell
dotnet build GrimList.slnx -m:1 -nr:false
$smoke = Join-Path $PWD (".local\sync-smoke-" + [Guid]::NewGuid().ToString("N")); New-Item -ItemType Directory $smoke | Out-Null
dotnet run --project src/GrimList.Desktop/GrimList.Desktop.csproj -- --data-dir $smoke --smoke-test "$smoke\desktop.png" --library-sync-only
Get-Content "$smoke\desktop.png.result.txt"
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --library-sync-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --official-errata-only --lf-json
```

- The result file must report success. A smoke check in an agent session does not prove what the user sees on the desktop; say so.
- Compare each failure with Known failures first. Report exactly what ran and what did not.

## 8. Documentation sync

`docs/user-guide.md` (Windows parts).

## 9. Forbidden paths

- `.local/` (live user data); only new folders in `.local/tests/` or `.local/sync-*` are allowed
- existing files in `tests/fixtures/`; only `manifest.json` may get new rows
- `GrimList.DataLibrary/`: `preview/`, `baselines/`, `evidence/`, `.validation/`, existing files in `.work/` (except `.work/errata-review/`), `dist/` and `releases/`
- `plans/DataManage/`, completed prompts, `Directory.Build.props`, version fields, `.claude/settings.local.json`
- `scripts/Test-StandaloneAndroid.py` and `scripts/Publish-StandaloneAndroidTest.ps1` must not be run: they clear app data or delete older builds
- no commit, push, stash, reset, checkout, clean, publish or upload; no destructive command
- `GrimList.DataLibrary/`
- `src/GrimList.Mobile/`
- `src/GrimList.Core/`, except for a defect that this step proves

## 10. Exit, state, and handoff

- Review and notices are visible and readable on Windows.
- Set the STEP-14 row to `complete` or `blocked`, with changed paths and each command with its result. Never rewrite the row of a completed step.
- Replace Current handoff (150 words at most): result, facts the next step needs, open problems, and the next prompt, `prompt-15-android-screens.md`.

## 11. Final response

Report the outcome, changed files, commands with results, risks or blockers, state changes, and every pending prompt you changed. Do not claim that later steps are done.
