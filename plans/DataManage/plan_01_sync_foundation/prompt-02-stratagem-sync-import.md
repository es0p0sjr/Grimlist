# Prompt 02: Stratagem import for sync

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_01_sync_foundation`. Step: `02` (step).

Implement this step now. Do not produce another plan. Make the Wahapedia importer usable by sync: it must fill in newly available detachments and must not let one bad match block the rest.

**Included:** a sync-only import path, honest provenance on carried-over cards, and checks.

**Excluded:** changes to the manual import's strict behaviour, the download code, detachments themselves, and screens.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- Two faults to fix. First, when timestamp and hash equal the installed pack, the importer returns the old pack, so a detachment added later never receives its Stratagems. Second, one ambiguous or missing detachment throws and stops the whole import.
- Contract **C3**: `internal static StratagemSync WahapediaStratagemExport.ReadForSync(byte[] archive, Dataset working, CancellationToken cancellation)`, returning `(ImportPreview? Import, List<ReviewItem> NeedsCheck)`. `Import` is null when there is nothing to add or change.
- Pack ID is `wahapedia-stratagems-11`. A new pack revision is previous + 1. `RulesPacks.Register` requires a new revision to keep every earlier card and scope, and its source date must not go backwards.
- `RulesPacks.Apply` stamps `pack.Source` on every card. A card carried over from an older export would then falsely claim the new export. Carried cards must keep their own earlier source, allowed only when source name and edition match the pack.
- An export older than the installed one is never applied. For sync that means "nothing newer", not an error. A different file under the same timestamp stays an error.
- Matching uses faction plus the existing exact detachment match. Never guess a name.

## 3. Required reading

- `AGENTS.md`: repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan, Global handoff, and Known failures.
- `plans/DataManage/plan_01_sync_foundation/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `src/GrimList.Application/WahapediaStratagemExport.cs`: whole importer.
- `src/GrimList.Core/RulesPacks.cs`: `Validate`, `Register`, `Apply`.
- `tests/GrimList.Tests/StratagemRefreshChecks.cs`: fixture export builders and strict-mode checks.
- `docs/rules-packs.md`: pack ownership rules.

## 4. Preconditions

- Step `01` is `complete`; `ReviewItem` exists in `src/GrimList.Application/LibraryReview.cs`.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Find every caller of `TryReadArchive` and confirm they are manual or included-export routes.

## 6. Concrete work

1. Split reading (validate files, parse rows) from building the pack, so strict and sync modes share both.
2. In sync mode, treat an equal revision as work to do when an installed detachment has rows in the export but no scope in the installed pack. Build revision + 1 with the same source.
3. In sync mode, an ambiguous or missing detachment keeps its earlier scope and cards if it had any, is added to `NeedsCheck`, and does not stop others.
4. Extend `RulesPacks` so a carried card keeps its earlier source. Reject a card source with a different name or edition.
5. Keep strict mode results and messages unchanged.
6. Extend `StratagemRefreshChecks.cs`: same revision plus a new detachment installs its cards; a second run returns null; one ambiguous and one missing detachment are listed while others update; carried cards keep their old source; an older export returns null; save, close and reopen keeps it all.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --stratagem-refresh-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --rules-packs-only --lf-json
dotnet build GrimList.slnx -m:1 -nr:false
```

- Use small synthetic exports built in the test. Do not download.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Update `docs/rules-packs.md` (carried card source) and the Stratagem section of `docs/data-and-storage.md`. If stored data is now interpreted differently, bump the matching contract in `src/GrimList.Application/LibraryRecoveryVersion.cs` and say so.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- everything in `GrimList.DataLibrary/`

## 10. Exit, state, and handoff

- C3 exists; manual import checks pass unmodified.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: the final C3 signature, whether a recovery contract was bumped, and the next prompt `prompt-03-sync-service.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
