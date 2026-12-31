# GrimList agent guide

Single source of truth for coding agents. Detail lives in `docs/`; open those files only when the index below says so.

## 1. Project Overview

GrimList is an offline army builder and battle tracker for Warhammer 40,000. It ships as a Windows desktop app and an Android app over shared C# rules, import and persistence code. Users build, validate and export rosters against a unit library, and track battles.

Data stays on the device: there is no server, account, telemetry or background sync. Library updates are user-triggered and reviewed before they apply, except the catalogue packaged with each installer, which activates once per revision.

## 2. Tech Stack

- C# on .NET 10 (`net10.0`), nullable and implicit usings enabled. No `global.json`, so the SDK is not pinned.
- Desktop: WPF, `net10.0-windows10.0.18362.0`. Android: .NET MAUI, `net10.0-android`, minimum API 30.
- Storage: SQLite through `winsqlite3` on Windows and Android's own SQLite.
- NuGet: `Microsoft.Maui.Controls` (Mobile only). The desktop solution has no external packages.
- Tooling: Windows PowerShell scripts and Python 3.12 (the MSI builder needs `msilib`, removed in 3.13).
- Tests: a custom console harness (not xUnit/NUnit/MSTest) plus Python `unittest`.

## 3. Commands

Run from the repository root in PowerShell.

