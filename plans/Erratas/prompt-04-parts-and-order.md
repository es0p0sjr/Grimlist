# STEP-04: Read rule parts and decide which erratum wins

## 1. Identity and objective

Kit: `plans/Erratas`. Type: Implementation step. Implement this step now. Do not write another plan.

Read named parts of army rules, and settle superseded, withdrawn and older errata.

- **Included:** `ReplacePart`, `AddPart`, `RemovePart`, newest wins, conflicts, page withdrawals, disappeared entries, the date list.
- **Not included:** the report and the approval files on disk.

**Maintenance policy**

- Correct a still-pending prompt only when repository evidence makes it incorrect or unexecutable. Record the change in `state.md` and report it to the user.
- Never edit a completed prompt retroactively.
- If evidence conflicts with a locked decision, scope, destructive behavior, public contract, material user choice, or safe execution order, stop and request direction.

**Command rule**

- Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish.
- If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts and decisions are authoritative. Read `plans/Erratas/plan.md` only if they conflict with the repository.

- `ReplacePart` has `Part`, `Find` (the installed part), `Wording`, `Before`. `AddPart` has `Part` and `Wording`, and adds the part at the end of the rule. `RemovePart` has `Part` and `Find`. A text reference identifies one run of words by its hash; it must occur exactly once.
- One erratum may change several parts. Harbingers of Dread, Dread Abilities: seven parts (Deathly Terror, Despair, Doom, Darkness, Dismay, Delirium, Dominion). A second v1.7 erratum changes only the introduction. Both survive.
- Battle Focus, Star Engines (v1.7, `Remove errata, revert to original Codex wording`): the installed rule has no such part, so this is `AddPart` with the wording on the page. The v1.6 erratum `Agile Manoeuvres, Star Engines` is superseded. Its heading names no rule, so find the owner through the newer erratum with the same part name, not by guessing.
- Every card and every unit ability with the identical text gets its own instruction, in every non-Marine faction (DEC-23). Battle Focus: 1 card, 72 Aeldari and 14 Drukhari units.
- **Newest wins.** An instruction covers a target: object, and ability, weapon, part or field. A newer instruction replaces an older one for the same or a narrower target. An older whole text with a newer part keeps both, in date order. If all instructions of an erratum are replaced, it is `superseded`, with the winner's ID.
- Same date, same target, different result: both `review` / `same-date-conflict`. Identical duplicates: the first is kept, the others are `superseded`.
- **Withdrawn.** `Errata Removal` without replacement wording means that the older erratum for that target is withdrawn; the original returns.
- **Disappeared.** An approved erratum that is no longer on its page is `review` / `disappeared`. Its approved instructions stay in force until the user confirms the withdrawal.
- **Newer source.** Rows `{Page, UnitKey, Published, Source}`, empty `UnitKey` for the whole faction. An erratum older than `Published` is `review` / `newer-source`. Check the rows of every target's faction, also for copies. No row: the erratum applies.
- Both v1.6 (2026-10-23) and v1.7 (2026-12-09) are used.
- Tests use invented text and names only. Official text never enters Git, a fixture or a package. A test on real archived pages compares only names, numbers, counts and hashes, and is skipped when `GrimList.DataLibrary/evidence/` is missing.

## 3. Required reading

- `AGENTS.md`: app repository rules.
- `GrimList.DataLibrary/AGENTS.md`: Data Library rules.
- `GrimList.DataLibrary/scripts/errata_instructions.py`: instructions from STEP-02 and STEP-03.
- `GrimList.DataLibrary/scripts/errata_ledger.py`: results.
- `GrimList.DataLibrary/scripts/errata_targets.py`: part names in targets.
- `GrimList.DataLibrary/scripts/text_fingerprint.py`: text references.
- `plans/Erratas/state.md`: only the rows of STEP-03 and STEP-04, Current handoff, and Known failures.

Read only the named parts of large files. Follow a call into another file only when needed.

## 4. Preconditions

- STEP-03 is `complete` in `plans/Erratas/state.md`, and its output exists: `read_values`, `read_wording`, text references.
- If a condition fails, stop, change no source file, and report it.

## 5. Initial actions

1. Run `git status --short` in both repositories. Keep all existing changes; most belong to the user.
2. Check that the named outputs of earlier steps exist and pass their focused check if in doubt.
3. Set only STEP-04 to `in_progress`.

## 6. Concrete work

1. Add `read_parts(entry, targets, installed)` to `errata_instructions.py`. Part limits come from the part names and clear paragraph limits in the installed text; if unclear, `not-understood`.
2. Add `settle(results, approved, newer_sources)` to `errata_ledger.py` for the order rules above. The output order is oldest first, then page order.
3. Add one function `read_all(pages, installed, names, approved, newer_sources)` that returns the complete ledger. The same input gives byte-identical JSON.
4. Add `GrimList.DataLibrary/tests/test_errata_order.py` for each rule above, plus: two parts from two errata, a partly superseded erratum, a disappeared entry, an entry older than a listed source, also when only the faction of a copy is listed.
5. Extend the real-page test: 740 errata and 130 FAQs, unless the archived pages have changed; the counts add up; both army rule examples; two runs are equal.

## 7. Focused verification

PowerShell, from the app repository root:

```powershell
Push-Location GrimList.DataLibrary
python -B -m unittest tests.test_errata_order tests.test_errata_wording
python -B -m unittest discover -s tests
Pop-Location
```

- Expected: all pass. Report the full count for each result and reason.
- Compare each failure with Known failures first. Report exactly what ran and what did not.

## 8. Documentation sync

None yet. STEP-05 documents the reader.

## 9. Forbidden paths

- `.local/` (live user data); only new folders in `.local/tests/` or `.local/sync-*` are allowed
- existing files in `tests/fixtures/`; only `manifest.json` may get new rows
- `GrimList.DataLibrary/`: `preview/`, `baselines/`, `evidence/`, `.validation/`, existing files in `.work/` (except `.work/errata-review/`), `dist/` and `releases/`
- `plans/DataManage/`, completed prompts, `Directory.Build.props`, version fields, `.claude/settings.local.json`
- `scripts/Test-StandaloneAndroid.py` and `scripts/Publish-StandaloneAndroidTest.ps1` must not be run: they clear app data or delete older builds
- no commit, push, stash, reset, checkout, clean, publish or upload; no destructive command
- `src/`, `tests/` and `docs/` of the app

## 10. Exit, state, and handoff

- All six examples have correct instructions.
- Every real erratum has exactly one result.
- Set the STEP-04 row to `complete` or `blocked`, with changed paths and each command with its result. Never rewrite the row of a completed step.
- Replace Current handoff (150 words at most): result, facts the next step needs, open problems, and the next prompt, `prompt-05-review-and-approvals.md`.

## 11. Final response

Report the outcome, changed files, commands with results, risks or blockers, state changes, and every pending prompt you changed. Do not claim that later steps are done.
