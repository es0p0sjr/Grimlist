# Interfaces

GrimList has no server and no HTTP API. Its interfaces are the shared service classes, the platform contracts, command-line tools, app arguments, file formats and one Android deep link.

Command syntax below was read from source. TODO: confirm by running; none of it was executed when this page was written.

## Application services

Both frontends use these classes from `src/GrimList.Application`.

### `ArmySession`

The only way to edit a roster. It keeps the open army, selection, calculated result and undo/redo history.

| Group | Members |
| --- | --- |
| State | `Army`, `Result`, `Context`, `Dataset`, `SelectedEntry`, `NewIssues`, `Mutation`, `CanUndo`, `CanRedo` |
| Lifecycle | `Create`, `Open`, `Restore`, `Save`, `ReloadLibrary`, `DuplicateArmy`, `DeleteArmy` |
| Units | `AddUnit`, `RemoveUnit`, `DuplicateUnit`, `ResizeUnit`, `Attach`, `AttachmentCandidates` |
| Equipment | `ChooseEquipment`, `AdjustEquipment`, `ResetLoadout` |
| Rules | `SelectEnhancement`, `SelectChoice`, `SelectWarlord`, `SelectMusterNomination`, `AddDetachment`, `RemoveDetachment`, `SelectDisposition` |
| History | `Undo`, `Redo` |

Contract:

- `Commit` validates, normalizes, calculates and saves **before** it publishes state. A failed save changes nothing.
- Rejected edits throw `InvalidDataException` with a message meant for the user.
- `PropertyChanged` fires on the calling thread with a null property name. Read `Mutation` to see what changed.
- `RunAsync` moves work off the UI thread; the frontend must dispatch its own UI updates.

### `LibraryWorkflow`

The only way to change the library: **read → prepare → apply**.

| Step | Members |
| --- | --- |
| Read | `ReadDocumentAsync`, `ReadIncludedAsync`, `ReadIncludedStratagemsAsync`, `ReadPublishedPointsAsync`, `DownloadAsync`, `DownloadSourceLinkAsync`, `DownloadWahapediaStratagemsAsync` |
| Prepare | `PrepareAsync`, `PreparePublishedPointsAsync`, `PrepareReferenceImportAsync`, `ResolveReferenceConflictsAsync`, `SetReferencePreferenceAsync` |
| Apply | `ApplyAsync`, `ApplyReferenceImportAsync` |
| Repair | `ScanPrices`, `PreviewRepairAsync`, `ApplyRepair` |

`LibraryPreview.CanApply` is false when nothing changed or a reference conflict is open. Apply fails if the library changed after the preview. Documents are limited to 128,000,000 bytes.

`ArmyWorkspace` bundles a repository, session and workflow for a frontend.

## Platform contracts

Defined in [`Contracts.cs`](../src/GrimList.Platform/Contracts.cs). Changing one means changing every implementation.

| Contract | Purpose | Windows | Android |
| --- | --- | --- | --- |
| `ISqliteConnection`, `ISqliteConnectionFactory` | SQL, bounded blobs, batches, transactions | `WindowsSqliteConnection` | `AndroidSqliteConnection` |
| `IPlatformPaths` | Data, cache, backup and release directories | `WindowsPaths` | `MobilePaths` |
| `IPdfTextExtractor` | Text from PDF imports | `WindowsPdfTextExtractor` (runs `pdftotext`) | `AndroidPdfTextExtractor` (Android 15+) |
| `IRosterPdfExporter` | PDF export | `DesktopPdfExporter` | `AndroidRosterPdf` |
| `IClipboardService` | Copy text | `DesktopClipboard` | `MobileClipboard` |
| `IFileSharing` | Share or save a file | `WindowsFileSharing` | `MobileFileSharing` |
| `IFilePicker` | Pick a document as a stream | Desktop uses its own dialogs | `MobileFilePicker` |
| `IArmyRepository` | Armies, library, context, imports | `ArmyStore` (shared) | `ArmyStore` (shared) |

Rules for implementers:

- `PickedDocument` is a stream. Never assume a file path; Android supplies content URIs.
- A repository that returns a non-null `LoadedLibrary.Revision` must check it inside the transaction that publishes the new library.
- `ApplyPreparedImport` runs its callback inside the transaction. If the callback throws, the import rolls back.

## Desktop arguments

```powershell
GrimList.exe [--data-dir <directory>] [--smoke-test <absolute-png-path>] [<focus-flag>]
```

| Argument | Effect |
| --- | --- |
| `--data-dir` | Uses that directory instead of `%LOCALAPPDATA%\GrimList`. |
| `--smoke-test` | Runs UI checks, writes the image and `<png>.result.txt`, then exits. Only in builds compiled with smoke checks. |