On 2026-12-29 the solution build, the Android build and focused checks of this form ran successfully. TODO: confirm the others; they were only checked against scripts and source. One full regression takes more than 10 minutes and has one known failure; see [docs/testing.md](docs/testing.md#known-failures).

```powershell
# Install: Desktop needs only the .NET 10 SDK (build restores). Android also needs this workload:
dotnet workload install maui-android

# Build and typecheck (there is no separate typecheck command)
dotnet build GrimList.slnx -m:1 -nr:false

# Build Android (JDK/SDK paths: see docs/development.md)
dotnet build src/GrimList.Mobile/GrimList.Mobile.csproj -p:JavaSdkDirectory="<jdk>" -p:AndroidSdkDirectory="<sdk>"

# Run Desktop against an isolated library (use this for development)
dotnet run --project src/GrimList.Desktop/GrimList.Desktop.csproj -- --data-dir .local/dev-library

# Run Desktop against the live .local library
.\Start-GrimList.ps1

# Full regression: builds, runs, logs, then deletes its own test data on success
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-Regression.ps1

# Focused checks (flags: docs/testing.md)
dotnet run --project tests/GrimList.Tests/GrimList.Tests.csproj -- --battle-tracker-only --lf-json

# Python reference-pipeline tests (one module; full list: docs/testing.md)
python -B -m unittest tools.reference_acquisition.test_acquisition
```

- Lint/format: no linter or formatter is configured. Compiler warnings are the only static check.
- Release packaging: [docs/deployment.md](docs/deployment.md).

## 4. Architecture Summary

Two thin frontends call one shared application layer, which owns the editing session and the import workflow. Core holds all game logic and has no UI or SQLite dependency. Persistence owns the schema behind an injected SQLite connection. Edits flow frontend → `ArmySession` → Core validation → `ArmyStore`; library updates flow source → parse → preview → apply in one transaction. **Sync data** is the main update path on both platforms: `LibrarySync` downloads the GrimList data package and the Wahapedia Stratagem export from the `sync/` folder on `main` on GitHub, reads the official pages that approved errata still need, and returns at most one review.

- `src/GrimList.Core`: models, pricing, rules, BSData/MFM parsing, export text. See [docs/architecture.md](docs/architecture.md).
- `src/GrimList.Application`: `ArmySession`, `LibraryWorkflow`, `LibrarySync`, packaged catalogue, recovery, battle records and exchange. See [docs/architecture.md](docs/architecture.md).
- `src/GrimList.Platform`: contracts for storage, paths, files, clipboard, sharing and PDF. See [docs/interfaces.md](docs/interfaces.md).
- `src/GrimList.Persistence`: `ArmyStore`, SQLite schema and snapshot formats. See [docs/data-model.md](docs/data-model.md).
- `src/GrimList.Platform.Windows`: Windows SQLite, paths and PDF text adapters. See [docs/interfaces.md](docs/interfaces.md).
- `src/GrimList.Desktop`: WPF frontend and its smoke checks. See [docs/architecture.md](docs/architecture.md).
- `src/GrimList.Mobile`: MAUI Android frontend and Android adapters. See [docs/android-architecture.md](docs/android-architecture.md).
- `tools/`: data CLI, catalogue bootstrap, performance hosts, Python reference pipeline. See [docs/interfaces.md](docs/interfaces.md).
- `tests/GrimList.Tests`: regression harness over pinned fixtures. See [docs/testing.md](docs/testing.md).

## 5. Conventions

- Put game rules, pricing and source parsing in Core. Never fix a rule separately in one frontend.
- Change rosters through `ArmySession` and persist through `ArmyStore`. Never edit a live SQLite file directly.
- Route every library change through `LibraryWorkflow` preview, then apply.
- Merge, repair or replace library data only without the official errata, and write them again: `OfficialErrata.Keep` or `Reapply`.
- Preserve army IDs, entry IDs, unit IDs/aliases, per-item source provenance and undo/redo behavior.
- Treat a null price as unknown, never as zero. Check `ArmyResult.Complete` and `ArmyResult.Validated`; `Total` alone proves nothing.
- When changing a rule, update both its selection guard and the whole-army validation path.
- Leave unsupported source conditions unresolved with a warning. Never guess rules, prices, URLs or coverage.
- Reuse the shared helpers `RosterOrder.ByNameThenSize`, `UnitSearch.Matches`, `EnhancementPresentation`, `OfficialNotices`, `ReviewGroups` and `DatasheetCredit` in both frontends.
- Bump the matching contract in `src/GrimList.Application/LibraryRecoveryVersion.cs` when interpretation of stored data changes, and add new recovery resources to the `Stamp` that uses them.
- Add schema changes as additive startup migrations in `ArmyStore`; keep older snapshot formats readable.
- Add C# tests as a `*Checks.cs` class registered in `tests/GrimList.Tests/Program.cs`.
- Report results exactly: say what ran, what did not, and never present fixture tests as proof of a live download.
- Keep communication practical and concise, carry authorized work through verification, and stop when asked.

Full version with reasons: [docs/conventions.md](docs/conventions.md).

## 6. Key Constraints / Gotchas

**User data**

- `.local` is the live data directory for source launches, not scratch space. Never delete it wholesale. Preserve `grimlist.db` and its WAL/SHM/journal files, `sources`, `reference-sources`, `battles` and `battle-exchanges`.
- Use a disposable `--data-dir` for tests, fixtures and smoke checks. Never seed a user's library, uninstall their app or clear phone storage to test an update.
- Opening a library with `ArmyStore`, including from "inspect" CLI commands, can create or migrate its schema. Copy the closed database first if it must stay untouched.
- Several `tools/GrimList.Data` commands apply immediately with no preview. Check [docs/interfaces.md](docs/interfaces.md) before running one.

**Privacy and network**

- Battle exchange may share only player name, faction and disposition, plus internal IDs and a fingerprint. Never add rosters, points, loadouts, detachments or secondary choices.
- Never send saved armies to Yellowscribe from automated tests; use local HTTP fixtures.
- Do not refresh rules or points as a side effect of a UI or packaging change.
- Check online sources only when the user presses a button. Never add a check at startup or in the background.
- Never publish, embed or release anything with 40kdc-data unit data until its licence is confirmed and the user agrees. See [open data risks](docs/data-and-storage.md#open-data-risks).

**Releases**

- The version lives in two places: `Directory.Build.props` and `src/GrimList.Mobile/GrimList.Mobile.csproj`, which also holds `ApplicationVersion`. Raise all of them for each community release; never ship changed binaries under a used version.
- Keep `com.grimlist.mobile`, its signing certificate and the MSI upgrade identity stable, or in-place updates break. Never distribute the `standalonetest` or `perftest` builds.
- Run Release builds one at a time; they share intermediates. Build in this tree, without per-task source copies.
- The publish scripts delete older versions of the same package type after verification. Failed builds must keep the previous package.
- A push to `main` that changes `sync/` publishes that data to users. Change it only with `scripts/update_sync_data.py`, in its own commit, when the user asks. See [docs/deployment.md](docs/deployment.md#publish-data-for-sync-data).
- Packaging is not permission to upload, publish or message testers.
- Never package a user or developer database as the starting library.

**Tests and tooling**

- `tests/fixtures` files are immutable and SHA-pinned. Do not update them to make a test pass. `samples/` is required by the full suite.
- Do not run `scripts/Acquire-ReferenceSources.ps1` casually: by default it downloads pages and uses the pinned fixture store as its cache.
- Full test runs need `pdftotext` (on `PATH`, or set `GRIMLIST_PDFTOTEXT`).
- `--*-only` test flags are early exits: checks placed earlier in `Program.cs` still run.
- Release desktop builds exclude smoke checks unless `IncludeSmokeChecks=true`.
- On Android, attach round-swipe gestures only to the fixed heading, never to the scrolling content.
- If policy blocks a cleanup or deletion, report it. Do not retry it another way.
- Many `docs/**/*.txt` and release notes are dated evidence, not current behavior. Trust the code.
- `GrimList.DataLibrary/` is a separate, git-ignored project with its own `AGENTS.md`. Follow that file when working there.

## 7. Documentation Index

- `docs/architecture.md`: read before changing how components interact, startup, recovery, caching or calculation flow.
- `docs/codebase-structure.md`: read when you need to find where something lives.
- `docs/data-model.md`: read before changing records, tables, snapshot formats or files on disk.
- `docs/data-and-storage.md`: read before changing Sync data, the data package, imports, merging, provenance, pricing repair or backups. It also holds the open data risks.
- `docs/interfaces.md`: read before changing or calling a platform contract, CLI command, app flag, file format or deep link.
- `docs/testing.md`: read before running or adding tests.
- `docs/development.md`: read for setup, environment variables, local workflows and debugging.
- `docs/deployment.md`: read before packaging, versioning or verifying a release.
- `docs/conventions.md`: read before a non-trivial change; it holds feature-specific rules and reasons.
- `docs/glossary.md`: read when a game or project term is unclear.
- `docs/android-architecture.md`: read for the Android layer's design and history.
- `docs/reference-acquisition.md`: read before using the reference pipeline.
- `docs/rules-packs.md`: read before changing rules packs or overrides.
- `docs/conditional-rule-evaluation.md` and `docs/effective-datasheets.md`: read before changing conditional rules or derived stats.
- `docs/battle-tracker.txt` and `docs/battle-exchange.txt`: read before changing battle features.
- `docs/user-guide.md`: read when a change alters what users see or do.

## 8. Maintenance Protocol

When you make a change that affects build/run/test commands, architecture, the data model, public interfaces, conventions, or dependencies, you MUST update AGENTS.md and the relevant docs/ file in the same change. Keep AGENTS.md lean; put detail in docs/. If a doc no longer matches the code, fix the doc.
