# GrimList development

Use this guide to set up a machine, build and run both apps, debug problems and maintain data. Test commands and flags are in [Testing](testing.md); packaging is in [Deployment](deployment.md).

See [How GrimList works](architecture.md) for the design and [Data and storage](data-and-storage.md) before using maintenance commands against a library. Older [Android verification](android-verification.md) notes describe historical limitations.

## Setup

| Tool | Needed for | Notes |
| --- | --- | --- |
| .NET 10 SDK | Everything | Not pinned. Earlier notes record 10.0.302; TODO: confirm the installed version. |
| Windows 10/11 | Desktop, tests | Tests use the Windows SQLite adapter. |
| MAUI Android workload | Android builds | `dotnet workload install maui-android`. TODO: confirm it is installed. |
| JDK 21 and Android SDK | Android builds | Earlier notes record platform 36 and build-tools 36.0.0; TODO: confirm. |
| Python 3.12 | Scripts, MSI builder | 3.12.1 was present on 2026-12-29. The MSI builder needs `msilib`, removed in 3.13. |
| `pdftotext` (Poppler or Xpdf) | Full test run, PDF import | Not needed to build, edit rosters or export PDFs. |
| Node.js | Yellowscribe export check only | Optional. |

### Environment variables

| Variable | Used by | Purpose |
| --- | --- | --- |
| `GRIMLIST_PDFTOTEXT` | Desktop, tests, `scripts/check_pdf_exports.py` | Full path to `pdftotext`. Optional if it is on `PATH`. |
| `ANDROID_HOME` | `scripts/Verify-AndroidRelease.py` | Android SDK path. |
| `JAVA_HOME` | Set by the Android publish script | Comes from `-JavaSdkDirectory`; you do not set it. |

No secrets or `.env` file are needed.

## Build and launch

Run commands from the repository root in PowerShell. The .NET 10 SDK is required for building or `dotnet run`. No external NuGet packages are referenced by the desktop solution; the separate mobile solution requires MAUI packages and the Android workload.

On 2026-12-29 the solution build (with `-m:1 -nr:false`) and the Android build ran successfully. TODO: confirm the other commands; they were only checked against project files and source.

```powershell
dotnet --version
dotnet build GrimList.slnx
.\Start-GrimList.ps1
```

`GrimList.slnx` contains the shared layers, Windows adapters, Desktop, Tests and the data utility. To build only the utility:

```powershell
dotnet build tools/GrimList.Data/GrimList.Data.csproj
```

The launcher runs Desktop in Release configuration with `.local` as its data directory. To work with an isolated development library:

```powershell
dotnet run --project src/GrimList.Desktop/GrimList.Desktop.csproj -- --data-dir .local/dev-library
```

Arguments after `--` go to GrimList. Relative data paths resolve from the working directory. Use a dedicated directory when loading synthetic fixtures or experimenting with imports.

`Directory.Build.props` enables nullable references, implicit usings and the latest compiler language version. It also ignores failed restore sources. There is no `global.json` pin in the current repository.

`Start-GrimList.ps1` opens the live `.local` library. Use `--data-dir` with a disposable directory for anything experimental.

### Android

```powershell
dotnet build src/GrimList.Mobile/GrimList.Mobile.csproj -p:JavaSdkDirectory="<jdk>" -p:AndroidSdkDirectory="<sdk>"
```

