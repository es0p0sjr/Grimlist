# Data model

The records, tables and files GrimList stores. For how data gets in, merges and is backed up, see [data-and-storage.md](data-and-storage.md). For the code that uses it, see [architecture.md](architecture.md).

There are two separate version numbers:

| Version | Where | Current |
| --- | --- | --- |
| Dataset schema | `Dataset.SchemaVersion`, inside library JSON | 1 to 4 accepted |
| Database schema | `ArmyStore.SchemaVersion`, written to `PRAGMA user_version` | 3 |

## Domain records

Most are C# records in [`Models.cs`](../src/GrimList.Core/Models.cs). Build changes with `with` and new lists; the nested lists are mutable types, so do not edit published ones.

### Library

```mermaid
flowchart TD
    Dataset --> SourceInfo
    Dataset --> UnitDefinition
    Dataset --> DetachmentDefinition
    Dataset --> ReferenceCard
    Dataset --> RulesPack
    UnitDefinition --> PointOption
    UnitDefinition --> UnitProfile
    UnitProfile --> WeaponProfile
    UnitProfile --> ModelProfile
    UnitProfile --> LoadoutDefinition
```

| Record | Holds |
| --- | --- |
| `Dataset` | One game library: source, units, detachments, reference cards, coverage, faction contexts, rules packs, detachment sources. |
| `SourceInfo` | Provenance: name, version, date, URL, import time, edition, content hash. |
| `UnitDefinition` | A unit: identity, aliases, price tiers, allied prices, equipment and model costs, profile, separate `PointsSource` and `ProfileSource`. |
| `PointOption` | A model count, a price, and the first copy it applies to (`FromCopy`). |
| `UnitProfile` | Stats, weapons, models, abilities, keywords, loadout and attachment rules, warnings. |
| `DetachmentDefinition` | Detachment cost, dispositions, tags, nominations and group limits. |
| `ReferenceCard` | A rule, stratagem or enhancement, with text, cost, provenance and eligibility. |
| `ReferenceDetails` | Canonical card identity, scope and status, in `ReferenceModel.cs`. |
| `RulesPack` | A versioned rule override, in `RulesPacks.cs`. See [rules-packs.md](rules-packs.md). |

### Rosters

| Record | Holds |
| --- | --- |
| `ArmyList` | A saved army: ID, name, faction, points limit, entries, detachments, disposition, warlord entry ID, muster selections. |
| `ArmyEntry` | One selected unit: ID, unit key, model count, notes, loadout, attachment target, enhancement, choices. |
| `UnitLoadout` | The equipment selected per model and per unit. |
| `EnhancementSelection`, `RosterChoice`, `MusterSelection` | References to selected rules, by name or ID. |
| `PricedEntry`, `ArmyResult` | Calculated results. Never persisted as truth. |

Attachments and the warlord refer to **entry** IDs, not unit IDs. Prices and rules are looked up in the active library, so applying an update can change a saved army's total.

### Invariants

`Dataset.Validate` throws `InvalidDataException` when these fail:

- A source has a name and version; its date is `yyyy-MM-dd` or blank.
- Unit keys are unique, and no normalized name or alias points at two units.
- Every priced size has a base price with `FromCopy: 1`; size and copy tiers do not repeat.
- Points and costs are not negative; model counts and copy limits are positive.
- A reference-only package has no units.
- Rules packs need dataset schema 3 or later and must match the library edition.
- `ReferenceDetails.Scope` is `Global`, `Faction` or `Detachment`; `Status` is `Active`, `Stale`, `Obsolete`, `Removed` or `Unresolved`.
- A scoped faction view (`IsScoped`) can never replace the full library.

Prices are nullable. Null means **unknown**, never zero. `ArmyResult.Total` sums only known prices, `Complete` means every entry has a price, and `Validated` means complete with no issues.

### Identity

- `UnitDefinition.Key` is `Id` when set, otherwise the normalized faction and name.
- `Dataset.FindUnit` resolves current keys, name keys and aliases.
- A real rename needs a stable ID or an alias; there is no fuzzy matching.

## Database

One SQLite file, `grimlist.db`, in the data directory. [`ArmyStore`](../src/GrimList.Persistence/ArmyStore.cs) owns the schema for both platforms.

### Roster tables

| Table | Columns |
| --- | --- |
| `armies` | `id`, `name`, `faction`, `points_limit`, `game`, `updated`, `detachment`, `selected_detachments`, `disposition`, `warlord_entry_id`, `muster_selections` |
| `entries` | `id`, `army_id` (cascade delete), `unit_key`, `name`, `models`, `position`, `notes`, `loadout`, `attached_to_id`, `enhancement`, `roster_choices` |

`loadout`, `enhancement`, `roster_choices`, `muster_selections` and `selected_detachments` hold serialized values in text columns.

