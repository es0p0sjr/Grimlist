# STEP-03: Read replacement wording

## 1. Identity and objective

Kit: `plans/Erratas`. Type: Implementation step. Implement this step now. Do not write another plan.

Create instructions for new or edited wording of abilities, Stratagems, enhancements, and detachment and army rules.

- **Included:** `SetText`, `EditText`, `NewName`, text references, lore-only entries.
- **Not included:** named parts of a rule, newest-wins order, downloads.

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
- `SetText` replaces the whole text of one ability or card: `Wording`, optional `NewName`, `Before`. `EditText` changes one place: `Find` (in the installed text), `Wording`, `Before`. `Before` is the Words fingerprint of the whole installed text (`words_fingerprint`).
- An instruction never holds official text of 8 or more words, not even a name. `NewName` is a text reference like `Wording`: literal up to 7 words, otherwise hashes. `Tactical Leader (Once per battle round, per army)` has 8 words, and `refuse_rules_text` would refuse it as a literal.
- The official body is the text that `read_entries` returns. `Wording` is always a run of words inside it.
- Forms: `Replace with the following: ‘Name (Tag): text’`; `Change to: ‘…’`; `Change 9" to 8"` in a named ability or section; edits of a paragraph, bullet or sentence; a whole Stratagem or enhancement with a new name; whole army or detachment rule.
- An edit is valid only if `Find` occurs exactly once in the installed text. "The second paragraph" is valid only if the installed text has clear paragraphs. Otherwise `not-understood`.
- Installed Stratagems keep everything in `Text` with the labels `WHEN:`, `TARGET:`, `EFFECT:`, `RESTRICTIONS:`. An edit of one label must stay inside it.
- An army rule gives one instruction for each card and each unit ability with the identical text, in every non-Marine faction. Strategic Commander: the installed card has 89 characters and seven unit copies. Update them; never create a second rule.
- **Copies (DEC-23).** `resolve` also returns proven unit copies in other non-Marine factions; each gets its own instruction. If the named ability of a copy has another text than in the page's faction, the whole erratum is `review` / `target-ambiguous`, and the explanation names the copy.
- Example: Autarch and Autarch Wayleaper: `SetText` on `Path of Command` with `NewName` `Tactical Leader (Once per battle round, per army)`.
- `Lore Replacement` and other flavour-only entries are `information` / `lore-only`.
- When the installed text already contains the wording, the instruction is already correct.
- Tests use invented text and names only. Official text never enters Git, a fixture or a package. A test on real archived pages compares only names, numbers, counts and hashes, and is skipped when `GrimList.DataLibrary/evidence/` is missing.

## 3. Required reading

- `AGENTS.md`: app repository rules.
- `GrimList.DataLibrary/AGENTS.md`: Data Library rules.
- `GrimList.DataLibrary/scripts/errata_instructions.py`: instruction type and validation from STEP-02.
- `GrimList.DataLibrary/scripts/text_fingerprint.py`: hash rules; extend with the text reference.
- `GrimList.DataLibrary/scripts/mfm_errata.py`: `REPLACE`, `replacement`, `heading_name`.
- `GrimList.DataLibrary/tests/data/fingerprint-vectors.json`: format of the shared vectors.
- `plans/Erratas/state.md`: only the rows of STEP-02 and STEP-03, Current handoff, and Known failures.

Read only the named parts of large files. Follow a call into another file only when needed.

## 4. Preconditions

- STEP-02 is `complete` in `plans/Erratas/state.md`, and its output exists: Instruction type, validation, ledger.
- If a condition fails, stop, change no source file, and report it.

## 5. Initial actions

1. Run `git status --short` in both repositories. Keep all existing changes; most belong to the user.
2. Check that the named outputs of earlier steps exist and pass their focused check if in doubt.
3. Set only STEP-03 to `in_progress`.

## 6. Concrete work

1. Add `text_reference(text, start, end)` and `locate(text, reference)` to `text_fingerprint.py`. Existing functions and vectors keep their results.
2. Add `read_wording(entry, targets, installed)` to `errata_instructions.py`, and let one entry combine values and wording.
3. Add new shared vectors in `GrimList.DataLibrary/tests/data/text-reference-vectors.json` with invented text: signs, quotes, bullets, accents, a repeated run, no match. STEP-11 uses the same file in C#.
4. Add `GrimList.DataLibrary/tests/test_errata_wording.py`: every form above, an ambiguous edit, a rename with 7 and with 8 words (the output passes `refuse_rules_text`), army rule copies in two factions, a unit copy with equal and with different text, lore, an already correct text, a mixed entry with values and wording.
5. Extend the real-page test with the Autarch and Strategic Commander examples (names, counts, hashes).

## 7. Focused verification

PowerShell, from the app repository root:

```powershell
Push-Location GrimList.DataLibrary
python -B -m unittest tests.test_errata_wording tests.test_errata_values tests.test_errata_targets
python -B -m unittest discover -s tests
Pop-Location
```

- Expected: all pass. Report the counts for each result.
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
- `GrimList.DataLibrary/tests/data/fingerprint-vectors.json`

## 10. Exit, state, and handoff

- No instruction holds 8 or more consecutive official words.
- `locate(text, text_reference(text, a, b))` returns the same text.
- Set the STEP-03 row to `complete` or `blocked`, with changed paths and each command with its result. Never rewrite the row of a completed step.
- Replace Current handoff (150 words at most): result, facts the next step needs, open problems, and the next prompt, `prompt-04-parts-and-order.md`.

## 11. Final response

Report the outcome, changed files, commands with results, risks or blockers, state changes, and every pending prompt you changed. Do not claim that later steps are done.
