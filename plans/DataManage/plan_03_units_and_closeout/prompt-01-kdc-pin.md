# Prompt 01: Choose and pin the 40kdc-data version

## 1. Identity and objective

Program: Sync data (`plans/DataManage`). Plan: `plan_03_units_and_closeout`. Step: `01` (step).

Implement this step now. Do not produce another plan. Read 40kdc-data safely, compare versions 1.6.2 and 1.6.3, and pin the better one with evidence.

**Included:** archive reading, identity matching, a comparison report, and the pin file.

**Excluded:** the datasheet section, app code, and publishing.

**Maintenance policy.** Correct a pending local or later-plan artifact only when repository evidence makes it incorrect or unexecutable. Record local changes in local `state.md`; record cross-plan changes in `program_state.md`; report all such changes to the user. Never edit completed prompts, plans, or contracts retroactively. If evidence changes plan count/order, a locked decision, scope, destructive behavior, public contract, or material user choice, stop and request direction.

**Command rule.** Run every command in the foreground and wait for it to finish. Never background, detach, or poll a command, and never end the session while one is still running. Give long commands (test suites, builds, browser tests) a timeout long enough to finish. If a required command cannot finish in this session, record the exact command, how far it got, and why, and mark the step `blocked` instead of leaving it `in_progress`.

## 2. Embedded context digest

These facts, decisions and contracts are authoritative for this step.

- **Publishing block:** the 40kdc-data licence does not name `data/core`. Build and test locally only. Nothing that contains 40kdc unit data may be published, embedded in the app, or put in a release until the maintainer confirms the licence and the user says so. The user contacts the maintainer.
- In the archive, `<root>/data/core/<faction>/units.json` has `id`, `name`, `profiles` (`M,T,W,Sv,invuln_sv,Ld,OC`), `points`, `keywords`, `faction_keywords`, `weapon_ids`, `ability_ids`, `points_provisional`, `game_version.dataslate`, optional `game_modes`, and `external_refs` with namespaces `bsdata` and `mfm`. `weapons.json` has `profiles[].stats` and keyword IDs; names of abilities are in `data/enrichment/<faction>/abilities.json`.
- Start with 1.6.2: `$env:USERPROFILE\Downloads\40kdc-data-main.zip`, commit `3020ada1eab676da822502293880cc0828835bc8`, SHA-256 `38a115ffc17f26d64f55c1abc34f672af3ffb6b2f57ce27d5d9237e8d352134d`.
- 1.6.3 was released on 28 December 2026. Get it only from the repository's own release page, `https://github.com/wn-mitch/40kdc-data/releases`, using the tag or asset listed there. Do not guess an address. If it cannot be reached, pin 1.6.2 and say so.
- Use 1.6.3 only if it brings no new error against official MFM values and no lost unit matches.
- For 1.6.2, 1,349 units were compared on points: 1,316 equal, 21 different, 12 ambiguous. Imperial Agents points differ; official values win.
- A `bsdata` reference equals the installed `Profile.Associations.SourceEntryId`; an `mfm` reference equals the official ID. Match by these IDs within a faction, never by name alone. Faction names differ: `adeptus-astartes` is Space Marines, `agents-of-the-imperium` is Imperial Agents, `adeptus-titanicus` and `titanicus-traitoris` are the loyalist and Chaos Titan Legions.

## 3. Required reading

- `GrimList.DataLibrary/AGENTS.md` (governs this step; run Python from `GrimList.DataLibrary`): repository rules.
- `plans/DataManage/program_state.md`: only the row for this plan and its producer plans, Global handoff, and Known failures.
- `plans/DataManage/plan_03_units_and_closeout/state.md`: only this step's row, its dependencies' rows, and Current handoff.
- `GrimList.DataLibrary/scripts/build_data_package.py`: how the cross-check reads the archive.
- `artifacts/mfm-gap-analysis/compare_40kdc.py`: earlier comparison, for reference only.
- `docs/data-40kdc-compatibility-2026-12-25.md`: why the 25 December test failed.

## 4. Preconditions

- Plan 02 is `complete` in `program_state.md` with C6 to C11 accepted.
- Do not commit, push, stash, reset, or publish. The user reviews and commits.
- If a precondition fails, mark this step `blocked` in local `state.md` with the evidence, tell the user, and stop.

## 5. Initial actions

- Set plan 03 to `in_progress`. As this plan has no baseline, confirm that C7's builder (`scripts/build_data_package.py`) and C8 (`DataPackageUpdate.Compose`) exist, and check the 1.6.2 archive hash.

## 6. Concrete work

1. Add `scripts/kdc_source.py` (standard library only). Read entries from the ZIP in memory; extract nothing. Reject unsafe names, duplicate entries, very large entries and unknown schemas.
2. Put a downloaded 1.6.3 archive in its own new folder `evidence/40kdc/<commit>/`, with address, time, size and SHA-256 beside it.
3. Match units and weapons to the app's packaged library by ID. Return matched, new, ambiguous, provisional, Combat Patrol, and installed units missing from the source.
4. Compare both versions with official points, DP, dispositions and enhancement costs. Write `reports/40kdc-version-comparison.md`.
5. Write `compatibility/40kdc-pin.json`: version, commit, address, SHA-256, reason, and `"licenceConfirmed": false`.
6. Add `tests/test_kdc_source.py` with small invented archives: ID matching, a name-only candidate that must stay unmatched, provisional, Combat Patrol, unsafe entry name.

## 7. Focused verification

Run each command once, after the final edit. Repeat one only after a fix.

```powershell
Push-Location GrimList.DataLibrary
python -B scripts/kdc_source.py --archive "$env:USERPROFILE/Downloads/40kdc-data-main.zip" --library ../src/GrimList.Application/Resources/packaged/library.json.gz --report reports/40kdc-version-comparison.md
python -B -m unittest discover -s tests -v
python -B -m grimdata validate master
Pop-Location
```

- Compare the 1.6.2 counts with the digest and explain differences.
- Say whether 1.6.3 was really downloaded.
- Compare every failure with Known failures before you investigate it. Report commands that the environment blocks with their failure and what remains unproven.

## 8. Documentation sync

Describe the source, pin and publishing block in `GrimList.DataLibrary/README.md`.

## 9. Forbidden paths

Do not change or delete:

- `.local/` (live data; only new test directories the harness or you create under `.local/tests/` or `.local/sync-*`)
- existing files in `tests/fixtures/` (add new ones only)
- `Directory.Build.props` and the version fields in `src/GrimList.Mobile/GrimList.Mobile.csproj`
- completed prompts and plans in `plans/DataManage/`
- everything outside `GrimList.DataLibrary/` except this program's state files
- in `GrimList.DataLibrary/`: `preview/`, `baselines/`, `.work/`, `.validation/`, existing `releases/` and `dist/` items, and existing `evidence/` files

## 10. Exit, state, and handoff

- Exactly one version is pinned, with evidence.
- Set this step's row in local `state.md` to `complete` or `blocked`, with commands, results and changed paths. Replace Current handoff with: pinned version and hash, counts, and the next prompt `prompt-02-datasheet-section.md`.
- Update `program_state.md` only if this step starts, completes or blocks the plan, changes a contract or a later plan's eligibility, or finds a new known failure.

## 11. Final response

State what changed, the files touched, each command with its real result, anything not run, any unresolved item, and the next prompt. Fixture tests are not proof of a live download. Do not claim that later steps are done.
