# Plan 04: errata that need a new operation in the app

Status: built on 2026-12-31, except `SetModelCount`, which the user did not choose. Not released and not published.

| Erratum | Operation | Effect for the user | State |
| --- | --- | --- | --- |
| Genestealer Cults, Primed and Readied | `SetCost`, only for the CP cost of a Stratagem | It costs 2 CP | In package 31.4 |
| Tyranids, Null Nodules becomes Enhanced Senses | `ReplaceEnhancement` | The upgrade can be chosen. A saved army with the old one gets a warning | In package 31.4 |
| Deathwatch, keywords of two models | `AddKeyword` with `Model` | Text only. No rule of the app reads it | In package 31.4 |
| Deathwatch, unit composition of the Talonstrike Kill Team | `SetModelCount` | The app would allow only the official numbers of models | Not chosen, stays open |
| Necrons, Lord of Deceit of the Deceiver | `SetText` on an ability that needs a detachment | The official text | Built. The proposal waits for the approval of the user |

## Rules for all operations

- An operation names the old and the new value. A CP cost that is neither does not fit.
- Undo is exact, and `Dataset.Validate` refuses a layer that cannot be undone.
- Unit and detachment prices still come only from the points sections. The builder compares the price of a new enhancement with the
  points page and stops when they differ.
- The app refuses unknown operations. An app that knows them must be released before a package that has them is published.
- The app never changes a saved army by itself.

## Limits

- The app does not calculate the +1 BS of Enhanced Senses. It shows the text.
- Another erratum cannot change an enhancement that `ReplaceEnhancement` added, because the reader sees only the packaged library.

## Added after it: missing and old enhancements (package 31.5)

Approved by the user on 2026-12-31:

- Beacon Angelis and Mission Tactics of Deathwatch Support, and 8 other missing enhancements, are in
  `src/GrimList.Core/Resources/bundled-entries-11.json`. Prelude Performer was approved too, but an approved erratum already gives it
  as the new name of Periapt of Torments, so it is not bundled.
- 27 old enhancements are blocked with `DelistedEnhancements`. Periapt of Torments was the 28th.
- 20 names that differ from the official ones are matched. Lord of Deceit has the official text.

Limit: the app adds [HEAVY] for Gunnery Honours. The other new entries that were tried show only their text.
