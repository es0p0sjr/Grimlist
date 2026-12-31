# Testing

How GrimList is tested, how to run part of it, and how to add a check. For machine setup, see [development.md](development.md). For package checks, see [deployment.md](deployment.md#verify).

On 2026-12-29 these ran: the harness with `--lf-json` in focused runs and, split into parallel parts, over all its checks; and the desktop smoke checks, full and with `--library-sync-only`. TODO: confirm the other commands; they were only checked against scripts and source.

## Overview

| Layer | Location | What it proves |
| --- | --- | --- |
| Regression harness | `tests/GrimList.Tests` | Rules, pricing, imports, storage and exports, using the Windows SQLite adapter |
| Desktop smoke checks | `src/GrimList.Desktop/SmokeChecks*.cs` | Real WPF controls call the shared behavior correctly |
| Python tests | `tools/reference_acquisition`, `tools/reference_audit` | The reference pipeline and audit |
| Android checks | `scripts/Test-*Android.py`, performance builds | Behavior on a device or emulator |
| Package checks | `scripts/Verify-AndroidRelease.py`, `scripts/Test-WindowsInstaller.py` and others | The exact files being delivered |

No CI configuration was found in the repository, so checks run locally.

## Regression harness

This is a console program, not xUnit, NUnit or MSTest, so `dotnet test` does not run it.

```powershell
# Preferred full run
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-Regression.ps1

# Direct run
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --lf-json
```

- It prints `PASS` or `FAIL` per check and exits non-zero when any check fails.
- It writes to a new GUID directory under `.local/tests` and prints `Artifacts: <path>`.
- `Test-Regression.ps1` keeps a log at `artifacts/distribution-evidence/regression.log` and deletes only its own successful run's directory. Failed runs keep their data. Options: `-LogPath`, `-TestArguments`, `-SkipBuild`.
- `--lf-json` uses Android's newline convention.
- The full run needs `pdftotext` and the files in `samples/`.
- One full run in a single process takes more than 10 minutes (2026-12-29). Allow for that in any time limit.
- The checks of the six reviewed errata examples read the archived official pages in `GrimList.DataLibrary/evidence/official-40k-poll`, which are not in Git. Without them they print `NOT RUN`. With them, all 651 approved errata of package `2026.12.31.5` fit the packaged library (2026-12-31): 236 applied and 415 already correct. Without wording, 265 of them wait.
- `--official-errata-only` also runs `ErrataOperationsChecks`: the CP cost of a Stratagem, a replaced enhancement, keywords of one model and detachment-only abilities.
- `--data-package-only` also runs `BundledEntriesChecks`: entries that the app adds, and old enhancements that nobody can choose.

Some checks run only with extra fixture arguments. A clean default run does not mean those ran.

### Focused runs

```powershell
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --battle-tracker-only --lf-json
```

Most flags are **early exits**: checks registered earlier in [`Program.cs`](../tests/GrimList.Tests/Program.cs) still run, so later flags take longer.

| Area | Flags |
| --- | --- |
| Bundled data | `--packaged-library-only`, `--included-library-only`, `--published-points-only`, `--library-sync-only`, `--data-package-only`, `--datasheet-package-only`, `--official-errata-only`, `--custodes-upgrade-only`, `--bootstrap-only` |
| Imports and sources | `--library-source-links-only`, `--bsdata-network-only`, `--stratagem-refresh-only`, `--mfm-only`, `--rules-packs-only`, `--import-storage-only` |
| Storage and startup | `--catalogue-import-regression-only`, `--catalogue-optimization-only`, `--startup-only`, `--startup-revisions-only`, `--factions-only` |
| References | `--reference-conflicts-only`, `--reference-identity-only`, `--reference-integration-only`, `--reference-recovery-only`, `--android-references-only`, `--disposable-reference-only` |
| Army rules | `--army-rules-only`, `--army-rule-coverage-only`, `--marine-stratagems-only`, `--warlord-only`, `--library-search-only` |
| Detachments | `--detachments-only`, `--detachment-budget-only`, `--nested-detachments-only`, `--stats-retirement-only`, `--stats-retirement-compatibility-only` |
| Enhancements and equipment | `--enhancement-evidence-only`, `--enhancement-weapons-only`, `--source-enhancements-only`, `--equipment-prices-only`, `--pantheon-only` |
| Conditional rules | `--compiled-rules-only`, `--conditional-engine-only`, `--conditional-only`, `--effective-only`, `--import-evaluation-only`, `--recipients-only`, `--recipients-fresh-only`, `--weapon-rules-only`, `--attachment-statlines-only` |
| Battles | `--battle-tracker-only`, `--primary-missions-only` |
| Output and caches | `--text-export-only`, `--metadata-optimization-only`, `--presentation-cache-only`, `--performance-only` |
| Other | `--historical-sample-only`, `--playtester-only` |

The same program has generator modes, such as `--build-effective-metadata` and `--audit-mfm`. They write files and are not tests.

### Real-source checks

Build Debug first, then:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-ReferenceFixtures.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-ReferenceFixtures.ps1 -IntegrationOnly
```

`-IntegrationOnly` also needs `artifacts/references-real/GrimList-References-11e.json`, which is not in Git.

### Other checks

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-BundledEnhancements.ps1   # bundled catalogues
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-BuildRetention.ps1        # release cleanup, on a synthetic tree
```

## Add a check

1. Find the closest `*Checks.cs` file, or add a new one with a static `Run(...)` method.
2. Register it in `tests/GrimList.Tests/Program.cs`. Place it before the flags that should include it.
3. Wrap each case in the supplied `Test("name", () => { ... })`, and throw to fail.
4. Use the supplied `root` directory for databases and files.
5. Cover one unsupported or invalid case, not only the valid one.
6. For a stored change, cover save, reopen and stale previews.
7. For network code, use a fixture `HttpMessageHandler`. Never call a live service.

## Fixtures

- `tests/fixtures` is immutable. `manifest.json` records SHA-256 hashes, and the [README](../tests/fixtures/README.md) explains each set.
- Never replace a fixture with current upstream content to make a check pass.
- `scripts/Acquire-ReferenceSources.ps1` uses `tests/fixtures/wahapedia/snapshots` as its cache, and its default step downloads pages. Do not run it casually; for new acquisitions, use the `references` command with a separate `--cache`.
- Name the archive a test needs. Do not assume a single `repository.zip` exists.
- Older absolute paths inside provenance files are history, not live references.

## Desktop smoke checks

They need a Debug build, or Release with `-p:IncludeSmokeChecks=true`. They create and change data, so always use a disposable directory. Several need the sibling files that a regression run generates; [development.md](development.md#desktop-smoke-checks) has the full command sequence. Check `<png>.result.txt` and the images, not only the exit code.

Focus flags, passed with `--smoke-test`:

`--pantheon-only`, `--enhancement-weapons-only`, `--army-rule-coverage-only`, `--enhancement-evidence-only`, `--battle-tracker-only`, `--primary-missions-only`, `--async-import-only`, `--library-sync-only`, `--reference-recovery-only`, `--full-import-only`, `--marine-stratagems-only`, `--army-rules-only`, `--stats-retirement-only`, `--detachment-budget-only`, `--detachments-only`, `--faction-loading-only`, `--windows-performance-only`, `--rules-packs-only`, `--mfm-only`, `--decimus-only`, `--attachment-statlines-only`, `--recipients-only`, `--weapon-rules-only`.

## Python tests

```powershell
python -B -m unittest tools.reference_acquisition.test_acquisition tools.reference_acquisition.test_collection tools.reference_acquisition.test_real_html tools.reference_acquisition.test_shared_sources tools.reference_acquisition.test_semantic_identity tools.reference_acquisition.test_coverage_cleanup

python -B -m unittest discover -s tools/reference_audit -p "test_*.py" -v

# The script that prepares sync/ (offline)
python -B -m unittest scripts.test_update_sync_data
```

## Export checks

| Script | Checks |
| --- | --- |
| `scripts/check_pdf_exports.py` | PDF text and pagination from smoke output. Needs `pdftotext`. |
| `scripts/check_yellowscribe_export.py` | A `.ros` file through the upstream parser. Needs Node; fixtures are in `tests/fixtures/upstream/yellowscribe`. It uploads nothing. |

## Known failures

These failures were there before the Sync data work. Compare a new failure with this list first, and remove a row when its check passes again.

| Run | Failure |
| --- | --- |
| Harness, full, `--rules-packs-only`, `--startup-revisions-only`, `--reference-recovery-only` and `--effective-only` | `New source archives bypass an existing enhancement recovery marker` |
| Desktop smoke, full | `Roster menu retained duplicate actions or lost a unique action`. It stops the run, so later checks do not run. |
| Desktop smoke, hidden behind that one | `Name screen missing.` and `A points-only unit needs an explicit missing datasheet message.` |

## Limits to report honestly

- Fixture HTTP checks do not show that a live source works.
- Desktop checks do not cover Android's SQLite, PDF or layout code.
- Activating a deep link from a script does not prove that a camera can read the QR code.
- MSI table and extraction checks do not prove install, repair, upgrade or uninstall.
- Timings vary. Do not claim a general speedup from one run. See [the performance README](../tools/GrimList.Performance/README.md).
