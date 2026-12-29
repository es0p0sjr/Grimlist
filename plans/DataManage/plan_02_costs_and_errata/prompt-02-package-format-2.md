# Prompt 02: Package format 2 builder

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_02_costs_and_errata`. Step: `02` (step).

Implement this step now. Do not produce another plan. Build the new package file from verified pages, with a review report, while format 1 stays available.

**Included:** the format 2 builder, its written format, a 40kdc cross-check, and a local build.

**Excluded:** errata and datasheet content, publishing, and app code.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- Contract **C7** (package): file `grimlist-data-11e.json`, at most 16 MiB, UTF-8, `{"FormatVersion":2,"Sha256":"<hex of the raw Data text>","Data":{...}}`, compact JSON. `Data` holds `ReleaseId` (`grimlist-data-11e-YYYY.MM.DD.N`), `MfmVersion`, `ObservedOn`, `Units` (same rows as format 1), `Detachments`, `Enhancements`, `Review`, `Warnings`, and optional `Errata` and `Datasheets`.
- Detachment row: `Id` (installed ID, or the official ID when added), `OfficialId`, `Faction`, `Name`, `Cost` (`"2 DP"`), `Dispositions`, `Added`, `Source`. Enhancement row: `CardId` (installed `Details.Id`), `OfficialId`, `Faction`, `DetachmentId`, `Detachment`, `Name`, `Cost` (`"10 pts"`), `Source`. Review row: `Kind`, `Faction`, `Name`, `Detail`.
- IDs in `Id` and `CardId` are the app's installed IDs. No row may contain rules text.
- `Units` uses the same compile rules as `scripts/build_mfm_points.py`, but against the app's packaged library. That script and its format 1 file stay unchanged, because installed apps read only format 1.
- `Source` is a `SourceInfo`: `Name` `Munitorum Field Manual`, `Version` the release ID, `Date` the observation date, the page `Url`, `Edition` `11`, `ContentHash` the page hash.
- Official values always win. 40kdc-data is only a cross-check, and its values never enter the package. The archive is at `$env:USERPROFILE\Downloads\40kdc-data-main.zip` (SHA-256 `38a115ffc17f26d64f55c1abc34f672af3ffb6b2f57ce27d5d9237e8d352134d`). In it, `data/core/<faction>/detachments.json` has `detachment_points` and `force_dispositions`, `enhancements.json` has `cost`, and both carry official IDs in `external_refs` under namespace `mfm`.
- A revision identifies one content. Packages are create-only. The user publishes; this step does not.

## 3. Required reading

- `GrimList.DataLibrary/AGENTS.md` (governs this step; run Python from `GrimList.DataLibrary`): repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan and its producer plans, Global handoff, and Known failures.
- `plans/DataManage/plan_02_costs_and_errata/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `GrimList.DataLibrary/scripts/build_mfm_points.py`: `compile_prices`, envelope and release binding.
- `GrimList.DataLibrary/scripts/mfm_costs.py`: parsed and matched rows.
- `GrimList.DataLibrary/FORMAT.md`: format documentation.

## 4. Preconditions

- Step `01` is `complete`; `scripts/mfm_costs.py` and `compatibility/mfm-name-approvals.json` exist.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Check the 40kdc archive hash. If the archive is missing or differs, skip the cross-check and say so in the report.

## 6. Concrete work

1. Reuse the unit price compiler by import. Move code only if format 1 output stays byte-identical for the same input.
2. Add `scripts/build_data_package.py` with `--library`, `--revision`, `--output`, `--cache`, `--kdc <zip>` and `--draft`. It writes `grimlist-data-11e.json`, `review.json` and a readable `review.md`. `--draft` skips the binding in `releases/`; only step 08 makes a bound release.
3. `review.md` lists: counts; each DP, disposition and enhancement cost that differs from the installed library, with old and new value; added detachments; unapproved spelling rows; missing rows; and each disagreement with 40kdc.
4. Validate before writing: unique IDs, cost formats, known dispositions, size limit, no unknown fields.
5. Read the 40kdc ZIP in memory as untrusted data; extract nothing. Limit entry sizes.
6. Add `tests/test_data_package.py`: envelope hash, repeatable output, refused reuse of a revision, size limit, unapproved rows left out, format 1 unchanged.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
Push-Location GrimList.DataLibrary
python -B scripts/build_data_package.py --library ../src/GrimList.Application/Resources/packaged/library.json.gz --revision grimlist-data-11e-2026.12.09.1 --output dist/drafts/grimlist-data-11e-2026.12.09.1 --kdc "$env:USERPROFILE/Downloads/40kdc-data-main.zip" --draft
python -B -m unittest discover -s tests -v
python -B -m grimdata validate master
Pop-Location
```

- Confirm that the draft's corrections include all 8 DP, 14 disposition and 53 enhancement rows, less any row that is only a spelling case.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Document format 2 in `GrimList.DataLibrary/FORMAT.md` and the command in `GrimList.DataLibrary/README.md`.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- everything outside `GrimList.DataLibrary/` except this program's state files
- in `GrimList.DataLibrary/`: `preview/`, `baselines/`, `.work/`, `.validation/`, existing `releases/` and `dist/` items, and existing `evidence/` files

## 10. Exit, state, and handoff

- A draft package and its review report exist under `dist/drafts/`.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: draft path, hash, size, counts, and the next prompt `prompt-03-cost-storage.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
