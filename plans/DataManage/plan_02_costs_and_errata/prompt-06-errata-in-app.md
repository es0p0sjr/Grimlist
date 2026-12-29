# Prompt 06: Errata checklist in the shared app code

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_02_costs_and_errata`. Step: `06` (step).

Implement this step now. Do not produce another plan. Store the checklist, decide which entries still need a wording warning, and put them in the review.

**Included:** storage, evaluation, package reading, sync composition, and checks.

**Excluded:** screens beyond the existing review, and any change to rules text.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- Contract **C10** (`Errata` row): `Id` (official ID), `MfmVersion`, `Date`, `Faction`, `Kind` (`Errata` or `FAQ`), `TargetKind` (`Unit`, `Weapon`, `Ability`, `Enhancement`, `Stratagem`, `Detachment`, `ArmyRule`, `Unmatched`), `TargetId` (installed ID or empty), `TargetName`, `Field`, and `Fingerprint` (`Mode`, `Words`, `Sha256`) or null. `Errata` covers every entry of all captured pages. No rules text, no body text, no FAQ question text.
- Contract **C9** (fingerprint). `Words` mode: apply Unicode NFKC, then NFD and drop nonspacing marks; upper-case only ASCII `a` to `z`; take runs of Unicode letters and digits (general categories L and N) as words; join with one space; SHA-256 of the UTF-8 bytes; store the word count. Only for wording of at least 8 words. `Exact` mode: NFKC, trim, collapse white space to one space, upper-case ASCII, SHA-256; used for one whole value (`Cost`, `Keyword`, or a characteristic).
- Contract **C11**: optional `List<OfficialChange>? OfficialChanges` on `Dataset` (`JsonIgnore` when null), rows as C10. `Core/OfficialChanges.cs`: `static OfficialChangeStatus Status(OfficialChange change, Dataset data)` returning `Updated`, `WordingUnavailable`, `Information` or `Unmatched`, and `static IReadOnlyList<OfficialChange> ForObject(Dataset data, string faction, string targetId)`.
- A `Words` fingerprint is `Updated` when any run of that many words in the matched object's installed text has the same hash. `Exact` compares one whole installed value. A null fingerprint stays `WordingUnavailable`. An FAQ is `Information` and gives no wording warning. A match that cannot be proved keeps the warning.
- Status is worked out from the installed text, never stored, so a later Stratagem update clears the warning by itself.
- The checklist changes no rules text. It is replaced as a whole by a newer package, kept by other imports, and filtered by faction in the faction view.

## 3. Required reading

- `AGENTS.md`: repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan and its producer plans, Global handoff, and Known failures.
- `plans/DataManage/plan_02_costs_and_errata/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `src/GrimList.Core/Models.cs`: `Dataset`.
- `src/GrimList.Core/DatasetMerge.cs`: carrying dataset-level fields.
- `src/GrimList.Application/DataPackageRelease.cs`, `src/GrimList.Application/DataPackageUpdate.cs`: C8.
- `src/GrimList.Application/FactionLibrary.Header.cs`, `src/GrimList.Application/FactionLibrary.Dependencies.cs`: faction filtering.
- `src/GrimList.Persistence/CatalogueStorage.cs`: snapshot fields.
- `GrimList.DataLibrary/tests/data/fingerprint-vectors.json`: copy from here.

## 4. Preconditions

- Steps `04` and `05` are `complete`; the draft with `Errata` exists and its hash matches local `state.md`.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- List every place that builds a `Dataset` field by field and could drop a new field.

## 6. Concrete work

1. Add the record, `OfficialChanges.cs` and `TextFingerprint.cs` in Core (C9, C11). Cache text words per object; do not rescan the library for each entry.
2. Read and validate `Errata` in C8: known kinds, hash format, length limits. Replace the included package with the new draft.
3. Carry the field through merge, storage, faction loading, restore and export. Bump the matching recovery contract if cached data changes.
4. Compose the checklist last in sync. Count new entries as `Official changes`. Add matched entries with `WordingUnavailable`, and unmatched ones, to `NeedsCheck`.
5. Copy the vectors to a **new** file `tests/fixtures/data-package/fingerprint-vectors.json` and register it in `tests/fixtures/manifest.json` by adding an entry only.
6. Extend `DataPackageChecks.cs`: vectors; warning present, then cleared by updated Stratagem wording; null fingerprint stays; FAQ gives none; reopen, faction view and later imports keep the list; an old library reads unchanged.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --data-package-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --library-sync-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --factions-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --import-storage-only --lf-json
dotnet build GrimList.slnx -m:1 -nr:false
```

- Record how long composing the checklist takes on the packaged library, from the test output.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Add the field to `docs/data-model.md` and the warning rule to `docs/data-and-storage.md`.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- everything in `GrimList.DataLibrary/`
- `GrimList.DataLibrary/` except reading the draft and the vector file

## 10. Exit, state, and handoff

- C11 exists; both languages pass the same vectors.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: C11 signatures, counts by status, and the next prompt `prompt-07-screens-for-changes.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
