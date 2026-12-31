# STEP-13: Apply rule parts and finish the notices

## 1. Identity and objective

Kit: `plans/Erratas`. Type: Implementation step. Implement this step now. Do not write another plan.

Change named parts of army rules on every copy, and give both platforms correct notices with the official date.

- **Included:** `ReplacePart`, `AddPart`, `RemovePart`, army rule copies, shared notice texts and checklist status.
- **Not included:** layout changes in the frontends.

**Maintenance policy**

- Correct a still-pending prompt only when repository evidence makes it incorrect or unexecutable. Record the change in `state.md` and report it to the user.
- Never edit a completed prompt retroactively.
- If evidence conflicts with a locked decision, scope, destructive behavior, public contract, material user choice, or safe execution order, stop and request direction.

**Command rule**

- Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish.
- If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts and decisions are authoritative. Read `plans/Erratas/plan.md` only if they conflict with the repository.

- `ReplacePart` finds the installed part with `Find` and replaces it. `AddPart` adds the part at the end of the rule, separated like the existing parts. `RemovePart` removes it. A text reference must match exactly one run of words; otherwise the whole erratum gets `DoesNotFit`.
- An army rule is one card and the same text as an ability on many units (Battle Focus 86: 72 Aeldari and 14 Drukhari; Harbingers of Dread 20). The package has one instruction for each copy. After applying, all copies are equal.
- Several errata can change one rule. They run in package order. Harbingers of Dread: one replaces seven parts, one the introduction; both stay. The original is the text before the first one.
- Battle Focus: Star Engines is added once, also after a second sync. If the part is already there with the same words, it is correct.
- Strategic Commander: the card is updated and seven units have the ability once.
- After a text change, `OfficialErrataEffects` switches off old computed effects.
- **Notices (CON-09).** Applied or already correct: `Official erratum of <date> applied.` and no warning. Not applied: `This rule changed officially on <date>. The official rule applies; the text here may be out of date.` Lore-only errata have no notice.
- The checklist has one row per erratum, for the page's own faction, and `ForObject` looks up faction and ID. A copy in another faction (Drukhari Battle Focus, a chapter's Outrider Squad) has no row. Take its notice from the layer: every target of an instruction, by its own `Faction` and `TargetId`, gets the text for the state of the erratum. Show each erratum once.
- `OfficialChanges.Status` compares the installed text with the fingerprint of the checklist. For part and small text edits that is not enough. If the layer says `Applied` or `AlreadyCorrect` for the same official ID and page faction, the status is `Updated`. The status is still worked out, never stored.
- Tests use disposable data directories and invented text. New fixtures get their SHA-256 in `tests/fixtures/manifest.json`; existing fixtures never change.

## 3. Required reading

- `AGENTS.md`: app repository rules.
- `src/GrimList.Core/OfficialErrata.cs`: `Apply`.
- `src/GrimList.Core/OfficialErrataEffects.cs`: effects.
- `src/GrimList.Core/OfficialChanges.cs`: `Status`, `ForObject`.
- `src/GrimList.Application/OfficialNotices.cs`: notice texts for both platforms.
- `src/GrimList.Application/LibraryReview.cs`: grouping of copies.
- `tests/GrimList.Tests/DataPackageChecks.cs`: existing notice checks.
- `docs/data-and-storage.md`: section Official errata checklist.
- `plans/Erratas/state.md`: only the rows of STEP-12 and STEP-13, Current handoff, and Known failures.

Read only the named parts of large files. Follow a call into another file only when needed.

## 4. Preconditions

- STEP-12 is `complete` in `plans/Erratas/state.md`, and its output exists: Text operations and page wording.
- If a condition fails, stop, change no source file, and report it.

## 5. Initial actions

1. Run `git status --short` in both repositories. Keep all existing changes; most belong to the user.
2. Check that the named outputs of earlier steps exist and pass their focused check if in doubt.
3. Set only STEP-13 to `in_progress`.

## 6. Concrete work

1. Add the three part operations to `Apply`.
2. Add the layer to `OfficialChanges.Status`, and the applied text with its date to `OfficialNotices`. Keep the present method names, so that the frontends still build.
3. Show army rule copies as one review line with a count.
4. Extend `OfficialErrataChecks.cs` with invented rules in the shape of the examples: seven parts plus introduction, added part, updated rule without duplicate, seven units with one existing; all copies equal; undo in reverse order; partly superseded; notices for each state, on a unit, a card, a detachment and a copy in another faction.

## 7. Focused verification

PowerShell, from the app repository root:

```powershell
dotnet build GrimList.slnx -m:1 -nr:false
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --official-errata-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --army-rules-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --data-package-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --library-sync-only --lf-json
```

- Expected: all pass, except a check of the old notice text that this step changes on purpose. Update that check and say so.
- Compare each failure with Known failures first. Report exactly what ran and what did not.

## 8. Documentation sync

`docs/data-and-storage.md` section Official errata checklist; `docs/conventions.md` if a shared helper changes.

## 9. Forbidden paths

- `.local/` (live user data); only new folders in `.local/tests/` or `.local/sync-*` are allowed
- existing files in `tests/fixtures/`; only `manifest.json` may get new rows
- `GrimList.DataLibrary/`: `preview/`, `baselines/`, `evidence/`, `.validation/`, existing files in `.work/` (except `.work/errata-review/`), `dist/` and `releases/`
- `plans/DataManage/`, completed prompts, `Directory.Build.props`, version fields, `.claude/settings.local.json`
- `scripts/Test-StandaloneAndroid.py` and `scripts/Publish-StandaloneAndroidTest.ps1` must not be run: they clear app data or delete older builds
- no commit, push, stash, reset, checkout, clean, publish or upload; no destructive command
- `GrimList.DataLibrary/`

## 10. Exit, state, and handoff

- All instruction types work.
- An applied erratum shows its date and no warning.
- Set the STEP-13 row to `complete` or `blocked`, with changed paths and each command with its result. Never rewrite the row of a completed step.
- Replace Current handoff (150 words at most): result, facts the next step needs, open problems, and the next prompt, `prompt-14-windows-screens.md`.

## 11. Final response

Report the outcome, changed files, commands with results, risks or blockers, state changes, and every pending prompt you changed. Do not claim that later steps are done.
