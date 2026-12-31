# STEP-12: Apply official wording

## 1. Identity and objective

Kit: `plans/Erratas`. Type: Implementation step. Implement this step now. Do not write another plan.

Download approved wording during Sync data and apply it to abilities, Stratagems, enhancements and detachment rules.

- **Included:** `SetText`, `EditText`, `AddAbility` with wording, new names, missing wording.
- **Not included:** named rule parts and army rule copies; screens' layout.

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
- `OfficialErrata.WordingNeeded(dataset, layer)` returns the pages and entries whose wording is not yet in the layer's `Texts`. Sync data downloads only those pages, after the user pressed the button. Checked wording stays in `Texts`, so the next sync needs no download.
- Only an exact match is used. A changed, missing or offline page gives `WaitingForWording`: old text, notice, and a line in the review. Other errata continue.
- If one part of an erratum does not fit the installed data, none of it is applied and it is listed with a reason. Never guess. An erratum with numbers and wording therefore waits as a whole when its wording is missing.
- If the installed text already contains the wording, no download is needed; the state is `AlreadyCorrect`.
- If `Before` no longer matches: `SetText` still applies and the review lists the new source text. `EditText` applies only if `Find` occurs exactly once; otherwise `DoesNotFit`.
- Stratagems keep `WHEN:`, `TARGET:`, `EFFECT:` and `RESTRICTIONS:` in `Text`. The `Details` members stay empty, as installed.
- `NewName` is a text reference too. A name of 8 or more words, such as the Autarch example, comes from the page like `Wording`. It changes the shown name only. The card keeps its stored `Details.Id`, cost and detachment. Saved armies select an enhancement by detachment and name (`EnhancementSelection`). The selection must still work after the rename and after its undo. If that cannot be done safely in Core, the erratum gets `DoesNotFit` with the reason `name-change`, and you report it.
- A local package file (Advanced) starts no download; its wording errata wait for the next Sync data.
- Official wording stays in the local library. Never log it. No test sends anything to the real site.
- Tests use disposable data directories and invented text. New fixtures get their SHA-256 in `tests/fixtures/manifest.json`; existing fixtures never change.

## 3. Required reading

- `AGENTS.md`: app repository rules.
- `src/GrimList.Core/OfficialErrata.cs`: `Apply`, `Texts`.
- `src/GrimList.Core/OfficialErrataEffects.cs`: runs after a text change.
- `src/GrimList.Application/OfficialUpdatesClient.cs`: from STEP-11.
- `src/GrimList.Application/LibrarySync.cs`: where errata are applied; source status lines.
- `src/GrimList.Application/DataPackageUpdate.cs`: `ComposeErrata`.
- `src/GrimList.Core/Enhancements.cs`: `EnhancementSelection` and its lookup.
- `src/GrimList.Core/OfficialCosts.cs`: costs stay with the renamed card.
- `docs/data-and-storage.md`: sections Network boundaries and Refresh Wahapedia stratagems.
- `plans/Erratas/state.md`: only the rows of STEP-11 and STEP-12, Current handoff, and Known failures.

Read only the named parts of large files. Follow a call into another file only when needed.

## 4. Preconditions

- STEP-11 is `complete` in `plans/Erratas/state.md`, and its output exists: `OfficialUpdatesClient`, `TextReference`, effect rule.
- If a condition fails, stop, change no source file, and report it.

## 5. Initial actions

1. Run `git status --short` in both repositories. Keep all existing changes; most belong to the user.
2. Check that the named outputs of earlier steps exist and pass their focused check if in doubt.
3. Set only STEP-12 to `in_progress`.

## 6. Concrete work

1. Complete `SetText`, `EditText` and `AddAbility` in `Apply`, and add `WordingNeeded`.
2. Use the client in `LibrarySync`, with one status line for the official pages (`Official rules pages`).
3. Keep saved enhancement selections working after a rename.
4. Extend `OfficialErrataChecks.cs`: rename on two units (Autarch pattern); each text type; changed page; 404; offline; cancel during the download; second sync without download; mixed erratum; new source text; renamed enhancement in a saved army, then undo; later Stratagem update keeps the erratum; costs unchanged.

## 7. Focused verification

PowerShell, from the app repository root:

```powershell
dotnet build GrimList.slnx -m:1 -nr:false
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --official-errata-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --library-sync-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --stratagem-refresh-only --lf-json
```

- Expected: all pass. These are fixture tests, not proof of a live download.
- Compare each failure with Known failures first. Report exactly what ran and what did not.

## 8. Documentation sync

`docs/data-and-storage.md` (wording and its limits), `docs/architecture.md`.

## 9. Forbidden paths

- `.local/` (live user data); only new folders in `.local/tests/` or `.local/sync-*` are allowed
- existing files in `tests/fixtures/`; only `manifest.json` may get new rows
- `GrimList.DataLibrary/`: `preview/`, `baselines/`, `evidence/`, `.validation/`, existing files in `.work/` (except `.work/errata-review/`), `dist/` and `releases/`
- `plans/DataManage/`, completed prompts, `Directory.Build.props`, version fields, `.claude/settings.local.json`
- `scripts/Test-StandaloneAndroid.py` and `scripts/Publish-StandaloneAndroidTest.ps1` must not be run: they clear app data or delete older builds
- no commit, push, stash, reset, checkout, clean, publish or upload; no destructive command
- `GrimList.DataLibrary/`

## 10. Exit, state, and handoff

- Wrong, missing and offline pages change nothing and leave a clear state.
- Set the STEP-12 row to `complete` or `blocked`, with changed paths and each command with its result. Never rewrite the row of a completed step.
- Replace Current handoff (150 words at most): result, facts the next step needs, open problems, and the next prompt, `prompt-13-rule-parts-and-notices.md`.

## 11. Final response

Report the outcome, changed files, commands with results, risks or blockers, state changes, and every pending prompt you changed. Do not claim that later steps are done.
