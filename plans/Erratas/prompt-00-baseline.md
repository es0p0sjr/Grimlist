# STEP-00: Record the starting point

## 1. Identity and objective

Kit: `plans/Erratas`. Type: Baseline. Do these checks now.

Record the exact starting state of both repositories, confirm the facts this plan uses, and fill the Known failures table.

- **Included:** read-only checks, evidence in `plans/Erratas/`, evidence-based corrections of facts in pending prompts.
- **Not included:** any change to application, Data Library, test or documentation files.

**Maintenance policy**

- Correct a still-pending prompt only when repository evidence makes it incorrect or unexecutable. Record the change in `state.md` and report it to the user.
- Never edit a completed prompt retroactively.
- If evidence conflicts with a locked decision, scope, destructive behavior, public contract, material user choice, or safe execution order, stop and request direction.

**Command rule**

- Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish.
- If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts and decisions are authoritative. Read `plans/Erratas/plan.md` only if they conflict with the repository or where section 3 names it.

- Both repositories are on `sync-data-baseline` with uncommitted work that belongs to the user. App `HEAD` was `c44731d` (111 changed paths), Data Library `HEAD` `5c8ca24` (23) when the kit was written.
- No session commits. A hash of every changed file replaces a commit, so later changes can be told apart.
- `GrimList.DataLibrary/` is a separate Git repository that the app repository ignores. Check both.
- Locked decisions in `plans/Erratas/plan.md` section 3 cannot be changed here.
- Facts to confirm: `match_heading` rejects a heading with several units; `DataPackageRelease` ignores unknown sections; `Dataset` members other than units and cards are stored whole by `CatalogueStorage`; `LibrarySync.RunAsync` composes data, Stratagems, then the checklist; the harness has no `--official-errata-only` flag yet.

## 3. Required reading

- `AGENTS.md`: app repository rules.
- `GrimList.DataLibrary/AGENTS.md`: Data Library rules.
- `plans/Erratas/plan.md`: sections 2, 5 and 7: the facts to confirm (only this step reads them).
- `GrimList.DataLibrary/scripts/mfm_errata.py`: `read_entries`, `match_heading`, `compose_errata`.
- `GrimList.DataLibrary/scripts/build_data_package.py`: `compose`, `validate`.
- `src/GrimList.Application/LibrarySync.cs`: `RunAsync` order.
- `src/GrimList.Application/DataPackageRelease.cs`: unknown sections.
- `tests/GrimList.Tests/Program.cs`: early-exit flags.
- `docs/testing.md`: section Known failures.
- `plans/Erratas/state.md`: the whole file, still empty.

Read only the named parts of large files. Follow a call into another file only when needed.

## 4. Preconditions

- No step has started: every row in `plans/Erratas/state.md` is `pending`.
- If a condition fails, stop, change no source file, and report it.

## 5. Initial actions

1. Run `git status --short` in both repositories. Keep all existing changes; most belong to the user.
2. Set only STEP-00 to `in_progress`.

## 6. Concrete work

1. Run the fingerprint block in section 7 and keep its file.
2. Confirm each fact in the digest by reading the named code. Confirm that every path in `plans/Erratas/plan.md` section 7 exists.
3. Confirm that the archived official pages exist in `GrimList.DataLibrary/evidence/official-40k-poll/`, and that `git check-ignore` covers `artifacts/`, `GrimList.DataLibrary/evidence/` and `GrimList.DataLibrary/.work/`.
4. Run the checks in section 7. For each failure, fill or confirm a row in Known failures: test and command, signature, classification (`pre-existing`, `environment-gated` or `flaky`) and evidence.
5. If a fact is wrong, correct `plan.md` or the pending prompt and record it in Prompt changes. If it conflicts with a locked decision, stop and ask.

## 7. Focused verification

PowerShell, from the app repository root:

```powershell
New-Item -ItemType Directory -Force plans/Erratas/evidence | Out-Null
$rows = foreach ($repo in '.', 'GrimList.DataLibrary') {
  "# $repo $(git -C $repo rev-parse HEAD)"
  foreach ($line in git -C $repo -c core.quotepath=off status --porcelain -uall) {
    $path = $line.Substring(3).Trim('"'); $full = Join-Path $repo $path
    if ($path -notlike 'plans/Erratas/*') {
      $hash = if (Test-Path -LiteralPath $full -PathType Leaf) { git -C $repo hash-object -- $path } else { 'missing' }
      "$($line.Substring(0,2)) $hash $path" } } }
$rows | Out-File plans/Erratas/evidence/tree-00.txt -Encoding utf8
(Get-FileHash plans/Erratas/evidence/tree-00.txt).Hash
dotnet build GrimList.slnx -m:1 -nr:false
dotnet build src/GrimList.Mobile/GrimList.Mobile.csproj -m:1 -nr:false -p:JavaSdkDirectory="C:\Program Files\Microsoft\jdk-21.0.12.101-hotspot" -p:AndroidSdkDirectory="$env:LOCALAPPDATA\Android\Sdk"
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --data-package-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --library-sync-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --datasheet-package-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --rules-packs-only --lf-json
Push-Location GrimList.DataLibrary
python -B -m unittest discover -s tests
python -B -m grimdata validate master
Pop-Location
```

- Expected: both builds pass; 21, 26 and 9 passes for the first three harness runs; `--rules-packs-only` fails only with the known failure; 106 Data Library tests pass.
- The full regression is not run here. STEP-16 owns it.
- Compare each failure with Known failures first. Report exactly what ran and what did not.

## 8. Documentation sync

None. Only files in `plans/Erratas/` change.

## 9. Forbidden paths

- `.local/` (live user data); only new folders in `.local/tests/` or `.local/sync-*` are allowed
- existing files in `tests/fixtures/`; only `manifest.json` may get new rows
- `GrimList.DataLibrary/`: `preview/`, `baselines/`, `evidence/`, `.validation/`, existing files in `.work/` (except `.work/errata-review/`), `dist/` and `releases/`
- `plans/DataManage/`, completed prompts, `Directory.Build.props`, version fields, `.claude/settings.local.json`
- `scripts/Test-StandaloneAndroid.py` and `scripts/Publish-StandaloneAndroidTest.ps1` must not be run: they clear app data or delete older builds
- no commit, push, stash, reset, checkout, clean, publish or upload; no destructive command
- every file outside `plans/Erratas/`

## 10. Exit, state, and handoff

- `plans/Erratas/evidence/tree-00.txt` exists and its hash is in the STEP-00 row.
- Known failures is confirmed.
- Set the STEP-00 row to `complete` or `blocked`, with changed paths and each command with its result. Never rewrite the row of a completed step.
- Replace Current handoff (150 words at most): result, facts the next step needs, open problems, and the next prompt, `prompt-01-targets.md`.

## 11. Final response

Report the outcome, changed files, commands with results, risks or blockers, state changes, and every pending prompt you changed. Do not claim that later steps are done.
