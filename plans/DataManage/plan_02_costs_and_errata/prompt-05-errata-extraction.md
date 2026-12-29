# Prompt 05: Errata checklist in the package

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_02_costs_and_errata`. Step: `05` (step).

Implement this step now. Do not produce another plan. Turn the official `/updates` pages into a checklist of names, dates and one-way fingerprints, matched to installed objects.

**Included:** parsing, matching, fingerprints, shared test vectors, and a new draft package.

**Excluded:** any rules text in outputs, automatic rewriting of rules, live downloads, and app code.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- Contract **C10** (`Errata` row): `Id` (official ID), `MfmVersion`, `Date`, `Faction`, `Kind` (`Errata` or `FAQ`), `TargetKind` (`Unit`, `Weapon`, `Ability`, `Enhancement`, `Stratagem`, `Detachment`, `ArmyRule`, `Unmatched`), `TargetId` (installed ID or empty), `TargetName`, `Field`, and `Fingerprint` (`Mode`, `Words`, `Sha256`) or null. `Errata` covers every entry of all captured pages. No rules text, no body text, no FAQ question text.
- Contract **C9** (fingerprint). `Words` mode: apply Unicode NFKC, then NFD and drop nonspacing marks; upper-case only ASCII `a` to `z`; take runs of Unicode letters and digits (general categories L and N) as words; join with one space; SHA-256 of the UTF-8 bytes; store the word count. Only for wording of at least 8 words. `Exact` mode: NFKC, trim, collapse white space to one space, upper-case ASCII, SHA-256; used for one whole value (`Cost`, `Keyword`, or a characteristic).
- The saved updates pages hold 870 entries: 740 errata and 130 FAQ. An entry is `<span class="mb-2 text-lg">target</span><span>body</span>` under headings such as `v1.7 - December 9, 2026`, `Codex: ...`, `Errata`, `FAQs`. IDs are in the streamed page data as `["$","div","<uuid>"`.
- An FAQ's target element holds the question itself, which is rules wording. Store only the name of a matched object. For an unmatched FAQ store `FAQ entry`. For errata store the target heading (names only, at most 120 characters).
- In the earlier analysis 644 of 740 errata named a known object. Lists: `artifacts/mfm-gap-analysis/out/updates.txt` and `unresolved.txt` in the app repository.
- Fingerprint only replacement wording that the entry quotes in full. For additions, deletions, partial edits or unclear wording leave the fingerprint null; the app's warning then stays.
- The same entry can appear on several faction pages. Keep one row per faction and ID.

## 3. Required reading

- `GrimList.DataLibrary/AGENTS.md` (governs this step; run Python from `GrimList.DataLibrary`): repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan and its producer plans, Global handoff, and Known failures.
- `plans/DataManage/plan_02_costs_and_errata/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `GrimList.DataLibrary/scripts/poll_official_40k.py`: verified page reading.
- `GrimList.DataLibrary/scripts/mfm_costs.py`: streamed-data parsing and name matching.
- `GrimList.DataLibrary/scripts/build_data_package.py`: package sections.
- `artifacts/mfm-gap-analysis/updates_probe.py`: earlier parsing, for reference only.

## 4. Preconditions

- Step `02` is `complete`. Step `04` is `complete`, so the app ignores unknown optional sections.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Read two saved updates pages through the existing helper and confirm the structure in the digest.

## 6. Concrete work

1. Add `scripts/mfm_errata.py`: parse entries, pair each with its ID, match to installed objects by faction and exact normalised name, and build C10 rows. List what cannot be paired or matched; never guess.
2. Add `scripts/text_fingerprint.py` (C9) and `tests/data/fingerprint-vectors.json`: at least 12 invented texts with accents, apostrophes, ligatures, digits, bullets, non-Latin letters and line breaks, with expected results. The app will use the same vectors.
3. Add the `Errata` section to the builder. Add a check that refuses any output string that repeats 8 or more consecutive words of a source body.
4. Report counts by kind, target kind, matched, unmatched, and with or without fingerprint in `review.md`.
5. Add `tests/test_mfm_errata.py`: pairing, FAQ question not stored, matched and unmatched, partial edit has no fingerprint, vectors, and the no-text check.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
Push-Location GrimList.DataLibrary
python -B scripts/build_data_package.py --library ../src/GrimList.Application/Resources/packaged/library.json.gz --revision grimlist-data-11e-2026.12.09.2 --output dist/drafts/grimlist-data-11e-2026.12.09.2 --draft
python -B -m unittest discover -s tests -v
python -B -m grimdata validate master
Pop-Location
```

- The report must account for all 870 entries, or explain the difference.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Add the section and the fingerprint rules to `GrimList.DataLibrary/FORMAT.md`.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- everything outside `GrimList.DataLibrary/` except this program's state files
- in `GrimList.DataLibrary/`: `preview/`, `baselines/`, `.work/`, `.validation/`, existing `releases/` and `dist/` items, and existing `evidence/` files

## 10. Exit, state, and handoff

- Every entry is matched or listed as unmatched; no rules text is in the package.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: draft path and hash, counts, vector file path, and the next prompt `prompt-06-errata-in-app.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
