# Prompt 07: Remove dead online downloads

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_01_sync_foundation`. Step: `07` (step).

Implement this step now. Do not produce another plan. Remove online downloads and links that point to removed BSData repositories, while local BSData files keep working.

**Included:** BSData, 11th-edition MFM mirror and community Stratagem downloads; their controls; their tests.

**Excluded:** local import, URL download of a supported file, the official 10th-edition points download, and stored source metadata.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- `BsDataClient.Download`, `MfmMirrorClient` and `StratagemReferenceClient` serve only removed upstream repositories.
- Keep: `BsDataClient.ReadCached` (used by price repair and `tools/GrimList.Data`), `MfmMirrorParser` (used by fixtures, smoke checks and `--audit-mfm`), `OfficialMfmClient` (10th edition), `ReadIncludedAsync`, and `DownloadSourceLinkAsync`.
- `https://github.com/BSData/...` text written into `SourceInfo` for a **local** import is provenance, not a link. Do not change it.
- **Advanced** must still offer: local file import, download from a URL, the included offline library, price repair (cached or local ZIP), and 10th-edition tools (local import and official points).

## 3. Required reading

- `AGENTS.md`: repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan, Global handoff, and Known failures.
- `plans/DataManage/plan_01_sync_foundation/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `src/GrimList.Application/LibraryDownloadClient.cs`, `src/GrimList.Application/BsDataClient.cs`: routes to cut.
- `src/GrimList.Desktop/ImportWindow.xaml`, `src/GrimList.Desktop/ImportWindow.xaml.cs`, `src/GrimList.Desktop/PricingRepairWindow.xaml.cs`: Windows controls.
- `src/GrimList.Mobile/MainPage.Library.cs`, `src/GrimList.Mobile/MainPage.DataTools.cs`: Android controls.
- `tools/GrimList.Data/Program.cs`: `import-bsdata-all`.
- `tests/GrimList.Tests/BsDataNetworkChecks.cs`, `tests/GrimList.Tests/MfmPointsChecks.cs`: affected checks.

## 4. Preconditions

- Steps `05` and `06` are `complete`.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Search `src`, `tools` and `tests` for `BsDataClient`, `MfmMirrorClient`, `StratagemReferenceClient`, `LibraryDownloadClient` and `github.com/BSData`. Classify each hit as remove, keep or provenance before you edit.

## 6. Concrete work

1. Reduce `LibraryDownloadClient` to the official 10th-edition route. Delete `MfmMirrorClient.cs` and `StratagemReferenceClient.cs`, and the download half of `BsDataClient.cs`, once nothing uses them.
2. Remove the matching provider choices and buttons on both platforms. Keep control names that remaining smoke checks use. Do not leave an empty or unusable choice.
3. Make the ZIP argument of `import-bsdata-all` required, with a clear message without it.
4. Remove only checks of deleted code. Keep parser, cache and local-import checks, and add one check that a local BSData ZIP still previews and applies.
5. Replace texts that tell the user to "Download BSData".

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --bsdata-network-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --mfm-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --library-source-links-only --lf-json
dotnet build GrimList.slnx -m:1 -nr:false
dotnet build tools/GrimList.Performance/GrimList.Performance.csproj -m:1 -nr:false
dotnet build src/GrimList.Mobile/GrimList.Mobile.csproj -m:1 -nr:false -p:JavaSdkDirectory="C:\Program Files\Microsoft\jdk-21.0.12.101-hotspot" -p:AndroidSdkDirectory="$env:LOCALAPPDATA\Android\Sdk"
```

- Size exception: this deletion crosses more than eight files because the same dead route has callers on both platforms and in tools. Splitting it would leave a broken build between sessions.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Update `docs/interfaces.md` (CLI), `docs/data-and-storage.md`, `docs/codebase-structure.md`, `docs/glossary.md` and `docs/user-guide.md` where they describe the removed routes.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- everything in `GrimList.DataLibrary/`

## 10. Exit, state, and handoff

- No remaining code opens or downloads from `github.com/BSData`.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: the list of kept provenance strings and the next prompt `prompt-08-gate.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
