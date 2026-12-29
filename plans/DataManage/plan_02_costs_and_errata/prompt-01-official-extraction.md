# Prompt 01: Official costs with official IDs

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_02_costs_and_errata`. Step: `01` (step).

Implement this step now. Do not produce another plan. Read every detachment, disposition and enhancement cost with its official ID from the saved MFM pages, and match them to the app's installed IDs.

**Included:** page parsing, matching, the review lists, and the name approval file.

**Excluded:** the package file, errata, live downloads, and app code.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- The 30 saved v1.7 pages (9 December 2026) are in `evidence/official-40k-poll/`, listed by `factions/<slug>/latest.json` as SHA-256-named `.source` files. They are read-only evidence.
- The visible HTML has no IDs. The streamed page data does: `["$","div","<detachment uuid>",{...}` around the `text-xl break-all` name and `NDP` text; disposition elements keyed `<detachment uuid>-<disposition uuid>`; enhancement elements keyed `<enhancement uuid>` with name and `N pts`. A page can carry the same data twice; identical repeats are one record, differing repeats are an error.
- Match against the app's packaged library (`src/GrimList.Application/Resources/packaged/library.json.gz`, read-only): 668 detachments, 2,019 enhancement cards. `(Faction, Id)` is unique for detachments; `Details.Id` is unique for enhancements.
- Match on faction plus normalised name, within the matched detachment for enhancements. Marine chapters without their own page (`MARINE_CHAPTERS` in `scripts/build_mfm_points.py`) inherit by the shared detachment ID.
- Known results to reproduce: 335 detachments, 8 wrong DP, 14 wrong dispositions, 6 not found by name; 981 enhancements, 53 wrong costs, 76 unmatched (17 spelling, 10 other scope, 49 absent). Row lists: `artifacts/mfm-gap-analysis/out/rows.txt` in the app repository.
- The user decides spelling matches. 17 enhancements plus "Brood Brothers Auxilia" (installed: "Brood Brother Auxilia") go to an approval file with `"approved": false`. Until approved, keep the installed value and list the row.
- Missing detachments ("Deathwatch Support": 1 DP, Disruption, for Black Templars, Blood Angels, Dark Angels, Space Marines, Space Wolves) are to be added. Missing enhancements are only listed.

## 3. Required reading

- `GrimList.DataLibrary/AGENTS.md` (governs this step; run Python from `GrimList.DataLibrary`): repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan and its producer plans, Global handoff, and Known failures.
- `plans/DataManage/plan_02_costs_and_errata/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `GrimList.DataLibrary/scripts/poll_official_40k.py`: page reading and `parse_detachments`.
- `GrimList.DataLibrary/scripts/build_mfm_points.py`: `verified_page`, `key`, chapter inheritance.
- `GrimList.DataLibrary/tests/test_mfm_poll.py`: test style and synthetic pages.
- `artifacts/mfm-gap-analysis/compare.py`: earlier matching, for reference only.

## 4. Preconditions

- Plan 01 is `complete` in `program_state.md` with C1 to C5 accepted.
- The working tree of `GrimList.DataLibrary/` has no unexplained changes.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Set plan 02 to `in_progress`. As this plan has no baseline, confirm C1 (`PointsUpdate.Compose`), C2 (`LibraryReview.Create`), C3 (`ReadForSync`) and C4 (`LibrarySync`) exist by searching `src/GrimList.Application`.

## 6. Concrete work

1. Add `scripts/mfm_costs.py` (standard library only): parse one verified page into detachments and enhancements with official IDs. Reject missing IDs, unknown disposition names, duplicate IDs with different content, and incomplete tables.
2. Add matching that returns matched, added, needs-check and difference lists. Never pick between two candidates.
3. Write `compatibility/mfm-name-approvals.json`: rows of official ID, faction, detachment, official name, installed name, installed ID and `"approved": false`. If the file exists, keep the user's decisions.
4. Write a readable table of these rows for the user to `reports/mfm-name-approvals.md`.
5. Add a command: `python -B scripts/mfm_costs.py --library ../src/GrimList.Application/Resources/packaged/library.json.gz --output reports/mfm-costs-review.json`.
6. Add `tests/test_mfm_costs.py` with synthetic pages: IDs read from streamed data, repeated data, a malformed block, an ambiguous name, chapter inheritance, unapproved and approved spelling.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
Push-Location GrimList.DataLibrary
python -B scripts/mfm_costs.py --library ../src/GrimList.Application/Resources/packaged/library.json.gz --output reports/mfm-costs-review.json
python -B -m unittest discover -s tests -v
python -B -m grimdata validate master
Pop-Location
```

- Compare the counts with the known results above. Explain every difference; do not adjust rules only to hit the numbers.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Describe the script, the approval file and how to approve a row in `GrimList.DataLibrary/README.md`.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- everything outside `GrimList.DataLibrary/` except this program's state files
- in `GrimList.DataLibrary/`: `preview/`, `baselines/`, `.work/`, `.validation/`, existing `releases/` and `dist/` items, and existing `evidence/` files

## 10. Exit, state, and handoff

- The review file accounts for every official row exactly once.
- The user is told that the approval table is ready to decide.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: counts, the approval table path, and the next prompt `prompt-02-package-format-2.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
