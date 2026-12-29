# 40kdc catalogue compatibility, 2026-12-25

The shared importer parsed all 36 factions from `wn-mitch/40kdc-data` commit
`3020ada1eab676da822502293880cc0828835bc8`. The current import and rules
pipeline did not pass the sole-source replacement test. The update was applied
to a disposable Windows database copy. The installed Windows app and Android
installation still use their existing databases.

## Backups

SQLite online backups of the installed Windows database and the separate data
preview are under `artifacts/database-backups/40kdc-pre-update-20261225-150206/`.
Both passed `PRAGMA integrity_check` and their SHA-256 hashes were independently
rechecked. Each backup has a manifest with its original path, hash and table
counts. The installed backup has 12 armies and 75 entries. The preview backup
has two armies and 15 entries. ADB found no connected Android device.

## Source and import

The repository ZIP in Downloads had SHA-256
`38a115ffc17f26d64f55c1abc34f672af3ffb6b2f57ce27d5d9237e8d352134d`.
Its ZIP comment identifies the tested commit, which also appears on the 1.6.2
release listing. The test repackaged the 53 generated NewRecruit JSON files
from `bsdata/json/` with their contents unchanged. GrimList's archive reader
expects catalogue files at the ZIP root or one directory below it. Shell
requests to GitHub and codeload were blocked by this session's network proxy.
[Repository](https://github.com/wn-mitch/40kdc-data)
[BSData export releases](https://github.com/wn-mitch/40kdc-data/releases)

| Catalogue metric | Installed Windows | Parsed 40kdc export |
| --- | ---: | ---: |
| Factions | 36 | 36 |
| Units | 2,199 | 3,211 |
| Units without parsed points | 118 | 85 |
| Detachment records | 668 | 641 |
| Custodes unit records | 39 | 84 |
| Custodes detachment records | 13 | 13 |
| Stratagem cards | 1,744 | 0 |

Of the 84 imported Custodes records, 55 come from source links explicitly
marked as allies. The remaining 29 match 29 of the 39 installed names.
The replacement replay offered four duplicate Titan choices to a 2,000-point
Custodes army. There were no exact normalized same-name groups inside the
installed active Custodes catalogue before the replay. Historical SQLite
snapshots include additional copies of older catalogue records.

## Replacement replay

The existing complete-faction merge preview contained 3,560 units and 1,788
stratagems and was blocked by the review workflow. It kept catalogue material
from the installed library.

A separate replay copied the installed backup, prepared a fresh dataset, reused
prior permanent IDs where the source aliases identified a unique same-faction
match, and applied it through ArmyStore. The replay database reopened with
3,211 active units and passed SQLite integrity verification. All 12 saved army
records and 75 entry IDs survived. Nine armies showed different calculated
totals. Two Death Guard entries became unresolved. The source has a plural
`Myphitic Blight-haulers` entry with matching initial prices and a different
source ID.

The app's built-in normalization injected 710 Space Marine stratagems from
the bundled October 14 Wahapedia supplement during the replay. The 40kdc
export supplied zero of these. The native 40kdc JSON in the same commit
contains 1,313 stratagem records across 35 faction files, including 50 for
Custodes. Those records link to abilities by ID and need an adapter beyond
the existing BSData ZIP import. The replacement application also needs to
suppress the bundled historical overlays for the 40kdc catalogue and keep
allied availability and roster identity intact.

The raw import, comparison and replay summaries are under
`artifacts/40kdc-compatibility/3020ada/`. The URL updater and Android rollout
remain pending a compatible source-only import.
