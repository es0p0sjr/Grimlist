# STEP-17: Documentation and final audit

## 1. Identity and objective

Kit: `plans/Erratas`. Type: Final audit. Audit now.

Bring the documents up to date, decide each acceptance item on evidence, and reconcile Git.

- **Included:** canonical documents, acceptance and traceability, reuse of evidence, small corrections of proven defects.
- **Not included:** new features, new rules, publishing.

**Maintenance policy**

- Correct a still-pending prompt only when repository evidence makes it incorrect or unexecutable. Record the change in `state.md` and report it to the user.
- Never edit a completed prompt retroactively.
- If evidence conflicts with a locked decision, scope, destructive behavior, public contract, material user choice, or safe execution order, stop and request direction.

**Command rule**

- Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish.
- If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts and decisions are authoritative. Read `plans/Erratas/plan.md` only if they conflict with the repository or where section 3 names it.

- Official data is always right. An erratum that is not applied keeps the old text with a notice. The user approves. The package has no rules text. Corrected values are a separate layer that can be undone.
- STEP-16 saved a tree fingerprint and the results of the broad checks. **Reuse:** make a new fingerprint and compare. If no file that a check covers has changed, cite that result. If files changed, run only the affected checks. Record what you reused, from which step, and the list of changed paths. If no fingerprint matches, run the broad checks once.
- **Screen suites:** run the full desktop smoke and the Android walk-through again only if shared layout, global styles, app shell or shared fixtures changed after STEP-16. Otherwise run only affected checks. Record the decision.
- **Documents:** earlier steps updated their own parts. Check them against the code; do not write everything again. Record what you checked.
- Compare each failure with Known failures. Do not investigate a matching one again.
- Fixture tests are not proof of a live download. An item without evidence stays open and is reported.
- The user commits. Changed files belong to one of three groups: this kit, this implementation, or the user's earlier work (`plans/Erratas/evidence/tree-00.txt`). A file from the user's list whose hash changed is in two groups.

## 3. Required reading

- `AGENTS.md`: app repository rules.
- `GrimList.DataLibrary/AGENTS.md`: Data Library rules.
- `plans/Erratas/plan.md`: sections 1, 9 and 12: the audit basis.
- `docs/data-and-storage.md`: errata, package and network parts.
- `docs/architecture.md`: sync and recovery order.
- `GrimList.DataLibrary/FORMAT.md`: new section.
- `GrimList.DataLibrary/README.md`: workflow.
- `plans/Erratas/state.md`: the rows of every step.

Check the errata parts of the other documents in Documentation sync by search, not by reading whole files.

## 4. Preconditions

- STEP-16 is `complete` in `plans/Erratas/state.md`, and its output exists: Fingerprint and results of STEP-16.
- If a condition fails, stop, change no source file, and report it.

## 5. Initial actions

1. Run `git status --short` in both repositories. Keep all existing changes; most belong to the user.
2. Check that the named outputs of earlier steps exist and pass their focused check if in doubt.
3. Set only STEP-17 to `in_progress`.

## 6. Concrete work

1. Make the new fingerprint and decide what to reuse.
2. Finish the documents in section 8. Use plain, exact text; examples in user documents contain no official rules text.
3. Tick each item in section 9 of `plan.md` only with evidence: check, step and result. Compare requirement, step and evidence in section 12.
4. Check that no rules text is in Git: package, approvals, fixtures, documents and `plans/`. Check that `.claude/settings.local.json` is not staged and reports are ignored.
5. Check that `plans/DataManage/`, old fixtures, `releases/` files and version numbers are unchanged, compared with `tree-00.txt`.
6. List the changed paths of both repositories in the three groups above.
7. Correct only small defects that the audit proves, and run the affected check again.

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
$rows | Out-File plans/Erratas/evidence/tree-17.txt -Encoding utf8
(Get-FileHash plans/Erratas/evidence/tree-17.txt).Hash
Compare-Object (Get-Content plans/Erratas/evidence/tree-16.txt) (Get-Content plans/Erratas/evidence/tree-17.txt)
dotnet build GrimList.slnx -m:1 -nr:false
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --official-errata-only --lf-json
Push-Location GrimList.DataLibrary
python -B -m unittest tests.test_data_package tests.test_review_errata
git status --short
Pop-Location
git diff --check
git status --short
```

- Always run the build and the focused checks above. Run others only as the reuse rule says.
- If no fingerprint matches, run the commands of `plans/Erratas/prompt-16-integration-gate.md` section 7, without building another candidate.
- Compare each failure with Known failures first. Report exactly what ran and what did not.

## 8. Documentation sync

`AGENTS.md` (only where needed), `README.md`, `docs/data-and-storage.md`, `docs/architecture.md`, `docs/data-model.md`, `docs/effective-datasheets.md`, `docs/interfaces.md`, `docs/testing.md`, `docs/user-guide.md`, `docs/conventions.md`, `docs/codebase-structure.md`, `GrimList.DataLibrary/AGENTS.md`, `GrimList.DataLibrary/README.md`, `GrimList.DataLibrary/FORMAT.md`.

## 9. Forbidden paths

- `.local/` (live user data); only new folders in `.local/tests/` or `.local/sync-*` are allowed
- existing files in `tests/fixtures/`; only `manifest.json` may get new rows
- `GrimList.DataLibrary/`: `preview/`, `baselines/`, `evidence/`, `.validation/`, existing files in `.work/` (except `.work/errata-review/`), `dist/` and `releases/`
- `plans/DataManage/`, completed prompts, `Directory.Build.props`, version fields, `.claude/settings.local.json`
- `scripts/Test-StandaloneAndroid.py` and `scripts/Publish-StandaloneAndroidTest.ps1` must not be run: they clear app data or delete older builds
- no commit, push, stash, reset, checkout, clean, publish or upload; no destructive command
- publishing, uploading, installers, version numbers

## 10. Exit, state, and handoff

- Each acceptance item is ticked with evidence or reported as open.
- The user has the list of changed files and the remaining manual tasks: review, commit, publish.
- Set the STEP-17 row to `complete` or `blocked`, with changed paths and each command with its result. Never rewrite the row of a completed step.
- Replace Current handoff (150 words at most): result, facts the next step needs, open problems, and the kit is finished, and what the user still has to do.

## 11. Final response

Report the outcome, changed files, commands with results, risks or blockers, state changes, and every pending prompt you changed. Do not claim that later steps are done.
