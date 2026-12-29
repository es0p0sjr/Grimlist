# Prompt 01: Shared review builder and points composition

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_01_sync_foundation`. Step: `01` (step).

Implement this step now. Do not produce another plan. Separate "compose a new library" from "review and apply it", so several sources can be combined on one working copy.

**Included:** a pure points composition; one review builder; a preview summary with counts and items to check.

**Excluded:** downloads, the sync service, screens, and any change to what current imports do.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- `LibraryWorkflow.Prepare` and `PreparePublishedPointsAsync` each load the saved library themselves, so today they cannot be chained.
- Contract **C1**: `internal static PointsComposition PointsUpdate.Compose(Dataset current, PublishedPointsRelease release, string origin, CancellationToken cancellation)`, returning `(Dataset Dataset, int Updated, List<string> Warnings, List<ReviewItem> NeedsCheck)`. It changes only `Units`, with exactly the present matching, rollback and compatibility rules.
- Contract **C2**: `internal static LibraryPreview LibraryReview.Create(LoadedLibrary original, Dataset finished, IReadOnlyList<ArmyList> armies, IReadOnlyList<string> warnings, IReadOnlyList<ReviewItem> needsCheck, SourceInfo? incoming, CancellationToken cancellation)`.
- `public sealed record ReviewItem(string Kind, string Faction, string Name, string Detail)`. `public sealed record ReviewSummary(IReadOnlyList<ReviewCount> Counts, IReadOnlyList<ReviewItem> NeedsCheck)`, `ReviewCount(string Kind, int Count)`. `LibraryPreview` gets an optional `ReviewSummary? Summary` init property.
- Count kinds: `Unit points`, `Datasheets`, `Detachments`, `Enhancements`, `Stratagems`, `Other rules`.
- The preview's `BaseRevision`/`BaseSnapshot` must come from the library that was loaded first. `Apply` uses them to refuse a stale review.
- Army impact compares `ArmyCalculator.Calculate` before and after. A null price is unknown, never zero.

## 3. Required reading

- `AGENTS.md`: repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan, Global handoff, and Known failures.
- `plans/DataManage/plan_01_sync_foundation/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `src/GrimList.Application/LibraryWorkflow.cs`: `PreparePublishedPointsAsync` and the comparison half of `Prepare`.
- `src/GrimList.Application/PublishedPointsRelease.cs`: `IsOlder` and the release shape.
- `src/GrimList.Core/MfmPoints.cs`: `Compatible`, `IsMfm`.
- `tests/GrimList.Tests/PublishedPointsChecks.cs`: behaviour to preserve.

## 4. Preconditions

- Step `00` is `complete`.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Confirm the two methods still match the digest. Search for other callers of `LibraryPreview`'s constructor in `src`, `tools` and `tests`.

## 6. Concrete work

1. Add `src/GrimList.Application/PointsUpdate.cs` (C1) and `src/GrimList.Application/LibraryReview.cs` (C2 and its records). Move the logic there; do not copy it.
2. Make `PreparePublishedPointsAsync` load, call C1, then C2. Make `Prepare` build its change text and army impact through C2. Keep existing texts, order, warnings, conflict fields and cancellation points.
3. Fill `Summary` for every preview. Count each changed object once.
4. Add `tests/GrimList.Tests/LibrarySyncChecks.cs` with `Run(Action<string, Action> test, string root)`, registered in `Program.cs` beside the other early flags as `--library-sync-only`, and also in the full run. Cover: a composition does not write to the store; two compositions chained on one working copy give one preview against the original; counts are right; an incompatible unit is listed in `NeedsCheck` and keeps its price; a review made before another import is refused.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --library-sync-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --published-points-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --reference-conflicts-only --lf-json
dotnet build GrimList.slnx -m:1 -nr:false
```

- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

In `docs/architecture.md`, describe composition and review as separate stages. Add the new flag to `docs/testing.md`.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- everything in `GrimList.DataLibrary/`

## 10. Exit, state, and handoff

- Existing preview behaviour is unchanged, shown by the existing checks passing unmodified.
- C1 and C2 exist with the signatures above.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: the final C1/C2 signatures and the next prompt `prompt-02-stratagem-sync-import.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