Focus flags are listed in [testing.md](testing.md#desktop-smoke-checks).

## Android deep link

`grimlist://battle/<data>` opens a battle exchange for review. The prefix is `BattleQr.LinkPrefix` and `MainActivity` receives it. Opening a link never creates a battle by itself. Links are limited to 1,800 characters.

## File formats

| Format | Used for | Notes |
| --- | --- | --- |
| Dataset JSON | Library import and export | `DataJson` options: case-insensitive names. See [data-and-storage.md](data-and-storage.md#dataset-format). |
| Reference JSON | Rules without units | `ReferenceOnly: true`. See the [format guide](runbooks/android/REFERENCE-LIBRARY-FORMAT.txt). |
| Rules pack JSON | Versioned overrides | See [rules-packs.md](rules-packs.md). |
| BSData `.zip`, `.json`, `.cat`, `.gst` | Catalogue import | Edition 10 uses CAT, edition 11 uses JSON. |
| Wahapedia ZIP | Stratagem refresh | Needs `Factions.csv`, `Stratagems.csv` and `Last_update.csv` from one export. |
| MFM PDF or text | Points import | Points only. |
| `GRIMBATTLE1:` text | Battle exchange | Brotli-compressed JSON in base64. |
| `.ros` | Yellowscribe export | Not a round-trip backup. |
| Text and PDF | Roster sharing | Export only. |
| Bug report ZIP | Saved or shared by the user | Never sent automatically. |

## Network endpoints

All calls are user-triggered.

| Host | Purpose |
| --- | --- |
| `github.com`, `api.github.com`, `codeload.github.com` | BSData catalogues, the MFM mirror, and the `data-points` release asset of this project |
| `wahapedia.ru` | Reference rules and the stratagem export |
| Warhammer Community MFM pages | Official points |
| `yellowscribe.link` | Roster upload, only on the user's explicit request |

TODO: confirm that the `data-points` release asset is published. Without it, **Update data** falls back to the included package.

## Data CLI

```powershell
dotnet run --project tools/GrimList.Data/GrimList.Data.csproj -- <command> <arguments>
```

`<cached.zip>` needs its matching `source.json` beside it. Commands that take `<data-dir>` open `ArmyStore`, which can create or migrate the database even when they only report.

### Read files, write reports

| Command | Effect |
| --- | --- |
| `export-library <grimlist.db> <output.json>` | Exports the active library. Opens the database read-only; the output must not exist. |
| `verify-library <library.json> <new-dir>` | Imports, applies and reloads a library in a new directory. |
| `replay-wahapedia-stratagems <csv-dir> <backup.db> <new-dir>` | Rehearses a stratagem export on a copy of a database backup and writes a review file. |
| `inspect-allies <dataset.json>` | Prints native and allied availability. |
| `audit-references <dataset.json> <report.json>` | Writes a reference coverage report. |
| `preview-reference-import <dataset.json> <references> <changes.json>` | Writes reference decisions; fails on conflicts. |
| `reference-audit-input <repository.zip> <source.json> <imported.json> <catalogues.json>` | Exports input for `tools/reference_audit`. |

### Build packages

| Command | Effect |
| --- | --- |
| `export-reference-pack <dataset.json> <pack.json>` | Exports display reference cards. |
| `build-reference-pack <source.json> <edition> <output.json>` | Builds a reference package. |
| `build-audited-reference-pack <dataset.json> <imported.json> <existing-pack.json> <output.json>` | Builds and replays an audited pack. |
| `build-mfm-detachments <faction> <table.txt> <source.json> <output.json>` | Builds a detachment reference package. |
| `export-enhancement-semantics <repository.zip> <source.json> <output.json>` | Exports enhancement conditions. |
| `references <command> [options]` | Runs the Python pipeline: `plan-factions`, `plan`, `discover`, `acquire`, `import-snapshot`, `parse`, `build-pack`, `audit`, `update`. See [reference-acquisition.md](reference-acquisition.md). |

### Preview first, apply with `--apply`

| Command |
| --- |
| `audit-pricing <data-dir> <cached.zip> <report-dir> [--apply]` |
| `refresh-associations <data-dir> <cached.zip> <report-dir> [--apply]` |
| `refresh-muster <data-dir> <cached.zip> <report-dir> [--apply]` |

`inspect-attachments <data-dir> <army-id> <bodyguard-entry-id> <character-entry-ids> <report-dir>` only reports, but also opens the store.

### Apply immediately

**No preview.** Run these on a copy unless the user asked for the change.

| Command |
| --- |
| `import-bsdata-all <data-dir> <edition> [repository.zip]` |
| `import-rules <data-dir> <rules.json>` |
| `migrate-detachment-dispositions <data-dir>` |
| `repair-loadout-limits <data-dir> <catalogue.json>` |
| `refresh-catalogue-pricing <data-dir> <catalogue.json>` |
| `repair-missing-points <data-dir> <points.json>` |

## Bootstrap tool

`tools/GrimList.Bootstrap` works on catalogue resources, never on a user database.

| Arguments | Effect |
| --- | --- |
| `--validate-bundled` | Validates every bundled catalogue. Both publish scripts run it. |
| `--audit-equipment <library.json.gz>` | Reports equipment price coverage. |
| `--build-equipment-evidence <repository.zip> <output>` | Generates price recovery data. |
| `--build-army-rule-evidence <archives> <output>` | Generates army-rule recovery data. |
| `<library.json or --regenerate-bundled> <output-dir> <release-id> [archives]` | Builds a bootstrap catalogue. |

## Test harness and scripts

Test flags are in [testing.md](testing.md). Publish and verification scripts are in [deployment.md](deployment.md).
