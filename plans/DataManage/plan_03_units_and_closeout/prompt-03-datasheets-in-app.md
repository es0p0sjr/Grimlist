# Prompt 03: Apply datasheets in the shared app code

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_03_units_and_closeout`. Step: `03` (step).

Implement this step now. Do not produce another plan. Let the app read the units package and update or add units without breaking saved armies.

**Included:** reading C12, a Core composition, sync order, missing-wording handling, and checks.

**Excluded:** screens and attribution, embedding the units package, and equipment prices.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- **Publishing block:** the 40kdc-data licence does not name `data/core`. Build and test locally only. Nothing that contains 40kdc unit data may be published, embedded in the app, or put in a release until the maintainer confirms the licence and the user says so. The user contacts the maintainer.
- Contract **C12** (`Datasheets` section, only in a units package): `Source` (`Name` `40kdc-data`, `Version`, `Commit`, `Url`, `Attribution`), `Units`, `Differences`. Unit row: `Id` (installed ID, or a new stable ID), `SourceId`, `OfficialId`, `Faction`, `Name`, `New`, `Characteristics`, `Weapons` (fields of `WeaponProfile`, with the installed `SourceId` when matched), `Keywords`, `AbilityNames`, and for new units official `Options` and `PointsSource`. No ability or rules text.
- **C12 addition (user decision, step 02):** optional `Models` on a unit row, a list of `Name` and `Characteristics`, for units whose models have different statlines; `Characteristics` is then null. Exact rules: `GrimList.DataLibrary/FORMAT.md`, "Datasheets". Values that a row does not name stay installed: match `Weapons` by `SourceId` and `Models` by name, and keep all others, other characteristics and `SourceCategories`. A single `Characteristics` applies to the unit and to all its models. `Differences` rows have `Id`, `Field`, `Installed`, `Source`, `Applied`, `Reason`.
- Contract **C13**: `Core/DatasheetUpdate.cs`: `static Dataset Apply(Dataset current, DatasheetSection section, out List<ReviewCostIssue> issues)`, plus optional `SourceInfo? StatsSource` on `UnitDefinition` (`JsonIgnore` when null). Reuse the issue type of `OfficialCosts`.
- **Do not change `ProfileSource`**: recovery data is matched by its content hash. Record the new origin in `StatsSource`.
- Keep `Id`, `Aliases`, `Loadout`, `AttachmentRules`, `Associations`, `Semantics`, ability texts, `WargearCosts`, `ModelCosts` and `MaxCopies` of matched units. Replace only characteristics, weapon profiles and keywords.
- Order in one sync: units, then costs, then Stratagems, then errata status, then one review.
- If the user later imports a local BSData file, that explicit choice replaces datasheets. The next sync offers the package values again. Official MFM prices stay.
- An ability without installed text shows `Wording unavailable`; it is not an error, and it never blocks a roster.
- New units have no equipment options. Mark this with a profile warning, so validation does not present them as complete.

## 3. Required reading

- `AGENTS.md`: repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan and its producer plans, Global handoff, and Known failures.
- `plans/DataManage/plan_03_units_and_closeout/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `src/GrimList.Application/DataPackageRelease.cs`, `src/GrimList.Application/DataPackageUpdate.cs`: C8.
- `src/GrimList.Core/OfficialCosts.cs`: pattern and issue type.
- `src/GrimList.Core/Models.cs`, `src/GrimList.Core/DatasetMerge.cs`: units.
- `src/GrimList.Application/EffectiveDatasheetRecovery.cs`, `src/GrimList.Application/WeaponMetadataRecovery.cs`: startup recovery that could change values back.
- `src/GrimList.Core/Loadouts.cs`: how options refer to weapons.
- `GrimList.DataLibrary/FORMAT.md`: only the "Datasheets" section.

## 4. Preconditions

- Step `02` is `complete`; the units package hash matches local `state.md`.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Find out how startup recovery treats a unit whose `ProfileSource` is unchanged but whose stats differ. Adapt the work below if it would undo them.

## 6. Concrete work

1. Read and validate `Datasheets` in C8: size, formats, unique IDs, known factions, no ability text field.
2. Add C13. Refuse, and list, a unit whose installed identity no longer fits, instead of updating it.
3. Compose units first in sync and in Advanced local import, so the user can review the file before anything is published.
4. Make recovery respect `StatsSource`. Bump the matching recovery contract.
5. Add `tests/GrimList.Tests/DatasheetPackageChecks.cs`, flag `--datasheet-package-only`: matched update, a unit with several statlines, unlisted weapons and models that stay, new unit, kept official datasheet, kept options and attachments, missing wording, empty price stays unknown, reopen, later local import then sync, undo/redo on a roster with an updated unit, and an old snapshot.
6. Use invented packages. Do not copy 40kdc data into `tests/`.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --datasheet-package-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --data-package-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --effective-only --lf-json
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --startup-revisions-only --lf-json
dotnet build GrimList.slnx -m:1 -nr:false
```

- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Add C13 to `docs/data-model.md` and `docs/data-and-storage.md`; mention that recovery respects it in `docs/effective-datasheets.md`.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- everything in `GrimList.DataLibrary/`
- the included `src/GrimList.Application/Resources/updates/grimlist-data-11e.json` (it stays without datasheets)

## 10. Exit, state, and handoff

- C13 exists; unit and entry IDs are unchanged for matched units.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: C13 signatures, the recovery decision, and the next prompt `prompt-04-attribution-and-review.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
