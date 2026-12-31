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
| Prepare | `PrepareAsync`, `PreparePublishedPointsAsync`, `PrepareReferenceImportAsync`, `PrepareRestoreAsync`, `ResolveReferenceConflictsAsync`, `SetReferencePreferenceAsync` |
| Apply | `ApplyAsync`, `ApplyReferenceImportAsync` |
| Repair | `ScanPrices`, `PreviewRepairAsync`, `ApplyRepair` |

`DownloadAsync` reads only the official 10th-edition points and rejects any other edition before it sends a request.

`LibraryPreview.Summary` holds change counts by kind and the items that need a check.

`LibraryPreview.CanApply` is false when nothing changed or a reference conflict is open. Apply fails if the library changed after the preview. Documents are limited to 128,000,000 bytes.

`PrepareRestoreAsync(id, cancellation)` reviews a full replacement by a stored version. Take the ID from `IArmyRepository.LibraryVersions`. It throws `InvalidDataException` for an unknown or damaged version or one of another game or edition. See [Restore an earlier library version](data-and-storage.md#restore-an-earlier-library-version).

### `LibrarySync`

Checks the online sources for both frontends. It never writes the library.

| Member | Result |
| --- | --- |
| `CheckAsync(progress, cancellation)` | `LibrarySyncResult(CheckedAt, Sources, Preview, Message)`. `Preview` is null when there is nothing to apply; otherwise pass it to `LibraryWorkflow.ApplyAsync`. |
| `LastCheck()` | The last finished check without its preview, or null when there is none or the saved status is unreadable. |

`Sources` holds one `SyncSourceStatus(Id, Name, State, Installed, Available, Detail)` for `grimlist-data` and one for `wahapedia-stratagems`. When the library or the package has approved errata, a third one, `official-pages`, reports the [official wording](data-and-storage.md#official-wording); its `Installed` is always empty. `State` is one of:

- `UpToDate`, `Changes`: the source was checked.
- `Failed`: the source could not be read, or its changes were left out. In the second case `Available` names the revision that was read.
- `IncludedCopy`: the online file could not be reached and the copy in the app was compared. The preview can still hold its changes.
- `NotApplicable`: nothing was checked.

The included copy is compared only when it is newer than the installed GrimList data revision, or when none is installed.

### GrimList data package

`grimlist-data-11e.json` is the file behind the `grimlist-data` source. Read by `DataPackageRelease`, applied by `DataPackageUpdate.Compose`, `ComposeErrata` and `ComposeChecklist`.

| Property | Value |
| --- | --- |
| Address | `https://raw.githubusercontent.com/es0p0sjr/Grimlist/main/sync/grimlist-data-11e.json` |
| Envelope | `{"FormatVersion":2,"Sha256":"...","Data":{...}}`. The hash covers the raw `Data` text. |
| Revision | `grimlist-data-11e-YYYY.MM.DD.N` in `Data.ReleaseId` |
| Sections | `Units`, `Detachments`, `Enhancements`, `Review`, `Warnings`, and optionally `Errata`, the [errata checklist](data-and-storage.md#official-errata-checklist), and `Corrections`, the [approved errata](data-and-storage.md#official-errata), in which unknown fields are refused. A separate units package also has [`Datasheets`](data-and-storage.md#datasheets-from-a-units-package), in which unknown fields are refused. Other unknown sections are ignored. |
| Limits | 16 MiB, 15 seconds, 4 requests including redirects |
| Redirects | None to another address. Only `mfm-points.json`, a release asset, may redirect to `release-assets.githubusercontent.com` or `objects.githubusercontent.com`. |
| Sources | Every row must name an HTTPS page on `mfm.warhammer-community.com` or `40k-rules.warhammer-community.com` |

The included copy is used when the address cannot be reached, answers 403, 404, 429 or a server error, or holds an older revision. A wrong hash, another host, an invalid row, or the same revision with other content than the included copy is an error and never falls back.

**Choose local source** and **Download from URL** under **Advanced** accept the same file. The import layer and faction options do not apply to it.

`mfm-points.json` (format 1, at most 2 MiB) follows the same rules through `PublishedPointsRelease` and holds unit prices only. On Windows it stays available as the points package under **Advanced**. `ReleasePackage` holds the shared rules.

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
- `LoadSyncStatus` and `SaveSyncStatus` keep the last sync check as JSON. Saving must not change the library revision. The defaults store nothing.
- `LibraryVersions(limit)` returns `StoredLibraryVersion(Id, Name, Version, ImportedAt)` for earlier versions with a snapshot, newest first, without the active one. It must not read whole snapshots. The default is an empty list.
- `LoadLibraryVersion(id)` returns null for an unknown ID or a version without a snapshot, and throws `InvalidDataException` for a damaged one. The default returns null.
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
| `raw.githubusercontent.com` | The two files of **Sync data**, from the `sync/` folder on `main`: `grimlist-data-11e.json` and `wahapedia-stratagems-11e.zip` |
| `github.com` and its release asset hosts | `mfm-points.json` on the `data-points` release, only under **Advanced** on Windows |
| Any HTTPS host | A supported file whose URL the user enters under **Advanced** |
| `wahapedia.ru` | The 11th-edition Stratagem export, only for **Refresh Wahapedia stratagems** and its download link under **Advanced** |
| `40k-rules.warhammer-community.com` | The updates pages whose [official wording](data-and-storage.md#official-updates-pages) approved errata still need, only during **Sync data** |
| Warhammer Community MFM pages | Official 10th-edition points |
| `yellowscribe.link` | Roster upload, only on the user's explicit request |

Links such as the 40kdc-data credit (`https://40kdc.alpacasoft.dev`) only open the browser; the app itself sends nothing there.

### Stratagem file

`wahapedia-stratagems-11e.zip` is the file behind the `wahapedia-stratagems` source, at `https://raw.githubusercontent.com/es0p0sjr/Grimlist/main/sync/wahapedia-stratagems-11e.zip`. Read by `WahapediaStratagemExport.DownloadPublishedAsync` and `ReadForSync`.

- One ZIP with `Stratagems.csv`, `Factions.csv` and `Last_update.csv` of the same export. The ZIP and each file can have at most 8,000,000 bytes. The time limit is 60 seconds and no redirect is followed.
- The revision is the time in `Last_update.csv`. An older export changes nothing.
- There is no fallback to Wahapedia or to the export in the app: on a failure the installed Stratagems stay.

GitHub can keep serving the previous version of both files for about five minutes after a push.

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
| `import-bsdata-all <data-dir> <edition> <repository.zip>` (the ZIP is required; without it the command stops before opening the library) |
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
