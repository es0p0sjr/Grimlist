# STEP-16: Candidate package and integration check

## 1. Identity and objective

Kit: `plans/Erratas`. Type: Integration/edge step. Implement this step now. Do not write another plan.

Build a local candidate with the approved errata and prove the whole path on both platforms.

- **Included:** candidate package, included copy, copy of a real library, live runs, full regression, tree fingerprint.
- **Not included:** new features, publishing, version increase, installers.

**Maintenance policy**

- Correct a still-pending prompt only when repository evidence makes it incorrect or unexecutable. Record the change in `state.md` and report it to the user.
- Never edit a completed prompt retroactively.
- If evidence conflicts with a locked decision, scope, destructive behavior, public contract, material user choice, or safe execution order, stop and request direction.

**Command rule**

- Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish.
- If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts and decisions are authoritative. Read `plans/Erratas/plan.md` only if they conflict with the repository.

- The user approves errata with `scripts/review_errata.py`; approvals are in `GrimList.DataLibrary/compatibility/errata-approvals.json`. Only approved errata are in the package. Never approve for the user.
- The package is not published, so its address returns 404 and the app uses its included copy, `src/GrimList.Application/Resources/updates/grimlist-data-11e.json`. A live run needs the candidate there. Wahapedia and the official pages are real downloads.
- The revision must be new. `grimlist-data-11e-2026.12.29.1` and `.2` are used. A build without `--draft` binds the revision in `GrimList.DataLibrary/releases/`; it can never get other content.
- Never include 40kdc-data unit data: no `--datasheets`.
- Six examples to see in the finished library: Autarch and Autarch Wayleaper have `Tactical Leader (Once per battle round, per army)`; Battle Focus has the v1.7 Star Engines part on the card and on all 86 units (72 Aeldari, 14 Drukhari); Harbingers of Dread has seven new parts and the new introduction; Knight Despoiler has A 5, 15, 5, 10; the Strategic Commander rule is updated, not doubled; seven Death Guard units have it once.
- Points, DP, dispositions and enhancement costs are the same with and without the layer.
- Real library for a test: copy only `artifacts/database-backups/40kdc-pre-update-20261225-150206/windows-installed.sqlite` to a new folder in `.local/tests/`. Check its hash with `windows-installed.json`. Number the 12 armies; do not print their names.
- Live runs use disposable data: Windows with `--data-dir`, Android with `com.grimlist.standalonetest` on `Medium_Phone_API_35`. Send no user data.

## 3. Required reading

- `AGENTS.md`: app repository rules.
- `GrimList.DataLibrary/AGENTS.md`: Data Library rules.
- `GrimList.DataLibrary/README.md`: approval and build workflow.
- `GrimList.DataLibrary/compatibility/errata-approvals.json`: only counts per faction.
- `src/GrimList.Application/LibrarySync.cs`: source states.
- `tests/GrimList.Tests/OfficialErrataChecks.cs`: where to add the package check.
- `docs/testing.md`: sections Regression harness and Known failures.
- `docs/deployment.md`: only the parts about the included package.
- `plans/Erratas/state.md`: only the rows of STEP-15 and STEP-16, Current handoff, and Known failures.

Read only the named parts of large files. Follow a call into another file only when needed.

## 4. Preconditions

- STEP-15 is `complete` in `plans/Erratas/state.md`, and its output exists: All earlier steps and the user's approvals.
- `GrimList.DataLibrary/compatibility/errata-approvals.json` has approved errata, including the six examples. If not, set this step to `blocked`, tell the user which factions are open and give the commands.
- If a condition fails, stop, change no source file, and report it.

## 5. Initial actions

1. Run `git status --short` in both repositories. Keep all existing changes; most belong to the user.
2. Check that the named outputs of earlier steps exist and pass their focused check if in doubt.
3. Set only STEP-16 to `in_progress`.

## 6. Concrete work

1. Run the report again and check that it still matches the approvals. Then build the candidate with a new revision and check its review output.
2. Replace the included copy with the candidate. Update checks that name the old revision or hash.
3. Add a check to `OfficialErrataChecks.cs`: packaged library plus included package, without text in the output. It proves the values, names and counts of the six examples, unchanged costs, exact undo, and `WaitingForWording` without network.
4. Test the copy of the real library: sync, apply, reopen, restore the earlier version. All 12 armies keep their units and selections; list changed totals and validity by army number.
5. One live Sync data on Windows and one on Android. Record time, source states, pages read, numbers applied and waiting, and the second sync without changes. If a run is not possible, say exactly why.
6. Save the package size, sync time and library size before and after. Report a clear slowdown.
7. Correct only defects that this step proves. After the last correction run section 7 once.

## 7. Focused verification

PowerShell, from the app repository root:

