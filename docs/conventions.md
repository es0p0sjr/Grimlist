# Conventions

The full set of rules behind the short list in [AGENTS.md](../AGENTS.md). Many come from decisions the project owner made or bugs that were fixed, so check here before undoing something that looks odd.

## Where code belongs

- **Core** holds game rules, pricing, source parsing and export text. It must not reference UI, SQLite or platform code.
- **Application** holds use cases that both frontends need.
- **Platform** holds interfaces only; implementations go in the platform projects.
- **Persistence** holds all SQL and schema.
- **Desktop and Mobile** hold presentation and operating-system calls. If both need the same logic, move it down.

Never fix a rule in one frontend only. Use the shared helpers so both apps agree:

| Need | Use |
| --- | --- |
| Roster order | `RosterOrder.ByNameThenSize` |
| Library search | `UnitSearch.Matches` (names and imported keywords) |
| Enhancement choices and rejection reasons | `EnhancementPresentation` |
| Attachment candidates | `ArmySession.AttachmentCandidates` |
| Detachment budget and combinations | `DetachmentRules` |

## Code style

There is no formatter or linter, so match the surrounding file.

- Nullable reference types and implicit usings are on; do not add new nullable warnings.
- Use file-scoped namespaces and records for data. Change records with `with`.
- Split large UI classes into partial files named for the feature, such as `MainWindow.Leaders.cs` or `BattlePage.Qr.cs`.
- Throw `InvalidDataException` for bad input or a rejected edit, with a message a user can act on.
- Comment on why a guard exists, not on what the line does.
- Keep dependencies out. The desktop solution has no external NuGet packages, and restores can be offline.

## Editing and state

- Save through `ArmySession`. `Commit` saves before it publishes, so a failed save leaves state and history unchanged.
- Never edit a live SQLite file directly.
- Preserve army and entry IDs. Attachments, warlord and nominations refer to them.
- Keep undo/redo working for each new roster field, including duplication and reopening.
- Keep a selection that is no longer valid and report it. Do not silently delete it.
- Allow invalid drafts to be saved. Block only edits that make an exceeded limit worse.

## Prices and validation

- Null is unknown. Never turn a missing or empty price into zero or free.
- Check `Complete` and `Validated` before treating a total as final.
- A new rule needs both a selection guard and a whole-army check, because older saved armies skip the guard.
- Exports and validation report the roster as it is; they do not choose a warlord to make it pass.
- At 1,000 points, detachments may total 2 DP, **or** one detachment may cost 3 DP. The exception does not raise the combined budget.
- Equipment prices are independent of loadout coverage. See [equipment-pricing.txt](equipment-pricing.txt).

## Library data

