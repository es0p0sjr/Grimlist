# Prompt 06: Documentation roll-up

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_03_units_and_closeout`. Step: `06` (step).

Implement this step now. Do not produce another plan. Make the project documents describe the finished feature, once and consistently.

**Included:** project guides, the agent guide, the Data Library guides, and the recorded open items.

**Excluded:** application code, tests, packages, and historical evidence files.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- **Publishing block:** the 40kdc-data licence does not name `data/core`. Build and test locally only. Nothing that contains 40kdc unit data may be published, embedded in the app, or put in a release until the maintainer confirms the licence and the user says so. The user contacts the maintainer.
- Each step already updated its own documents. This step checks them together and fills gaps.
- Facts to state: Sync runs only when pressed; two sources; one review and one Apply; what an offline check does; the last 10 versions can be restored; unmatched entries keep their values; official-change notices; units data is not published yet; the 10th-edition limits; format 1 stays for installed apps.
- **Open risk to record**, as the user decided: the app still includes rules text (bundled references and the Wahapedia export) and downloads Wahapedia wording directly. This is unchanged by the program.
- Dated notes and `.txt` evidence under `docs/` are history. Do not rewrite them.
- Windows and Android use the same wording.

## 3. Required reading

- `AGENTS.md` and `GrimList.DataLibrary/AGENTS.md`: repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan and its producer plans, Global handoff, and Known failures.
- `plans/DataManage/plan_03_units_and_closeout/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `docs/user-guide.md`, `docs/data-and-storage.md`, `docs/architecture.md`, `docs/interfaces.md`, `docs/data-model.md`, `docs/testing.md`: the sections about library updates.
- `GrimList.DataLibrary/README.md`, `GrimList.DataLibrary/FORMAT.md`: package sections.

## 4. Preconditions

- Step `05` is `complete`.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Search the documents for `Update data`, `BSData`, `mfm-points`, `Download`, and the removed class names `MfmMirrorClient` and `StratagemReferenceClient`.

## 6. Concrete work

1. Compare each found statement with the code. Fix what is wrong, and remove duplicates in favour of one place with links.
2. Update `AGENTS.md`: architecture summary, gotchas, index and commands that changed. Keep it lean.
3. Check `README.md`, `docs/glossary.md`, `docs/codebase-structure.md`, `docs/conventions.md` and `docs/rules-packs.md` for affected statements.
4. Record both open items (the licence confirmation and the included rules text) in `docs/data-and-storage.md`.
5. In local `state.md`, list each user-visible label and claim with the document and the source line that proves it. The final audit uses this list.
6. Check that every relative link in changed documents resolves.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
git diff --stat
git -C GrimList.DataLibrary diff --stat
git diff --check
```

- Both diffs must show documentation files only for this step. No build is needed, because no code changes.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

This whole step is the documentation sync.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- in `GrimList.DataLibrary/`: `preview/`, `baselines/`, `.work/`, `.validation/`, existing `releases/` and `dist/` items, and existing `evidence/` files
- `src/`, `tests/`, `tools/`, `scripts/`

## 10. Exit, state, and handoff

- Label and claim evidence is recorded.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: changed documents, the evidence list, and the next prompt `prompt-07-final-audit.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
