# STEP-10: Switch off old computed effects

## 1. Identity and objective

Kit: `plans/Erratas`. Type: Implementation step. Implement this step now. Do not write another plan.

Make sure that no computed bonus of a changed rule stays active without a warning.

- **Included:** stored modifiers of units and cards, warnings, undo.
- **Not included:** a new rules parser; wording downloads.

**Maintenance policy**

- Correct a still-pending prompt only when repository evidence makes it incorrect or unexecutable. Record the change in `state.md` and report it to the user.
- Never edit a completed prompt retroactively.
- If evidence conflicts with a locked decision, scope, destructive behavior, public contract, material user choice, or safe execution order, stop and request direction.

**Command rule**

- Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish.
- If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts and decisions are authoritative. Read `plans/Erratas/plan.md` only if they conflict with the repository.

- `Profile.Semantics` is `DatasheetSemantics(Choices, Modifiers, Version, Abilities, Attachments)`. `DatasheetModifier.Source` is a display name, not an ID. `ScopedAbility(Ability, Condition, Modifiers)` holds an ability with its effects. Cards can have their own `Modifiers`.
- Effects read from rule text at run time (`DatasheetRuleText`, `AttachedEffects`, `CompiledRuleText`) follow the new text by themselves. Stored modifiers do not.
- **After a rule text changes (CON-07):** remove the stored modifiers whose `Source` is that rule (normalized name, old name for a renamed rule); give the matching `ScopedAbility` the new text and no modifiers; remove the stored `Modifiers` of a changed card. Then the existing parser reads the new text.
- If the rule had an effect before and none is computed now, add to `Profile.Warnings` of each affected unit: `<rule>: the official rule changed on <date>. GrimList does not calculate its new effect.`
- A change of capitals or punctuation only (same Words fingerprint) keeps the effects.
- `SetWeapon` and `SetValue` change base values. Bonuses from other, unchanged rules still apply on top. An effect of the removed ability (`RemoveAbility`) is switched off.
- `Choices` and saved selections stay. Attachment rules (`LeaderRules`) are compiled from the ability text and need no stored change.
- If one name fits several sources and it is not clear which one changed, switch the effect off and warn. Never leave it on silently.
- All removed effects and added warnings are undone by `OfficialErrata.Remove`, in the same order.
- Wording is not downloaded yet. Test text changes with a layer whose `Texts` already holds invented wording.
- Tests use disposable data directories and invented text. New fixtures get their SHA-256 in `tests/fixtures/manifest.json`; existing fixtures never change.

## 3. Required reading

- `AGENTS.md`: app repository rules.
- `src/GrimList.Core/OfficialErrata.cs`: `Apply`, `Remove`.
- `src/GrimList.Core/EffectiveUnitState.cs`: the records above.
- `src/GrimList.Core/DatasheetRuleText.cs`: what the parser supports.
- `src/GrimList.Core/AttachedEffects.cs`: effects on attached units.
- `tests/GrimList.Tests/EffectiveDatasheetChecks.cs`: tests of effective values.
- `docs/effective-datasheets.md`: section Shared evaluation.
- `plans/Erratas/state.md`: only the rows of STEP-09 and STEP-10, Current handoff, and Known failures.

Read only the named parts of large files. Follow a call into another file only when needed.

## 4. Preconditions

- STEP-09 is `complete` in `plans/Erratas/state.md`, and its output exists: Layer with undo; protected paths.
- If a condition fails, stop, change no source file, and report it.

## 5. Initial actions

1. Run `git status --short` in both repositories. Keep all existing changes; most belong to the user.
2. Check that the named outputs of earlier steps exist and pass their focused check if in doubt.
3. Set only STEP-10 to `in_progress`.

## 6. Concrete work

1. Add `src/GrimList.Core/OfficialErrataEffects.cs` with the rule above and call it from `Apply` for each changed ability or card.
2. Implement `SetText` for abilities and cards in `Apply`, limited to wording that is already in `Texts`, so that this step can be tested. STEP-12 adds the rest.
3. Extend `OfficialErrataChecks.cs`: a unit with a stored modifier of the changed ability (value back to base, warning shown); a new text that the parser supports (new value, no warning); punctuation only; renamed rule; two sources with one name; a leader's effect on its unit; a card modifier; removed ability; exact undo.

## 7. Focused verification

PowerShell, from the app repository root:

```powershell
dotnet build GrimList.slnx -m:1 -nr:false
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --official-errata-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --conditional-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --weapon-rules-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --effective-only --lf-json
```

- `--effective-only` has one known failure (`New source archives bypass …`) and took more than 8 minutes before. Give it a limit of at least 20 minutes.
- Compare each failure with Known failures first. Report exactly what ran and what did not.

## 8. Documentation sync

`docs/effective-datasheets.md`.

## 9. Forbidden paths

- `.local/` (live user data); only new folders in `.local/tests/` or `.local/sync-*` are allowed
- existing files in `tests/fixtures/`; only `manifest.json` may get new rows
- `GrimList.DataLibrary/`: `preview/`, `baselines/`, `evidence/`, `.validation/`, existing files in `.work/` (except `.work/errata-review/`), `dist/` and `releases/`
- `plans/DataManage/`, completed prompts, `Directory.Build.props`, version fields, `.claude/settings.local.json`
- `scripts/Test-StandaloneAndroid.py` and `scripts/Publish-StandaloneAndroidTest.ps1` must not be run: they clear app data or delete older builds
- no commit, push, stash, reset, checkout, clean, publish or upload; no destructive command
- `GrimList.DataLibrary/`

## 10. Exit, state, and handoff

- No test unit keeps an old bonus without a warning.
- Set the STEP-10 row to `complete` or `blocked`, with changed paths and each command with its result. Never rewrite the row of a completed step.
- Replace Current handoff (150 words at most): result, facts the next step needs, open problems, and the next prompt, `prompt-11-official-page.md`.

## 11. Final response

Report the outcome, changed files, commands with results, risks or blockers, state changes, and every pending prompt you changed. Do not claim that later steps are done.
