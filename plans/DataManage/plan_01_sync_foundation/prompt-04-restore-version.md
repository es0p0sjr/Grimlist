# Prompt 04: Restore a previous version (shared code)

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_01_sync_foundation`. Step: `04` (step).

Implement this step now. Do not produce another plan. Let a user go back to an earlier stored library through the same review and Apply.

**Included:** listing and loading stored versions, a restore review, and checks.

**Excluded:** screens and deletion of any stored version.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- `ArmyStore` never deletes old rows in `sources`. Each complete version also has a `dataset_snapshots` row, which `DatasetStorage.Read` can read by its text ID.
- Contract **C5**: `public sealed record StoredLibraryVersion(string Id, string Name, string Version, string ImportedAt)`; default members on `IArmyRepository`: `IReadOnlyList<StoredLibraryVersion> LibraryVersions(int limit) => []` and `Dataset? LoadLibraryVersion(string id) => null`; `Task<LibraryPreview> LibraryWorkflow.PrepareRestoreAsync(string id, CancellationToken cancellation = default)`.
- Offer the 10 most recent earlier versions, newest first. Exclude the active one and any without a complete snapshot. Delete nothing.
- Restore is a full replacement, not a merge. Review it with C2 `LibraryReview.Create`; Apply stores it as a new version, so it can itself be undone.
- Refuse a version of a different game or edition, a damaged snapshot, and a stale review. Saved armies and entry IDs are never deleted. A unit missing from the older version shows as unavailable in the army impact.

## 3. Required reading

- `AGENTS.md`: repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan, Global handoff, and Known failures.
- `plans/DataManage/plan_01_sync_foundation/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `src/GrimList.Persistence/ArmyStore.cs`: `ApplyImport`, `ReadDataset`, migrations.
- `src/GrimList.Persistence/DatasetStorage.cs`: `Read`.
- `src/GrimList.Application/ImportProjection.cs`: other `IArmyRepository` wrapper and the projection callback.
- `src/GrimList.Application/LibraryWorkflow.cs`: `Apply`.

## 4. Preconditions

- Step `01` is `complete`; C2 exists.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Check how `ApplyImport` moves entry keys, so restoring cannot detach entries that exist in both versions.
- Check whether startup recovery would change a restored version. If so, that is accepted, but record it.

## 6. Concrete work

1. Implement the two members in `ArmyStore`. Listing must not read whole snapshots.
2. Implement `PrepareRestoreAsync` in `LibraryWorkflow.cs`. If the chosen version has the same content as the installed one, return `HasApplicableChanges = false`.
3. Add `tests/GrimList.Tests/LibraryRestoreChecks.cs` under `--library-sync-only`: 12 stored versions list 10 in order; restore, reopen, and restore forward again; armies and entry IDs unchanged; army totals before and after are in the review; stale, damaged, other-edition and unknown IDs are refused; cancelling writes nothing; an older snapshot format still restores.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --library-sync-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --import-storage-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --startup-only --lf-json
dotnet build GrimList.slnx -m:1 -nr:false
```

- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Add restore to `docs/data-and-storage.md` and the members to `docs/interfaces.md`.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- everything in `GrimList.DataLibrary/`

## 10. Exit, state, and handoff

- C5 exists; no code path deletes a stored version.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: the final C5 members and the next prompt `prompt-05-windows-screens.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
