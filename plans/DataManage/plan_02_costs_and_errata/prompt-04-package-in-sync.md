# Prompt 04: Use the new package in sync

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_02_costs_and_errata`. Step: `04` (step).

Implement this step now. Do not produce another plan. Make sync read format 2 and apply unit points, detachment costs and enhancement costs, then the Stratagems of newly added detachments.

**Included:** package download and validation, composition, adding detachments, local-file import of the package, and an included copy.

**Excluded:** errata, datasheets, screens, and publishing.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- Contract **C7** (package): file `grimlist-data-11e.json`, at most 16 MiB, UTF-8, `{"FormatVersion":2,"Sha256":"<hex of the raw Data text>","Data":{...}}`, compact JSON. `Data` holds `ReleaseId` (`grimlist-data-11e-YYYY.MM.DD.N`), `MfmVersion`, `ObservedOn`, `Units` (same rows as format 1), `Detachments`, `Enhancements`, `Review`, `Warnings`, and optional `Errata` and `Datasheets`.
- Detachment row: `Id` (installed ID, or the official ID when added), `OfficialId`, `Faction`, `Name`, `Cost` (`"2 DP"`), `Dispositions`, `Added`, `Source`. Enhancement row: `CardId` (installed `Details.Id`), `OfficialId`, `Faction`, `DetachmentId`, `Detachment`, `Name`, `Cost` (`"10 pts"`), `Source`. Review row: `Kind`, `Faction`, `Name`, `Detail`.
- Download address: `https://github.com/es0p0sjr/GrimList/releases/download/data-points/grimlist-data-11e.json`. It is not published yet, so a 404 is expected and the included copy is used.
- Reuse the safety rules of `PublishedPointsRelease`: HTTPS, redirects only to `release-assets.githubusercontent.com` or `objects.githubusercontent.com`, at most 4 hops, 15-second timeout, hash over the raw `Data` text, official source hosts only, the same revision with different content refused.
- Contract **C8**: `DataPackageRelease.AcquireAsync` and `ReadAsync`, and `internal static DataPackageUpdate.Compose(Dataset working, DataPackageRelease release, string origin, CancellationToken cancellation)`, returning the new dataset, change count, warnings and `ReviewItem`s. It uses C1 for units and C6 `OfficialCosts.Apply` for costs.
- Unknown optional sections (`Errata`, `Datasheets`) must be accepted and ignored until their steps.
- An added detachment gets the official ID, name, DP and dispositions. Stratagems are composed after costs, so C3 fills in its cards from an already installed export. The included Wahapedia export has 4 Deathwatch Support rows.
- The app's format 1 reader and its included `mfm-points.json` stay as the Advanced "MFM points only" choice.

## 3. Required reading

- `AGENTS.md`: repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan and its producer plans, Global handoff, and Known failures.
- `plans/DataManage/plan_02_costs_and_errata/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `src/GrimList.Application/PublishedPointsRelease.cs`: rules to reuse.
- `src/GrimList.Application/LibrarySync.cs`: the `grimlist-data` source.
- `src/GrimList.Core/OfficialCosts.cs`: C6.
- `src/GrimList.Application/LibraryWorkflow.cs`: `ReadSourceBytesAsync`.
- `tests/GrimList.Tests/PublishedPointsChecks.cs`: HTTP fixture pattern.

## 4. Preconditions

- Steps `02` and `03` are `complete`; the draft package recorded in local `state.md` exists.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Verify the draft's hash against local `state.md`. Confirm C6 signatures.

## 6. Concrete work

1. Add `src/GrimList.Application/DataPackageRelease.cs` and `src/GrimList.Application/DataPackageUpdate.cs` (C8). Share download and redirect code; do not copy it.
2. Switch the `grimlist-data` source in `LibrarySync` to C8. Offer the included copy only when it is newer than what is installed.
3. Let Advanced local import recognise a format 2 file and run the same composition and review.
4. Copy the draft to `src/GrimList.Application/Resources/updates/grimlist-data-11e.json` and embed it in `GrimList.Application.csproj`. Confirm that the build fingerprint covers it only where intended.
5. Extend `DataPackageChecks.cs` and `LibrarySyncChecks.cs`: download with redirect, 404, corrupt hash, too large, wrong host, older revision, same revision with other content; the real included package against the packaged library corrects the known DP, disposition and enhancement rows; Deathwatch Support is added to five factions and gets its Stratagems although the export revision is already installed; unmatched rows keep values and are listed; a second sync is up to date; everything survives reopen.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --data-package-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --library-sync-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --published-points-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --packaged-library-only --lf-json
dotnet build GrimList.slnx -m:1 -nr:false
```

- Assert the known corrections by name from `artifacts/mfm-gap-analysis/out/rows.txt`; put the expected values in the test itself, because `artifacts/` is not in Git.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Document the package, address and limits in `docs/interfaces.md`, and the data flow in `docs/data-and-storage.md`.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- everything in `GrimList.DataLibrary/`

## 10. Exit, state, and handoff

- C8 exists; the measured cost errors are corrected in a disposable library, or superseded with evidence.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: C8 signatures, corrected counts, and the next prompt `prompt-05-errata-extraction.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
