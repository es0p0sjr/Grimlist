# STEP-11: Read the official updates page in the app

## 1. Identity and objective

Kit: `plans/Erratas`. Type: Implementation step. Implement this step now. Do not write another plan.

Download an official updates page safely and read the same entries as the Data Library.

- **Included:** page parsing in Core, text references in C#, download client.
- **Not included:** using the wording in rules; screens.

**Maintenance policy**

- Correct a still-pending prompt only when repository evidence makes it incorrect or unexecutable. Record the change in `state.md` and report it to the user.
- Never edit a completed prompt retroactively.
- If evidence conflicts with a locked decision, scope, destructive behavior, public contract, material user choice, or safe execution order, stop and request direction.

**Command rule**

- Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish.
- If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts and decisions are authoritative. Read `plans/Erratas/plan.md` only if they conflict with the repository.

- **Text reference (CON-02).** Either `Literal` (7 words or fewer) or `{Words, WordsSha256, ExactSha256, Lead, Trail}`. Find the only run of `Words` words with that hash. `Lead` and `Trail` are the numbers of non-word characters before the first and after the last word that belong to the text. For `Wording` and `NewName`, the exact text must also match `ExactSha256`, because word hashes ignore signs such as `-1` and `3+`. Zero or several matches mean "does not fit".
- `OfficialUpdatesPage` (Core) returns entries: `EntryId`, version, date, heading, body. The body must equal, character for character, what `read_entries` returns in Python, because references depend on it.
- The page has no usable table in plain HTML. Its data is in script chunks `self.__next_f.push(...)`: JSON strings that join to rows `id:value`, with sized text rows `T<hex>,`. `page_rows` and `page_copies` in `mfm_costs.py` read these; `read_entries` walks the result. Entries of the visible page and all copies must agree; otherwise the page is refused.
- Never run page scripts. Never repair a page that does not match; refuse it.
- `OfficialUpdatesClient` (Application) downloads only `https://40k-rules.warhammer-community.com/en/<page>/updates`. `<page>` must be lower-case letters and hyphens. At most 16 MiB, no redirect to another host, existing time limit, at most four at a time. Reuse `LibrarySourceLinks.DownloadAsync` and the client of `LibraryWorkflow.CreateDownloadClient`, with the existing generic client name. Send no user or library data.
- Cancel stops all downloads. One failed page gives a status for that page and does not stop the others.
- Nothing calls the client yet, and nothing may run at startup or in the background.
- `text-reference-vectors.json` is the shared vector file from STEP-03. App fixtures are immutable once added.
- Tests use disposable data directories and invented text. New fixtures get their SHA-256 in `tests/fixtures/manifest.json`; existing fixtures never change.

## 3. Required reading

- `AGENTS.md`: app repository rules.
- `GrimList.DataLibrary/scripts/mfm_costs.py`: only `page_rows`, `page_copies`, `is_element`, `expand`.
- `GrimList.DataLibrary/scripts/mfm_errata.py`: only `nodes` to `parse_updates`.
- `GrimList.DataLibrary/tests/test_mfm_errata.py`: invented page builder.
- `src/GrimList.Core/TextFingerprint.cs`: existing hash rules.
- `src/GrimList.Application/LibrarySourceLinks.cs`: `DownloadAsync`.
- `src/GrimList.Application/LibraryWorkflow.cs`: only `CreateDownloadClient`.
- `tests/fixtures/manifest.json`: how a fixture is registered.
- `plans/Erratas/state.md`: only the rows of STEP-10 and STEP-11, Current handoff, and Known failures.

Read only the named parts of large files. Follow a call into another file only when needed.

## 4. Preconditions

- STEP-10 is `complete` in `plans/Erratas/state.md`, and its output exists: Shared vectors from STEP-03.
- If a condition fails, stop, change no source file, and report it.

## 5. Initial actions

1. Run `git status --short` in both repositories. Keep all existing changes; most belong to the user.
2. Check that the named outputs of earlier steps exist and pass their focused check if in doubt.
3. Set only STEP-11 to `in_progress`.

## 6. Concrete work

1. Add `src/GrimList.Core/OfficialUpdatesPage.cs` and `Locate` for the existing record `TextReference` in `TextFingerprint.cs`.
2. Create invented pages and the expected entries with a small Python test helper, and store them as new files in `tests/fixtures/official-updates/`, together with a copy of the reference vectors. The Data Library test and the C# check read the same content.
3. Add `src/GrimList.Application/OfficialUpdatesClient.cs`.
4. Extend `OfficialErrataChecks.cs`: vectors; accents, quotes, bullets, several versions, text rows, split chunks; broken, truncated and contradicting pages; wrong host, redirect, too large, error 404, cancel, one of three pages fails. Use a local HTTP handler.
5. If the ignored real pages exist, compare the C# result with the Python result once, by count and hash. Report it; do not add official text.

## 7. Focused verification

PowerShell, from the app repository root:

```powershell
dotnet build GrimList.slnx -m:1 -nr:false
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --official-errata-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --library-sync-only --lf-json
Push-Location GrimList.DataLibrary
python -B -m unittest discover -s tests
Pop-Location
```

- Expected: all pass. This proves the reader, not a live download.
- Compare each failure with Known failures first. Report exactly what ran and what did not.

## 8. Documentation sync

`docs/interfaces.md` or `docs/data-and-storage.md` section Network boundaries: the new address, when it is used, and its limits.

## 9. Forbidden paths

- `.local/` (live user data); only new folders in `.local/tests/` or `.local/sync-*` are allowed
- existing files in `tests/fixtures/`; only `manifest.json` may get new rows
- `GrimList.DataLibrary/`: `preview/`, `baselines/`, `evidence/`, `.validation/`, existing files in `.work/` (except `.work/errata-review/`), `dist/` and `releases/`
- `plans/DataManage/`, completed prompts, `Directory.Build.props`, version fields, `.claude/settings.local.json`
- `scripts/Test-StandaloneAndroid.py` and `scripts/Publish-StandaloneAndroidTest.ps1` must not be run: they clear app data or delete older builds
- no commit, push, stash, reset, checkout, clean, publish or upload; no destructive command
- `GrimList.DataLibrary/`, except one new test file and its data in `GrimList.DataLibrary/tests/`

## 10. Exit, state, and handoff

- C# and Python give the same entries and references for all shared vectors.
- Set the STEP-11 row to `complete` or `blocked`, with changed paths and each command with its result. Never rewrite the row of a completed step.
- Replace Current handoff (150 words at most): result, facts the next step needs, open problems, and the next prompt, `prompt-12-rule-wording.md`.

## 11. Final response

Report the outcome, changed files, commands with results, risks or blockers, state changes, and every pending prompt you changed. Do not claim that later steps are done.