- Every import goes through `LibraryWorkflow` preview and apply. The packaged catalogue at startup is the only exception.
- Keep provenance per item: `PointsSource`, `ProfileSource`, `StatsSource`, `CostSource` and card sources are separate. Never change `ProfileSource` to record package values.
- Show ability text through `AbilityProfile.DisplayText`, so that missing wording is named and never looks like an empty rule.
- Official detachment and enhancement costs beat catalogue costs, and the newer official date wins. Call `OfficialCosts.Preserve` in any new path that replaces detachments or enhancement cards, before normalization, which compares costs. Never change `Source` to record a cost.
- Call `OfficialChanges.Preserve` in any new path that builds a `Dataset` from another one. Never store a checklist status, and keep the warning when a match is not proved.
- Run any new path that merges, repairs or replaces library data through `OfficialErrata.Keep`, or `Remove` and `Reapply`, with `DataPackageUpdate.WithEvidence`. Never change library data while the errata are in it.
- Add an entry to `src/GrimList.Core/Resources/bundled-entries-11.json` only when the official pages list it, the user approved its text, and neither a unit upgrade nor an erratum gives it already. Then build a new data package, so it gets its official price.
- Identify a reference card by `ReferenceCard.StoredName` and show `Name`, because an official erratum can rename it. Store an enhancement choice with `Enhancements.Selection` and show it with `Enhancements.ShownName`.
- Before you add a missing enhancement, look for it in `UnitDefinition.DetachmentCosts`. The library stores the detachment upgrades of Epic Heroes there, with their text in `DatasheetSemantics.Abilities`. A card would be a second copy that nobody can choose.
- Never write official wording to a log, a status or a test fixture.
- Take notice and review text from `OfficialNotices` and `ReviewGroups`, so both apps say the same. A notice comes from the checklist or, for a copy without an entry, from the errata layer; never look either up in a frontend. Show a notice beside the rule; never hide or change the rule.
- Show the 40kdc-data credit through `DatasheetCredit` on every screen that reviews or manages library data, and only when it is needed.
- Check online sources only when the user presses a button. An offline or failed check must leave the library unchanged and say what was not checked.
- Keep 40kdc-data unit data out of the app, its fixtures and every release while its [licence is open](data-and-storage.md#open-data-risks).
- Match by stable ID or exact normalized name. Never guess a rename.
- A partial import must not delete, retire or clear what it does not mention.
- Only a complete, commit-pinned BSData source marked authoritative can retire a detachment. The app no longer downloads one, and a local import keeps the installed scope.
- `Stale` means an older readable reference. `Unresolved` means it could not be matched. Do not merge the two.
- Partial rules packs must stay labelled partial.
- An unsupported condition stays conditional and adds a warning. It must never grant eligibility or an effect.
- Do not invent rules, prices, URLs or coverage. A source date is provenance, not a promise that data is current.
- Preserve attribution when data comes from a cited source.

## Recovery and caches

- Recovery repairs only libraries that match a pinned source hash, edition and identity. Ambiguous evidence stays unresolved.
- Bump the right contract in [`LibraryRecoveryVersion`](../src/GrimList.Application/LibraryRecoveryVersion.cs) when the meaning of stored data changes:

  | Contract | Bump when you change |
  | --- | --- |
  | `Normalization` | How stored data is normalized |
  | `Compilation` | How rules are compiled |
  | `Availability` | Unit availability rules |
  | `Evaluation` | Army or effective-rule evaluation |

- Add each new recovery resource to the `Stamp` that uses it, or caches will not notice changes.
- Cache only static interpretation. Never cache a decision that depends on roster state.
- Cached data must always be rebuildable. Never collect `sources` or snapshot history as if it were cache.
- Do not wait for SQLite while holding a cache file lock.
- When you add a field to `Dataset`, review the faction header and dependency facts in `FactionLibrary`.

## Storage

- Make additive migrations only, and keep old formats readable. See [data-model.md](data-model.md#migrations).
- Do not rewrite history at startup.
- Keep SQL portable between Windows and Android, and keep blobs within bounded chunks.

## Battle features

- An exchange shares **only** player name, faction and disposition, plus internal IDs and a fingerprint. Army lists are discussed in person.
- QR is the main flow on phones. Keep copy and paste as the fallback, and do not require file saving.
- There is no embedded scanner; the phone's camera opens a `grimlist://battle/` link.
- There is no live score sync. Each device keeps its own record.
- Showing or hiding secondaries is display state and must not change battle data.
- `BattleQr.cs` is adapted from Project Nayuki's MIT-licensed encoder. Keep `tools/qr_reference/LICENSE.txt`, the embedded license and the pinned QR test data.

## Android interface

- Attach round-swipe gestures only to the fixed round heading. On the scrolling content they break vertical scrolling.
- Capture scroll state before clearing controls, and keep list row IDs stable. See [scroll-retention-investigation.txt](scroll-retention-investigation.txt).
- Discard results that finish after the army or page changed.
- Run imports and heavy work off the UI thread.

## Exports

- Text export omits source URLs and modifier diagnostics. Weapon counts come from saved selections. See [text-roster-export.txt](text-roster-export.txt).
- Uploading to Yellowscribe is always an explicit user action.

## User data safety

- Never seed a live library with fixtures, uninstall the app or clear phone storage to test something.
- Never delete `.local` wholesale. Preserve the paths listed in [data-model.md](data-model.md#files-in-the-data-directory).
- A copy of an open database is not a backup. Close the app first.
- Bug reports are reviewed and shared by the user; nothing is sent automatically.
- Do not commit databases, signing keys or environment files. `.gitignore` covers the known ones.

## Working practice

- Carry authorized work through to verification, and stop when asked.
- Be concise and practical. Do not ask for the same permission twice.
- Say exactly what ran. A focused run is not a full regression, and a fixture is not a live download.
- Do not claim a uniform speedup from lower allocations or a single timing.
- Remove temporary output your task created. Keep short results in docs, not databases or full logs.
- If policy blocks a deletion, report it. Do not retry through another mechanism.

## Documentation

- Follow the maintenance protocol in [AGENTS.md](../AGENTS.md): code and docs change together.
- Put current behavior in the maintained docs, and dated results in release notes or evidence files.
- Use relative links, and check that paths, flags and symbols exist.
- Write `TODO: confirm` instead of guessing.
