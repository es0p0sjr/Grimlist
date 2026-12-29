# Prompt 03: Store official costs in the app

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_02_costs_and_errata`. Step: `03` (step).

Implement this step now. Do not produce another plan. Let the library hold official detachment and enhancement costs with their own source, so that later imports and recovery do not undo them.

**Included:** two optional fields, one Core composition, and preservation in every merge path.

**Excluded:** reading the package, the sync service, and screens.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- Contract **C6**: optional `SourceInfo? CostSource` on `DetachmentDefinition` and `ReferenceCard` (`JsonIgnore` when null). `Core/OfficialCosts.cs`: `static Dataset Apply(Dataset current, IReadOnlyList<DetachmentCost> detachments, IReadOnlyList<EnhancementCost> enhancements, out List<ReviewCostIssue> issues)` and `static Dataset Preserve(Dataset? before, Dataset after)`.
- `CostSource` covers `Cost` and dispositions of a detachment, and `Cost` of an enhancement. **Never change `Source`**: `DetachmentLifecycle.Allows`/`IsObsolete` and `EnhancementLibraryRepair` identify records by it.
- Paths that would lose costs today: `DatasetMerge` replaces whole detachments and enhancement cards; `DetachmentCatalogue.Apply` replaces older BSData definitions; local BSData import. Follow the pattern of `MfmPoints.Preserve`.
- Precedence: a newer official date wins; an official cost beats a catalogue cost; an older official cost never replaces a newer one. A user who imports a file with a newer official source still gets it.
- Matching is by ID and faction. If the installed name and the row's name no longer agree under `UnitIdentity.Normalize`, report an issue and keep the value, unless the row carries an approved spelling.
- Changing a cost must regenerate the stored Dispositions cards ("Available from:" text) and the card's `SemanticHash` through `ReferenceModel.Canonical`. `Details.Id` must stay the same.
- Cost text must still parse: `N DP` in `DetachmentRules.Cost`, `N pts` in `Enhancements`. Empty stays unknown.
- An added detachment has a non-BSData `Source`, so retired-detachment rules do not hide it.

## 3. Required reading

- `AGENTS.md`: repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan and its producer plans, Global handoff, and Known failures.
- `plans/DataManage/plan_02_costs_and_errata/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `src/GrimList.Core/Models.cs`: the two records.
- `src/GrimList.Core/DatasetMerge.cs`: detachment and card replacement.
- `src/GrimList.Core/DetachmentCatalogue.cs`, `src/GrimList.Core/MfmPoints.cs`: replacement and the pattern to follow.
- `src/GrimList.Application/FactionLibrary.Header.cs`, `src/GrimList.Application/FactionLibrary.Dependencies.cs`: faction cache fields.
- `src/GrimList.Application/LibraryRecoveryVersion.cs`: contracts.

## 4. Preconditions

- Step `02` is `complete`.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Search `src` for `with { Cost`, `new DetachmentDefinition(` and `new ReferenceCard(` to find any other path that rebuilds these records.

## 6. Concrete work

1. Add the fields and `OfficialCosts.cs` (C6).
2. Call `Preserve` in each path that replaces detachments or enhancement cards.
3. Check that faction loading and catalogue pages carry `CostSource`. Bump the matching contract in `LibraryRecoveryVersion.cs`, because cached interpretation changes.
4. Add `tests/GrimList.Tests/DataPackageChecks.cs`, flag `--data-package-only`: apply, save, reopen; reimport a local BSData library and keep costs; bundled detachment supplement keeps costs; a newer official source wins and an older one does not; a retired detachment stays retired; an old library without the field reads and writes unchanged; a roster total uses the new enhancement cost, and undo/redo still works; disposition text is right.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --data-package-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --detachments-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --stats-retirement-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --startup-revisions-only --lf-json
dotnet build GrimList.slnx -m:1 -nr:false
```

- Use synthetic datasets. Compare JSON of an unaffected library before and after: it must be identical.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Add the fields to `docs/data-model.md` and the precedence rule to `docs/data-and-storage.md` and `docs/conventions.md`.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- everything in `GrimList.DataLibrary/`

## 10. Exit, state, and handoff

- C6 exists; no path in the search loses a stored official cost.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: final C6 signatures, the bumped contract, and the next prompt `prompt-04-package-in-sync.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
