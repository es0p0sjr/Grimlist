# Prompt 03: Shared sync service

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_01_sync_foundation`. Step: `03` (step).

Implement this step now. Do not produce another plan. Build the one service both apps call: check both sources, combine what changed, and return at most one review.

**Included:** `LibrarySync`, saved last-check status, offline handling, and local HTTP tests.

**Excluded:** screens, Restore, and the new data package.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- Contract **C4**: `public sealed class LibrarySync(IArmyRepository repository)` with `Task<LibrarySyncResult> CheckAsync(IProgress<string>? progress = null, CancellationToken cancellation = default)`, an internal overload that takes an `HttpClient`, and `LibrarySyncResult? LastCheck()`. `LibrarySyncResult(DateTimeOffset CheckedAt, IReadOnlyList<SyncSourceStatus> Sources, LibraryPreview? Preview, string Message)`. `SyncSourceStatus(string Id, string Name, SyncSourceState State, string Installed, string Available, string Detail)`. `SyncSourceState { UpToDate, Changes, Failed, IncludedCopy, NotApplicable }`. Source IDs: `grimlist-data`, `wahapedia-stratagems`.
- Apply stays `LibraryWorkflow.ApplyAsync(preview)`. The sync service never writes the library.
- Order on one working copy: units (none yet), then costs through C1 `PointsUpdate.Compose`, then Stratagems through C3 `ReadForSync` merged with `DatasetMerge.Prepare`. Finish with one C2 `LibraryReview.Create` against the first loaded library.
- Until plan 02, `grimlist-data` uses `PublishedPointsRelease.AcquireAsync`. It returns the online file or the included copy when the network fails. A corrupt online file is a failure, never hidden by the included copy.
- If one source fails, continue with the other and show the failure. If nothing changed and both were checked, the message is `Everything is up to date`. If nothing changed but a source failed, say which could not be checked instead.
- If the Stratagem part would create reference conflicts, leave that part out, list it, and keep the rest applicable.
- A 10th-edition library: change nothing, check nothing online, both sources `NotApplicable`, message points to the 10th-edition tools under Advanced. No installed library: check nothing, and point to the included offline library under Advanced.
- Privacy: requests carry no roster, name, project or device detail. Keep HTTPS only, size limits, timeouts, controlled redirects and integrity checks.

## 3. Required reading

- `AGENTS.md`: repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan, Global handoff, and Known failures.
- `plans/DataManage/plan_01_sync_foundation/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `src/GrimList.Application/LibraryWorkflow.cs`: `CreateDownloadClient`, `ApplyAsync`.
- `src/GrimList.Application/PublishedPointsRelease.cs`: `AcquireAsync`.
- `src/GrimList.Application/WahapediaStratagemExport.cs`: `DownloadAsync`, `ReadForSync`.
- `src/GrimList.Platform/Contracts.cs`: `IArmyRepository`.
- `src/GrimList.Persistence/ArmyStore.cs`: settings table and revision triggers.

## 4. Preconditions

- Steps `01` and `02` are `complete`, and C1, C2 and C3 exist in source with the recorded signatures.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Confirm that writing a `settings` key other than `active_source` does not change the library revision.

## 6. Concrete work

1. Add `src/GrimList.Application/LibrarySync.cs` (C4). Check both sources, one after the other or together, but report progress in plain words and honour cancellation.
2. Add default members `string? LoadSyncStatus() => null` and `void SaveSyncStatus(string json) { }` to `IArmyRepository`; implement them in `ArmyStore` with settings key `library_sync_status`. Store time and source statuses only, without the preview. Unreadable stored status counts as "never checked".
3. Save status after every finished check. A cancelled check saves nothing.
4. Extend `LibrarySyncChecks.cs` with a fixture `HttpMessageHandler`: both changed gives one preview, and one Apply installs both; each source failing alone; both offline; corrupt package; up to date; cancelled; stale review refused; second sync after Apply is up to date; 10th edition; no library; conflict left out; an injected failure during Apply leaves the library revision and armies unchanged; status survives reopen and does not change the revision.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --library-sync-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --import-storage-only --lf-json
dotnet build GrimList.slnx -m:1 -nr:false
```

- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Add the service to `docs/architecture.md`, the new members to `docs/interfaces.md`, and the settings key to `docs/data-model.md`.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- everything in `GrimList.DataLibrary/`

## 10. Exit, state, and handoff

- C4 exists; one Apply installs every reviewed change in one transaction.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: the final C4 members and the next prompt `prompt-04-restore-version.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
