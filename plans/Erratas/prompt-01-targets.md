# STEP-01: Find the exact targets of a heading

## 1. Identity and objective

Kit: `plans/Erratas`. Type: Implementation step. Implement this step now. Do not write another plan.

Turn each official heading into exact installed targets, or into a recorded reason why not.

- **Included:** target resolution, headings with several units, shared units, approved spellings, the ledger.
- **Not included:** reading what an erratum changes; any change to the package's `Errata` rows.

**Maintenance policy**

- Correct a still-pending prompt only when repository evidence makes it incorrect or unexecutable. Record the change in `state.md` and report it to the user.
- Never edit a completed prompt retroactively.
- If evidence conflicts with a locked decision, scope, destructive behavior, public contract, material user choice, or safe execution order, stop and request direction.

**Command rule**

- Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish.
- If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts and decisions are authoritative. Read `plans/Erratas/plan.md` only if they conflict with the repository.

- **Ledger (CON-03).** Exactly one result for each erratum: `change`, `already-correct`, `superseded`, `information`, `review`. Reason codes for the last two: `lore-only`, `no-target`, `target-not-found`, `target-ambiguous`, `spelling`, `unit-missing`, `not-understood`, `rule-not-installed`, `same-date-conflict`, `newer-source`, `disappeared`. FAQs are counted apart. If any part is not understood, the whole erratum is `review`.
- A heading may name several units (`Autarch, Autarch Wayleaper, Path of Command Ability`), use ` - ` or `–` before the units, or start with a faction (`DEATH GUARD - …`). Every named unit becomes one target. If one is not installed, the whole erratum is `review` / `unit-missing`.
- The part after the units is the subject: an ability, a weapon, `Weapon Updates`, `Faction Abilities`, `Profile`, `Keywords`, a Stratagem, an enhancement, a detachment rule or an army rule with a named part.
- A Space Marines erratum reaches every installed copy of a shared unit. `Outrider Squad` has 12 copies with 12 IDs. A chapter's own page reaches only that chapter. `MARINE_CHAPTERS` lists only the 6 chapters without their own page. The other copies are in Space Marines, Black Templars, Blood Angels, Dark Angels, Deathwatch and Space Wolves.
- An army rule exists as a card and as an ability with the same text on many units. Each copy is a target, in every non-Marine faction: every card and every unit ability with the identical text (Battle Focus: 1 card, 72 Aeldari and 14 Drukhari units; Power from Pain also has a second card).
- **Copies in other factions (DEC-23).** An erratum of a non-Marine page also reaches each unit in another non-Marine faction with the same `Profile.Associations.SourceEntryId` (as `entry_id` in `build_mfm_points.py`). The same name alone is never proof: Chaos Land Raider has a different entry in each faction. Each target carries its own faction and is marked as a copy. Later steps send the erratum to `review` / `target-ambiguous` when a copy differs in the part that changes.
- Without a clear owner (`Keywords: Captain added`, `Combi-weapon`), the result is `review` / `no-target`, or `target-ambiguous` when several fit. Never pick one.
- A near spelling (`Knight Aterius` for `Knight Asterius`) is `review` / `spelling` with the suggested unit, until an approved name exists. Approved names come in as a parameter: `[{Page, OfficialName, InstalledKeys}]`. STEP-05 stores them.
- Unit IDs are the unit's `Id`, or its faction and name key when `Id` is empty. Card IDs are the stored `Details.Id`.
- Tests use invented text and names only. Official text never enters Git, a fixture or a package. A test on real archived pages compares only names, numbers, counts and hashes, and is skipped when `GrimList.DataLibrary/evidence/` is missing.

## 3. Required reading

- `AGENTS.md`: app repository rules.
- `GrimList.DataLibrary/AGENTS.md`: Data Library rules.
- `GrimList.DataLibrary/scripts/mfm_errata.py`: `read_entries`, `Installed`, `split_heading`, `match_heading`: reuse, do not change their results.
- `GrimList.DataLibrary/scripts/mfm_costs.py`: only `label`, `load_approvals`, `MARINE_CHAPTERS`.
- `GrimList.DataLibrary/tests/test_mfm_errata.py`: pattern for invented pages.
- `plans/Erratas/state.md`: only the rows of STEP-00 and STEP-01, Current handoff, and Known failures.

Read only the named parts of large files. Follow a call into another file only when needed.

## 4. Preconditions

- STEP-00 is `complete` in `plans/Erratas/state.md`, and its output exists: Baseline facts.
- If a condition fails, stop, change no source file, and report it.

## 5. Initial actions

1. Run `git status --short` in both repositories. Keep all existing changes; most belong to the user.
2. Check that the named outputs of earlier steps exist and pass their focused check if in doubt.
3. Set only STEP-01 to `in_progress`.

## 6. Concrete work

1. Add `GrimList.DataLibrary/scripts/errata_targets.py` with `resolve(entry, installed, names)`. It returns the targets (kind, ID, faction, name, subject, part) or a reason code with a short explanation.
2. Add `GrimList.DataLibrary/scripts/errata_ledger.py` with `Ledger`: one result per erratum, a check that no erratum is missing or counted twice, and stable order.
3. Add `GrimList.DataLibrary/tests/test_errata_targets.py`: several units, one missing unit, faction prefix, dash forms, 12 shared copies, a chapter page, a copy in another faction with the same source entry, a unit with only the same name, army rule copies in two factions, spelling before and after approval, no owner, same result twice.
4. Add a skipped-when-missing test on the real pages: every erratum has a target or a reason; the headings of the six examples in the plan resolve (Autarch 2 units, Knight Despoiler 1, Death Guard 7, Battle Focus card plus 86 copies in two factions, Harbingers of Dread card plus 20 copies, Strategic Commander card).

## 7. Focused verification

PowerShell, from the app repository root:

```powershell
Push-Location GrimList.DataLibrary
python -B -m unittest tests.test_errata_targets tests.test_mfm_errata
python -B -m unittest discover -s tests
Pop-Location
```

- Expected: all pass. Report how many real errata have targets and the count for each reason. The earlier prototype could not match 160; the number is information, not a target.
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

- `resolve` and `Ledger` are tested; `compose_errata` output is unchanged.
- Set the STEP-01 row to `complete` or `blocked`, with changed paths and each command with its result. Never rewrite the row of a completed step.
- Replace Current handoff (150 words at most): result, facts the next step needs, open problems, and the next prompt, `prompt-02-values.md`.

## 11. Final response

Report the outcome, changed files, commands with results, risks or blockers, state changes, and every pending prompt you changed. Do not claim that later steps are done.