```powershell
Push-Location GrimList.DataLibrary
python -B -m unittest discover -s tests
python -B -m grimdata validate master
python -B scripts/build_data_package.py --library ../src/GrimList.Application/Resources/packaged/library.json.gz --revision grimlist-data-11e-<new revision> --output dist/grimlist-data-11e-<new revision>
Pop-Location
dotnet build GrimList.slnx -m:1 -nr:false
dotnet build src/GrimList.Mobile/GrimList.Mobile.csproj -m:1 -nr:false -p:JavaSdkDirectory="C:\Program Files\Microsoft\jdk-21.0.12.101-hotspot" -p:AndroidSdkDirectory="$env:LOCALAPPDATA\Android\Sdk"
$env:JAVA_HOME = "C:\Program Files\Microsoft\jdk-21.0.12.101-hotspot"
# Every publish needs folders that do not exist yet (Step16Phone, then Step16Phone2). With old ones the APK builds but closes at start.
dotnet publish src/GrimList.Mobile/GrimList.Mobile.csproj -p:PublishProfile=Standalone "-p:PublishDir=$PWD/artifacts/errata-evidence/android-test/" "-p:JavaSdkDirectory=C:\Program Files\Microsoft\jdk-21.0.12.101-hotspot" "-p:AndroidSdkDirectory=$env:LOCALAPPDATA/Android/Sdk" -p:ApplicationId=com.grimlist.standalonetest "-p:ApplicationTitle=GrimList Standalone Test" -p:IntermediateOutputPath=obj/Step16Phone/ -p:OutputPath=bin/Step16Phone/ -p:NuGetAudit=false -p:UseSharedCompilation=false -m:1 -nr:false -v:minimal
$env:GRIMLIST_PDFTOTEXT = "C:\Program Files\Git\mingw64\bin\pdftotext.exe"
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-Regression.ps1 -LogPath artifacts/errata-evidence/regression.log
$smoke = Join-Path $PWD (".local\sync-smoke-" + [Guid]::NewGuid().ToString("N")); New-Item -ItemType Directory $smoke | Out-Null
dotnet run --project src/GrimList.Desktop/GrimList.Desktop.csproj -- --data-dir $smoke --smoke-test "$smoke\desktop.png" --library-sync-only
Get-Content "$smoke\desktop.png.result.txt"
New-Item -ItemType Directory -Force plans/Erratas/evidence | Out-Null
$rows = foreach ($repo in '.', 'GrimList.DataLibrary') {
  "# $repo $(git -C $repo rev-parse HEAD)"
  foreach ($line in git -C $repo -c core.quotepath=off status --porcelain -uall) {
    $path = $line.Substring(3).Trim('"'); $full = Join-Path $repo $path
    if ($path -notlike 'plans/Erratas/*') {
      $hash = if (Test-Path -LiteralPath $full -PathType Leaf) { git -C $repo hash-object -- $path } else { 'missing' }
      "$($line.Substring(0,2)) $hash $path" } } }
$rows | Out-File plans/Erratas/evidence/tree-16.txt -Encoding utf8
(Get-FileHash plans/Erratas/evidence/tree-16.txt).Hash
```

- The full regression takes more than 10 minutes. Give it a limit of at least 60 minutes. Only the failures in Known failures are allowed.
- Replace `<new revision>` with an unused date and number, for example `2026.12.30.1`. Check `releases/` and `dist/` first.
- **Tree fingerprint:** save the file above after the last change. In the STEP-16 row, record its hash and each command with its result.
- Compare each failure with Known failures first. Report exactly what ran and what did not.

## 8. Documentation sync

Only facts that this step proves (new counts, known failures) in `docs/testing.md`. STEP-17 owns the rest.

## 9. Forbidden paths

- `.local/` (live user data); only new folders in `.local/tests/` or `.local/sync-*` are allowed
- existing files in `tests/fixtures/`; only `manifest.json` may get new rows
- `GrimList.DataLibrary/`: `preview/`, `baselines/`, `evidence/`, `.validation/`, existing files in `.work/` (except `.work/errata-review/`), `dist/` and `releases/`
- `plans/DataManage/`, completed prompts, `Directory.Build.props`, version fields, `.claude/settings.local.json`
- `scripts/Test-StandaloneAndroid.py` and `scripts/Publish-StandaloneAndroidTest.ps1` must not be run: they clear app data or delete older builds
- no commit, push, stash, reset, checkout, clean, publish or upload; no destructive command
- publishing, uploading, installers, version numbers

## 10. Exit, state, and handoff

- Each acceptance item that needs a run has recorded evidence.
- `plans/Erratas/evidence/tree-16.txt` exists.
- Set the STEP-16 row to `complete` or `blocked`, with changed paths and each command with its result. Never rewrite the row of a completed step.
- Replace Current handoff (150 words at most): result, facts the next step needs, open problems, and the next prompt, `prompt-17-final-audit.md`.

## 11. Final response

Report the outcome, changed files, commands with results, risks or blockers, state changes, and every pending prompt you changed. Do not claim that later steps are done.
