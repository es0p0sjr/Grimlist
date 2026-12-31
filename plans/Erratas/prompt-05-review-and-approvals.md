# STEP-05: Review report and approval command

## 1. Identity and objective

Kit: `plans/Erratas`. Type: Implementation step. Implement this step now. Do not write another plan.

Give the user a clear report per faction and one command to approve it.

- **Included:** report, comparison with Wahapedia, stored approvals, name approvals, withdrawals.
- **Not included:** approving real errata (the user does this); the package.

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
- The report shows for each erratum: number, target, old value, new value, official date and version, Wahapedia result (`agrees`, `differs`, `not compared`), and the reason if it is not applied. Copies of one rule are one line with a count. When an erratum also changes copies in other factions, the line lists those factions. It is approved once, with its own page.
- Groups per faction: changes, already correct, needs a decision, replaced or information.
- Reports contain official text. Write them only to `GrimList.DataLibrary/.work/errata-review/` (ignored by Git): `index.md`, `<faction>.md`, `report.json`. Keep everything else in `.work/`.
- **Approvals (CON-04)** in `GrimList.DataLibrary/compatibility/`, without rules text. `errata-approvals.json`: `{Format: 1, Names: [{Page, OfficialName, InstalledKeys}], Errata: [{Page, EntryId, Decision, Sha256, Erratum}]}`. `Decision` is `apply` or `withdrawn`. `Erratum` is `{Page, EntryId, Version, Published, Heading, Instructions}`. `Sha256` covers that object and the exact official body. `errata-newer-sources.json`: `{Format: 1, Sources: []}`, filled by the user.
- `NewName`, `Find` and `Wording` are text references (literal up to 7 words, otherwise hashes). The report shows the resolved text; the approval file keeps only the reference.
- Changed content has another hash, so the old approval no longer counts and the erratum is listed again.
- Errata in `review` cannot be approved. Already-correct errata are approved as one group per faction.
- Official data always wins over Wahapedia. The comparison needs the CSV folder as a parameter; without it every row is `not compared`. The local folder is `artifacts/errata-analysis/wahapedia/` in the app repository. For abilities compare name and text, for weapons the numbers.
- Approval files are changed only by the commands. They write a temporary file and then replace the old one.
- Tests use invented text and names only. Official text never enters Git, a fixture or a package. A test on real archived pages compares only names, numbers, counts and hashes, and is skipped when `GrimList.DataLibrary/evidence/` is missing.

## 3. Required reading

- `AGENTS.md`: app repository rules.
- `GrimList.DataLibrary/AGENTS.md`: Data Library rules.
- `GrimList.DataLibrary/scripts/errata_ledger.py`: `read_all` from STEP-04.
- `GrimList.DataLibrary/scripts/mfm_costs.py`: only `load_approvals`, `merge_approvals`: existing approval style.
- `GrimList.DataLibrary/scripts/mfm_errata.py`: `official_runs`, `refuse_rules_text`.
- `GrimList.DataLibrary/README.md`: where to describe the workflow.
- `plans/Erratas/state.md`: only the rows of STEP-04 and STEP-05, Current handoff, and Known failures.

Read only the named parts of large files. Follow a call into another file only when needed.

## 4. Preconditions

- STEP-04 is `complete` in `plans/Erratas/state.md`, and its output exists: `read_all`.
- If a condition fails, stop, change no source file, and report it.

## 5. Initial actions

1. Run `git status --short` in both repositories. Keep all existing changes; most belong to the user.
2. Check that the named outputs of earlier steps exist and pass their focused check if in doubt.
3. Set only STEP-05 to `in_progress`.

## 6. Concrete work

1. Add `GrimList.DataLibrary/scripts/review_errata.py` with these commands: `report --library <file> [--wahapedia <folder>]`; `approve --faction <page> [--except 4,9]`; `approve --faction <page> --group already-correct`; `approve-name --faction <page> --official <name> --installed <unit key>`; `withdraw --faction <page> --entry <UUID>`.
2. `approve` uses the numbers of the last `report.json`. It refuses when the pages, the library or the approvals have changed since that report.
3. Run `refuse_rules_text` on each approval file before it is saved.
4. Add `GrimList.DataLibrary/tests/test_review_errata.py` with a temporary folder: groups, exclusions, unknown number, changed content, stale report, refused text, name approval, withdrawal, copies in another faction, Wahapedia results.
5. Create the two approval files with empty lists. Create the real report and tell the user the counts. Do not approve anything yourself.
6. Describe the workflow with the exact commands in `GrimList.DataLibrary/README.md`.

## 7. Focused verification

PowerShell, from the app repository root:

```powershell
Push-Location GrimList.DataLibrary
python -B -m unittest tests.test_review_errata tests.test_errata_order
python -B scripts/review_errata.py report --library ../src/GrimList.Application/Resources/packaged/library.json.gz --wahapedia ../artifacts/errata-analysis/wahapedia
python -B -m unittest discover -s tests
git status --short
Pop-Location
```

- Expected: all pass, and Git shows no report file.
- Compare each failure with Known failures first. Report exactly what ran and what did not.

## 8. Documentation sync

`GrimList.DataLibrary/README.md` (workflow), `GrimList.DataLibrary/FORMAT.md` (approval files), `GrimList.DataLibrary/AGENTS.md` (one short rule: only the user approves).

## 9. Forbidden paths

- `.local/` (live user data); only new folders in `.local/tests/` or `.local/sync-*` are allowed
- existing files in `tests/fixtures/`; only `manifest.json` may get new rows
- `GrimList.DataLibrary/`: `preview/`, `baselines/`, `evidence/`, `.validation/`, existing files in `.work/` (except `.work/errata-review/`), `dist/` and `releases/`
- `plans/DataManage/`, completed prompts, `Directory.Build.props`, version fields, `.claude/settings.local.json`
- `scripts/Test-StandaloneAndroid.py` and `scripts/Publish-StandaloneAndroidTest.ps1` must not be run: they clear app data or delete older builds
- no commit, push, stash, reset, checkout, clean, publish or upload; no destructive command
- `src/`, `tests/` and `docs/` of the app
- existing files in `GrimList.DataLibrary/compatibility/`

## 10. Exit, state, and handoff

- The user has a report for each faction and the exact commands.
- **User checkpoint:** say in Current handoff that the user reviews and approves now. STEP-06 to STEP-15 use invented data and may continue; STEP-16 needs the approvals.
- Set the STEP-05 row to `complete` or `blocked`, with changed paths and each command with its result. Never rewrite the row of a completed step.
- Replace Current handoff (150 words at most): result, facts the next step needs, open problems, and the next prompt, `prompt-06-package-section.md`.

## 11. Final response

Report the outcome, changed files, commands with results, risks or blockers, state changes, and every pending prompt you changed. Do not claim that later steps are done.