### Library tables

| Table | Purpose |
| --- | --- |
| `sources` | One row per applied import. |
| `units`, `points`, `detachments` | Basic rows per source. Not a full description of modern prices or rules. |
| `dataset_snapshots` | The full library per source: a `GLCM1` pointer, or an older format. |
| `catalogue_objects`, `catalogue_chunks` | Content-addressed pages for the current format. |
| `dataset_chunks` | Chunks for the older `GLDS1` format. Read only. |
| `source_details` | Legacy profile and reference JSON. Read only. |

### State tables

| Table | Purpose |
| --- | --- |
| `settings` | `active_source`, `editor_context`, `installed_data_release`, `installed_data_sha256`, `packaged_library_revision`. |
| `library_state` | One row with a random revision. Triggers replace it whenever library content or `active_source` changes; roster writes do not. |
| `library_checks` | Records which recovery checks passed for a revision. |

### Snapshot formats

| Format | Status | Layout |
| --- | --- | --- |
| `GLCM1:<hash>` | Written now | A manifest plus immutable gzip pages in `catalogue_objects`, split into 48 KiB binary chunks. |
| `GLDS1:` | Read only | One gzip-compressed library in base64 text chunks. |
| Raw JSON | Read only | A full library in `dataset_snapshots.content`. |

[`CatalogueStorage`](../src/GrimList.Persistence/CatalogueStorage.cs) groups units and cards into up to 256 hash buckets each. An unchanged page is reused by later snapshots, so an update stores only changed pages. Provenance and ordering live in the manifest. Every read checks lengths, chunk counts and SHA-256 hashes, with a 128,000,000-byte limit per object. Corrupt data fails; it never falls back to partial tables.

### Migrations

There is no migration framework. At startup `ArmyStore` runs `CREATE ... IF NOT EXISTS`, then checks `PRAGMA table_info` and adds missing columns. To change the schema:

1. Add the column or table the same way, with a safe default.
2. Keep every older format readable, and never rewrite history at startup.
3. Raise `ArmyStore.SchemaVersion` when older app versions could not read the result.
4. Test opening an older database and the save/reopen path.
5. Check both SQLite adapters, since Windows and Android share this SQL.

## Files in the data directory

| Path | Contents | Rebuildable |
| --- | --- | --- |
| `grimlist.db` and WAL/SHM/journal files | Armies and library history | No |
| `battles/<id>.json` | One file per battle, `BattleRecord` schema 5 (reads 1 to 5) | No |
| `battle-exchanges/<id>.json` | Pending and completed exchanges, including a local army snapshot | No |
| `sources/` | Downloaded originals and parsed results | Only by downloading again |
| `backups/` | JSON written by repair commands | No |
| `derived-cache/` | Faction, summary and recovery caches | Yes |
| `releases/` | Reserved by `IPlatformPaths.ReleasesDirectory`; no code in `src` uses it | n/a |
| `.bootstrap.lock` | Startup lock file; harmless when left behind | Yes |

`reference-sources/` appears in the `.local` directory of this checkout. It is the reference pipeline's default cache, not app data, but it holds acquired pages and must be preserved.

## Battle records

- `BattleRecord` holds a snapshot of the army and rules, exactly two `BattlePlayer`s and five rounds each. The saved army is never changed.
- `BattleStore` writes to a temporary file and then renames it. IDs must be 32-digit GUIDs.
- `BattleExchangePacket` version 3 carries only name, faction and disposition per player, plus IDs, a code and a hash. Versions 1 and 2 can be read but not sent. See [battle-exchange.txt](battle-exchange.txt).

## Bundled resources

Embedded in the Application assembly from `src/GrimList.Application/Resources`:

| Resource | Purpose |
| --- | --- |
| `packaged/` | The catalogue both apps install at startup, once per `InstallRevision`. Currently `grimlist-11e-2026.12.25.1`, revision 1. |
| `included/` | `grimlist-11e-data-2026.12.09.4`. No caller found in `src`; the bootstrap validator and tests check it. |
| `bootstrap/` | `grimlist-11e-2026.10.16.2`, used by `LibraryBootstrap.Open`. |
| `updates/mfm-points.json` | Offline fallback for **Update data**. |
| `updates/wahapedia-stratagems-2026-12-25.zip` | **Use included stratagems**. |
| `updates/custodes-preview.json.gz` | Input for `CustodesLibraryUpgrade`. |
| Recovery files | Source-pinned evidence for repairing older libraries. |

Mission decks from `data/missions/11e` are embedded in the same assembly. Core embeds its own stratagem and detachment resources.

A manifest in each catalogue folder records its release ID, schema versions, size, SHA-256 and content counts. Generate these files with the documented scripts; do not edit them by hand. See [deployment.md](deployment.md#packaged-catalogue).