The usual paths are the defaults in `scripts/Publish-StandaloneAndroid.ps1`. To install a test build beside the real app, use an isolated identity; see [Deployment](deployment.md#test-identities).

### Tools outside the solutions

`GrimList.Bootstrap`, `GrimList.Performance` and `GrimList.WindowsPerformance` are in neither solution, so a solution build does not catch errors in them:

```powershell
dotnet build tools/GrimList.Bootstrap/GrimList.Bootstrap.csproj -m:1 -nr:false
dotnet build tools/GrimList.Performance/GrimList.Performance.csproj -m:1 -nr:false
dotnet build tools/GrimList.WindowsPerformance/GrimList.WindowsPerformance.csproj -m:1 -nr:false
```

### Build properties

| Property | Effect |
| --- | --- |
| `IncludeSmokeChecks=true` | Compiles smoke checks into a Release desktop build. |
| `IncludePerformanceChecks=true` | Adds diagnostics. On Android it also switches to `com.grimlist.perftest`. Never ship it. |

## Everyday workflow

1. Read the guide for the area you are changing, listed in [AGENTS.md](../AGENTS.md).
2. Change Core or Application first, then both frontends if the behavior is visible.
3. Run the closest focused check, then the full regression for shared behavior. See [Testing](testing.md).
4. Build the Android project too when shared code changes; the desktop solution does not include it.
5. Update the matching docs in the same change.

## Debugging

| Symptom | Check |
| --- | --- |
| Armies seem to be missing | Which data directory is open. The launcher uses `.local`; the executable uses `%LOCALAPPDATA%\GrimList`. |
| Wrong or stale rules after a code change | Whether `LibraryRecoveryVersion` needs a new contract. Reproduce in a disposable directory, which starts without caches. |
| "The library changed since preview" | Another operation changed the library. Preview again. |
| A price is unknown | The unit's `PointsWarning`, then **Manage data → Advanced → Repair missing points** (Android: **Repair missing prices** on the same screen). |
| PDF import fails | Whether `pdftotext` can be found. Scanned PDFs need OCR first. |
| A failed regression run | Its kept directory under `.local/tests` and the log. |
| Android starts and closes at once | `scripts/check_android_startup.py <apk>`. Stale native intermediates are a known cause; the publish script cleans first. |
| A locked compiler file during a build | Another build is running. Build one at a time with `-m:1 -nr:false`. |

## Publish a local build

To create a framework-dependent output directory:

```powershell
dotnet publish src/GrimList.Desktop/GrimList.Desktop.csproj -c Release -o artifacts/documented-build
```

This is a local publish, not an installer or remote deployment. A framework-dependent executable requires the matching .NET Windows Desktop runtime on the destination machine. The source launcher requires the SDK. Launching the published executable directly defaults to `%LOCALAPPDATA%\GrimList`, so pass `--data-dir` if you want a specific library.

## Core regression checks

[Testing](testing.md) lists the preferred wrapper script, focused flags and how to add a check. This section maps areas to check files. The tests are an executable harness, not an xUnit/NUnit/MSTest project. Run the program to execute its checks:

```powershell
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj
```

The harness prints `PASS`/`FAIL`, writes fixtures to a fresh GUID directory under `.local/tests`, prints that artifact path, and returns a nonzero exit code when checks fail. Its normal run includes a real PDF extraction check, so configure `pdftotext` if it is not discoverable:

```powershell
$env:GRIMLIST_PDFTOTEXT = 'C:\tools\pdftotext.exe'
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj
```

The executable must exist at the configured path. The importer also checks known Git for Windows/dnGrep locations and PATH. Text/JSON imports do not require this tool, but the full current harness treats a failed PDF extraction check as a failure.

| Area | Existing checks to consult |
| --- | --- |
| Persistence, source updates and base calculations | `Program.cs` |
| BSData parsing and multi-army inheritance | `BsDataChecks`, `BsDataProfileChecks`, `AllArmyChecks` |
| Size, contextual, model and equipment pricing | `ContextualPricingChecks`, `PricingPatternChecks`, `PricingRepairChecks`, `UpgradePricingChecks` |
| Equipment editing and constraints | `LoadoutChecks`, `LoadoutOptionChecks`, `SelectionLimitChecks` |
| Attachments and structural permissions | `LeaderChecks`, `MultipleLeaderChecks`, `AssociationChecks`, `AttachmentCombinationChecks`, `CrossFactionLeaderChecks` |
| Army legality and available units | `ArmyValidationChecks`, `MusterChecks`, `WarlordChecks`, `UnitAvailabilityChecks`, `AlliedChecks` |
| Detachments, enhancements and references | `DetachmentChecks`, `MultiDispositionChecks`, `EnhancementChecks`, `EnhancementDefenceChecks`, reference checks |
| Derived effects and exports | `AttachedEffectChecks`, `DatasheetReferenceChecks`, `ExportChecks` |

Some extra checks run only when given real catalogue/dataset fixture arguments. A successful default run does not imply those optional paths ran. The relevant check files parse their own flags; for example, `--loadout-catalogue <dataset.json>` supplies normalized imported data to several equipment/effect checks, while `--reference-catalogue` consumers use raw catalogue/reference fixtures. Inspect all consumers of a shared flag before assembling a command.

Tests commonly use synthetic datasets or fixture HTTP handlers. A passing local run does not establish that an external download/upload service is currently reachable.

## Desktop smoke checks

Desktop has its own [`SmokeChecks`](../src/GrimList.Desktop/SmokeChecks.cs) partial class suite. It exercises actual WPF controls, rendering and feature workflows. Use a dedicated data directory because the checks create and change test armies and library data.

```powershell
$smokeRoot = Join-Path $PWD ('.local\docs-smoke-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $smokeRoot | Out-Null
$smokeImage = Join-Path $smokeRoot 'desktop.png'
$testLog = dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj
if ($LASTEXITCODE -ne 0) { throw 'Regression fixture generation failed.' }
$fixtureRoot = ($testLog | Where-Object { $_ -like 'Artifacts: *' } | Select-Object -Last 1).Substring(11)
dotnet run --project src/GrimList.Desktop/GrimList.Desktop.csproj -- --data-dir (Join-Path $fixtureRoot 'ui') --smoke-test $smokeImage
Get-Content ($smokeImage + '.result.txt')
```

Startup runs the checks when the window reaches application idle, writes screenshots/result files and closes the window. The data directory must be the regression run's generated `ui` directory: several smoke checks require sibling fixture JSON files. Inspect the result file and captured images as well as process output. Some catalogue-specific desktop checks depend on locally available source fixtures, so inspect their conditions before claiming complete real-catalogue coverage.

`SmokeChecks.*.cs` groups checks for menus, exports, references, detachments, pricing, attachments, enhancements, allies and other UI features. Core checks cover rule behavior; desktop checks verify the controls invoke that behavior correctly.

## Additional scripts

| Script | Purpose and prerequisites |
| --- | --- |
| [`check_pdf_exports.py`](../scripts/check_pdf_exports.py) | Extracts and checks PDFs from the desktop export smoke fixtures. Requires Python and `pdftotext`; pass the directory containing those fixture PDFs. |
| [`check_yellowscribe_export.py`](../scripts/check_yellowscribe_export.py) | Checks a `.ros` export using supplied upstream parser files. Requires Python, Node and the upstream files described in its opening comment. It does not upload the roster. |
| [`trace_attachment_source.py`](../scripts/trace_attachment_source.py) | Diagnoses source-level attachment data; inspect its argument parsing before use. |
| [`build_core_stratagems.py`](../scripts/build_core_stratagems.py) | Builds bundled reference data; review its source inputs and output paths before regenerating resources. |

These scripts are separate tools and are not all invoked by the normal C# regression harness.

## Data maintenance commands

The command implementation is [`tools/GrimList.Data/Program.cs`](../tools/GrimList.Data/Program.cs). Invoke commands using:

```powershell
dotnet run --project tools/GrimList.Data/GrimList.Data.csproj -- <command> <arguments>
```

Angle-bracket arguments below are placeholders. Quote paths with spaces. This table covers the maintenance commands; [Interfaces](interfaces.md#data-cli) lists every command, grouped by whether it writes to a library. The program's fallback usage line is shorter than its full implemented command set; consult the dispatch branches when extending commands.

| Command and arguments | Effect |
| --- | --- |
| `inspect-allies <dataset.json>` | Reads a dataset file and prints native/allied availability summaries. |
| `inspect-attachments <data-dir> <army-id> <bodyguard-entry-id> <comma-separated-character-entry-ids> <report-dir>` | Evaluates a proposed attachment group and writes diagnostic text/JSON. |
| `audit-pricing <data-dir> <cached-repository.zip> <report-dir> [--apply]` | Writes pricing recovery and default-loadout reports; applies repairs only with `--apply`. |
| `refresh-associations <data-dir> <cached-repository.zip> <report-dir> [--apply]` | Rebuilds matching-provenance association metadata; optional application. |
| `refresh-muster <data-dir> <cached-repository.zip> <report-dir> [--apply]` | Rebuilds matching-provenance detachment keyword metadata; optional application. |
| `import-bsdata-all <data-dir> <edition> <repository.zip>` | Imports all armies from a local ZIP and immediately applies the merged library after writing backups. |
| `build-mfm-detachments <faction> <table.txt> <source.json> <output.json>` | Writes a reference package from a detachment table and source metadata. |
| `references <plan-factions/plan/discover/acquire/import-snapshot/parse/build-pack/audit/update> [options]` | Generic source acquisition, immutable snapshots, matching and portable pack preparation. See [Reference acquisition](reference-acquisition.md). |
| `import-rules <data-dir> <rules.json>` | Backs up and immediately imports reference rules. |
| `migrate-detachment-dispositions <data-dir>` | Immediately migrates stored disposition metadata. |
| `repair-loadout-limits <data-dir> <catalogue.json>` | Immediately applies the targeted loadout-limit repair from catalogue data. |
| `refresh-catalogue-pricing <data-dir> <catalogue.json>` | Immediately refreshes supported catalogue pricing/equipment metadata. |
| `repair-missing-points <data-dir> <points.json>` | Immediately fills eligible missing prices from supplied data; rejects already-priced replacements. |

Commands using `cached-repository.zip` call `BsDataClient.ReadCached`: they also require the cache's adjacent `source.json` and a matching archive hash. An arbitrary ZIP alone is insufficient for those commands. The desktop local-source workflow can read a standalone repository ZIP.

Commands opening `ArmyStore` can create/migrate database schema even when their main action is inspection or preview. Work on a copied library for diagnostics where you need the original database untouched. Immediate-apply commands do not show the desktop preview dialog.

Metadata refreshes apply only to units whose stored profile provenance matches the cached source. This avoids treating a different revision as a metadata-only repair. Review the generated report before adding `--apply`.

## Maintaining behavior and documentation

Keep game calculations and catalogue interpretation in Core, with Desktop responsible for interaction and display. When changing a rule, inspect both its selection guard and whole-army validation path; an existing saved army may need to report a problem even when new additions are already blocked.

For imported data changes, preserve source metadata and stable identities, test a representative unsupported/invalid case, and verify persistence or merge behavior when the stored shape changes. Use matching existing checks instead of relying only on a screenshot.

Update the guide closest to the behavior: [Using GrimList](user-guide.md) for workflows, [How GrimList works](architecture.md) for implementation, [Data model](data-model.md) for records and tables, [Data and storage](data-and-storage.md) for import/persistence behavior, and [Interfaces](interfaces.md) for contracts and commands. [Conventions](conventions.md) holds the full rule set. Keep sample prices explicitly historical or synthetic. Avoid presenting a cached catalogue audit as proof about a later source revision.
