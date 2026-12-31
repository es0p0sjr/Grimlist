# GrimList data and storage

GrimList keeps a shared active library and separate saved armies. The library supplies unit definitions, prices and rules; armies store selections that refer to those definitions. Applying a library update can therefore change an existing army's calculated total without changing the units the user selected.

This guide explains the implemented formats, import path and persistence behavior. See [Data model](data-model.md) for records, tables and files, [Using GrimList](user-guide.md) for the interface and [How GrimList works](architecture.md) for calculations and rules.

## Included offline source

**Sync data** checks the 11th-edition [GrimList data package](#grimlist-data-package). The older points package (format 1) stays available on Windows under **Manage data → Advanced**. For it, the app reads one bounded, versioned asset from the project's `data-points` GitHub release. When the source is unavailable, the review identifies the included points revision. The independent compiler verifies the 30 captured MFM pairs, matches catalogue identities, and reports unresolved rows before the package is built. Application review matches the installed permanent unit IDs, faction and size tiers, then shows exact copy-tier prices and saved-army impact before Apply.

The points package covers native unit prices. The publisher leaves ambiguous identities, changed compositions, allied prices, paid equipment, enhancement costs, detachment costs, and rules for their existing review paths. The original catalogue header and per-unit profile sources stay in the installed library. The packaged full library remains available in **Manage data → Advanced** through `PackagedLibraryRelease`, with its integrity checks and provenance.

The initial source build includes `grimlist-mfm-11e-2026.12.09.1`, built from the 30 recorded MFM v1.7 pairs. Its 709,653-byte asset contains 1,541 matched unit schedules and flags 224 unresolved items. Windows and Android Debug builds, the 28 data-tool tests, and the shared download, fallback, and SQLite preview/apply checks passed. The online asset is pending publication.

The independent `GrimList.DataLibrary` project maintains editable per-record JSON and separate pricing. To publish a catalogue with the installers, export the accepted active catalogue with `GrimList.Data export-library`, then run `python scripts/Build-IncludedLibrary.py <library.json> --release <release-id> --install-revision <next-integer> --output src/GrimList.Application/Resources/packaged`. Increment the installation revision for each catalogue replacement. The publishers validate the package before building.

Windows and Android activate the packaged catalogue once per installation revision, including when upgrading an existing database. A SQLite transaction commits the new active snapshot and packaged revision together. Previous snapshots, army records, battle files and editor context are retained. The same catalogue remains available for reviewed import in Manage data. Online or local updates made later stay active across restarts of the same packaged revision.

Historical: Windows 0.2.39 to 0.2.41 performed a user-approved Custodes replacement on opening a known legacy October 2/7 catalogue. Since the packaged catalogue took over at startup, no code in `src` calls `CustodesLibraryUpgrade.Restore`; the class remains for tests and bundled-data validation. The rest of this paragraph describes that migration. `CustodesLibraryUpgrade` installs the accepted preview's 39 units, 13 detachments, 120 reference records, coverage, faction context and closed detachment scope as one shared workflow transaction. The exact neutral snapshot is hash-pinned; original source dates, unknown prices and removed-card records remain. Five retired detachments cannot return through startup supplements. Other factions and saved choices remain; renamed unit labels follow the new datasheets, and retired saved detachments require review. The previous authoritative library snapshot remains in SQLite history. Existing closed scopes, newer/custom profiles, other editions and rules-pack overrides skip this migration. Android does not invoke it.

## GrimList data package

Format 2 adds official detachment and enhancement costs to the unit prices. See [Interfaces](interfaces.md#grimlist-data-package) for the file, its address and limits. It also carries the [official errata checklist](#official-errata-checklist) and can carry [approved errata](#official-errata). The app includes `grimlist-data-11e-2026.12.31.5`, built from the official pages (MFM v1.7) downloaded on 2026-12-29. It holds 1,651 unit schedules, 539 detachments, 1,491 enhancements, 870 checklist entries, 651 approved errata and 192 delisted enhancements, and no datasheets. It is the first file in the [`sync/`](../sync/README.md) folder, which **Sync data** reads from GitHub.

`DataPackageUpdate.Compose` changes a working copy in this order:

1. [Datasheets](#datasheets-from-a-units-package), through `DatasheetUpdate.Apply`, only when the package has them. New units are added.
2. Unit prices, through `PointsUpdate.Compose`.
3. Detachment and enhancement costs, through `OfficialCosts.Apply`. Missing detachments are added.
4. If a detachment changed, the same normalization as saving, so the review shows what is stored.

`LibrarySync` then reads the [published Wahapedia export](interfaces.md#stratagem-file) against that copy. An added detachment therefore gets its Stratagems in the same review, also when the export revision is already installed. `DataPackageUpdate.ComposeErrata` then writes the [official errata](#official-errata), and `ComposeChecklist` runs last, because it compares the finished text. A local package file changes datasheets, costs, errata and the checklist only; the next Sync data adds the export's Stratagems.

- Only visible changes count: datasheets, prices, costs, dispositions, added detachments, errata and checklist entries. A new source for an equal value is stored with the next real change, but never causes a review by itself.
- A package older than the installed data revision changes nothing. The revision of the installed errata counts too.
- Rows that do not fit, and the package's own `Review` rows, are listed as needing a check. The installed values stay.

## Datasheets from a units package

A units package is a data package with a `Datasheets` section from 40kdc-data. It is a separate local file: it must not be published or included in the app until its licence is confirmed. The included package has no such section.

`DatasheetUpdate.Apply(Dataset current, DatasheetSection section, out List<ReviewCostIssue> issues)` in Core returns a changed copy:

- **Replaced on a matched unit:** the characteristics, weapon profiles and keywords that the row names. Weapons are matched by `SourceId`, models by name.
- **Kept:** unit ID, aliases, equipment options, attachment and conditional rules, ability texts, equipment and model costs, copy limits, and every weapon, model or characteristic that the row does not name. An empty characteristic or `-` means unknown and keeps the installed value.
- **Origin:** `StatsSource` names the package source and version; its `ContentHash` is the source commit. `ProfileSource` never changes, because recovery identifies a datasheet by it.
- **Refused and listed:** a row whose ID, faction or name does not fit, a weapon or model without one installed match, and a 40kdc-data version older than the installed one. A datasheet from Warhammer Community or a rules pack also stays.
- **New units** get the package ID, and 40kdc-data as `ProfileSource` and `StatsSource`. A missing price stays unknown. They have no equipment options, so a profile warning keeps an army that uses one from being validated.
- **Ability names** are used only for new units. `AbilityProfile.DisplayText` gives `Wording unavailable` while the text is empty. This is never a roster issue.
- **Credit:** `DatasheetCredit` decides from `StatsSource` whether Manage data and the reviews show "Powered by 40kdc-data" with its link.

A later import of datasheets replaces the values and clears `StatsSource`; the next sync offers the package values again. A points-only import keeps them. A new packaged catalogue also replaces them, but `DatasheetUpdate.KeepAdded` keeps units that a package added, so roster entries stay resolved.

## Open data risks

Both items were open on 2026-12-29. Neither is solved by the code.

| Item | Situation | Rule until it is resolved |
| --- | --- | --- |
| 40kdc-data licence | The licence does not name `data/core`, where the unit data is. The project owner contacts the maintainer. | Build and test units packages locally only. Do not publish, embed or release anything with this unit data until the maintainer confirms the licence **and** the owner agrees. |
| Included rules text | The app includes rules text: the packaged catalogue, the bundled references and the December 25 Wahapedia export. **Refresh Wahapedia stratagems** downloads Stratagem wording from Wahapedia, and **Sync data** downloads a copy of that export from the public `sync/` folder on GitHub. | The owner decided to keep this unchanged and to record the risk. The Sync data work left the included text unchanged. On 2026-12-31 the owner decided to publish the Stratagem export in `sync/`; official errata wording is still read only from the official pages. The GrimList data package holds no rules text. |

## MFM unit points

For 11th edition, unit prices arrive through **Sync data** and the GrimList data package. The former BSData and MFM mirror downloads were removed with their upstream repositories. The direct official HTML/PDF download remains for 10th edition only, as **Official points (10th edition)** under **Advanced**. `MfmMirrorParser` still reads mirror YAML files for fixtures and audits.

MFM unit-size prices are matched by faction and normalized unit name, with matching model sizes. Copy tiers (such as the third unit costing more) are retained. Space Marine chapters without a separate MFM page use the Space Marines page. Unsupported composition prices, add-ons, ambiguous matches and missing units retain catalogue prices and produce review warnings. MFM-only updates do not clear units absent from the snapshot.

`PointsSource` records the MFM version, per-faction observation date, archive hash and pinned source URL independently of `ProfileSource`. Compatible MFM prices survive subsequent BSData imports and JSON/database round trips. Older MFM observation dates do not overwrite newer saved MFM prices. A changed catalogue composition invalidates incompatible saved prices with a warning. Manual non-BSData points imports remain available for deliberate corrections.

This overlay changes base unit prices only. The data package brings [detachment and enhancement costs](#official-detachment-and-enhancement-costs) separately. Equipment costs, allied prices, composition formulae and reference rules retain their existing import paths. Cancellation does not apply anything. The review displays source observation dates rather than claiming the prices are current.

Earlier versions cached MFM mirror archives in `sources/mfm-11-<commit>`; those folders are kept but no longer written. Windows and Android use the same matching and precedence code. Applying still requires the normal in-app review.

## Official detachment and enhancement costs

`OfficialCosts` in Core stores official costs beside the catalogue record. `CostSource` names the official source of a detachment's cost and dispositions, or of an enhancement's cost. It is omitted when unset, so older libraries keep their format. `Source` never changes, because retirement and recovery rules identify a record by it.

`OfficialCosts.Apply` matches rows by ID and faction, and also checks the name. A local import, or the other platform, can give an enhancement another ID. If the ID is not installed, the row is matched by exact faction, detachment and name, ignoring only case, spaces and punctuation as unit matching does, and only when one row and one card have that name. A row that does not fit is reported and the installed value stays. It can add a missing detachment, but not a retired one, and never adds an enhancement. A changed cost also updates the "Available from:" text of the Dispositions cards and the card's content hash. `Details.Id` stays the same. Verified Stratagems of the detachment stay verified.

`OfficialCosts.Preserve` runs wherever definitions or cards are replaced: every merge, the bundled detachment supplement, the Custodes upgrade and activation of a new packaged catalogue. Precedence:

1. A newer official date wins. An older official cost never replaces a newer one.
2. An official cost beats a BSData catalogue cost, whatever the catalogue date.
3. A file with a newer official source replaces the stored cost and becomes its `CostSource`.
4. A deliberate import from another, non-BSData source replaces it, as for unit points. The cost is then no longer marked official.
5. An empty cost means unknown and never replaces a known one.

The review reports how many stored costs were kept. Restoring an earlier library version replaces everything, including these costs and the official errata.

## Official errata

The optional package section `Corrections` is `{"Format": 1, "Errata": [...]}`. It lists every approved erratum in the order of application, with exact changes and no rules text. Unknown fields inside it are refused. The records are in [Data model](data-model.md).

Last wins: datasheets, unit prices and costs, Wahapedia Stratagems, official errata. `LibrarySync` and the import of a local package file both do this:

1. `OfficialErrata.Remove` takes the installed errata out of the working copy, so every source is compared with its own earlier values.
2. The other sources change the copy.
3. `DataPackageUpdate.ComposeErrata` writes the errata again: those of the package if it is newer, otherwise the installed ones.

- An erratum that is missing in a newer section is withdrawn, and the original value returns. A package without the section keeps the installed errata, and so does a failed or offline check.
- If one part of an erratum does not fit, none of it is applied. It is listed as needing a check, with the reason.
- A unit that changes from Leader to Support still joins the same units. If the source has that list only in the removed Leader text, the list stays as a Support text.
- New source text under an applied erratum does not replace it. The review reports the difference once.
- The prices of units and detachments, IDs and sources never change. Only the shown name of a rule or card can change.
- `SetCost` changes the CP cost of a Stratagem and refuses every other card. If the installed cost is neither the old nor the new one, the erratum does not fit.
- `ReplaceEnhancement` adds the new enhancement with its official ID, price and kind, and marks the old one with `ReplacedBy`. The old one stays readable but cannot be chosen. A saved army with it is never changed: it gets a warning and is not validated until the user removes the choice. If the source has the new enhancement already, no second one is added.
- The package section `DelistedEnhancements` lists every old enhancement that the official pages no longer have and the user agreed to block. `OfficialCosts.Apply` marks them with `DelistedBy`, and clears the mark of one that is not on the list any more. A package without the section changes no mark. A catalogue import and a new packaged catalogue keep the marks.
- `src/GrimList.Core/Resources/bundled-entries-11.json` holds entries that the unit library lacks, each approved by the user: official name, price and kind, with the text of the Wahapedia export. `BundledEntries` adds them wherever references are normalized, so also when a library opens. An entry of another source with the same name wins, also a removed one. Do not add an entry that an erratum already gives under a new name.
- `AddKeyword` with `Model` adds a keyword to one model. It is shown, and no rule reads it.
- An ability that a unit has only with one detachment or choice is stored in `DatasheetSemantics.Abilities`. An erratum can change its text, but not when GrimList calculates its effect.
- App versions before these operations refuse a package that uses them. Release the app first, then publish such a package.
- A named part of a rule can be replaced, added or removed. A replaced or removed part must occur exactly once. An added part goes to the end, separated like the installed parts, and only once; if a part with its name has other words, the erratum does not fit.
- An army rule is a card and the same text on many units. The package has one instruction for each copy, and the review shows all copies as one line, for example `Battle Focus (87 copies): part Star Engines added (official erratum of 2026-12-09)`.
- Each changed unit is stored with its recovered evidence, as for datasheets. Other units stay as they were.
- The review compares finished libraries. `Official errata` counts each new, changed or withdrawn erratum once and shows the old and new value, for example `Autarch: OC 1 → 2 (official erratum of 2026-12-09)`. Copies of one rule are one line. The same change is not listed under `Datasheets`. A new package revision alone is no change.

### Official wording

The package names official text by hashes, or by at most 7 words. `OfficialErrata.WordingNeeded` lists the pages whose text is still missing, and `LibrarySync` reads only those, after the button is pressed. The source **Official rules pages** has its own status line when the library has errata.

- Text is accepted only from the right entry of the right page, and only if exactly one run of words has the stored hash. New wording and names must also have the same characters. Accepted text stays in `ErrataLayer.Texts`, so the next sync needs no page.
- If the page is missing, changed or offline, the erratum has the state `WaitingForWording`: the installed rule stays, the review says so, and the next Sync data tries again. Other errata continue. Values in the same erratum wait too.
- Installed text with the same words and signed numbers is `AlreadyCorrect` and needs no download. Bullets, quotes, capitals and other punctuation do not count, as in the Data Library, so the installed text stays as it is.
- If the source text is no longer the reviewed one, `SetText` still applies and the review says that the source text has changed. `EditText` applies only if its text occurs exactly once.
- A local package file reads no page. Its wording waits for the next Sync data.
- A renamed enhancement keeps its ID, cost and detachment. Saved armies keep the source's name (`ReferenceCard.StoredName`), so the selection works before, after and without the erratum. A new name that another enhancement of the detachment has, or that would change its kind, does not fit; the reason starts with `name-change`.
- Official wording is never written to a status, a log or the package.

Every other path follows the same rule: it sees the library without the errata, and they are written again afterwards. `OfficialErrata.Keep` and `Reapply` do this.

| Path | What happens to the errata |
| --- | --- |
| Import (`DatasetMerge.Prepare`), price repair, Custodes upgrade | The installed errata stay and are checked against the new data. The result can be `Applied` with a note about new source text, or `DoesNotFit`. |
| A file that has its own errata | They are taken out. The installed errata stay. A library without errata takes those of the file, but not through a points import. |
| Reference and enhancement repair at start | The repair is stored with the errata. A card that it adds can bring an erratum into force that did not fit before. |
| New packaged catalogue | The installed errata are written into it. A damaged library is still replaced, without them. |
| Restore of an earlier version | Exactly the errata of that version, or none. Nothing is merged. |
| Export | The complete library with its errata and originals. |

## Official errata checklist

`Dataset.OfficialChanges` lists every official erratum and FAQ with its date, its installed target and, where possible, a one-way fingerprint of the new wording. It holds no rules text and changes none.

`OfficialChanges.Status` works the status out from the installed text and the installed [official errata](#official-errata) each time. It is never stored, so newer Stratagem wording clears a warning by itself.

| Status | When |
| --- | --- |
| `Updated` | The erratum with the same official ID and page is `Applied` or `AlreadyCorrect`, or the installed text provably has the official wording. No warning. |
| `WordingUnavailable` | Everything that cannot be proved: other text, no fingerprint, or a target that is no longer installed. |
| `Information` | An FAQ, or a change of background text only (the official heading ends with `Lore`, `Lore Replacement` or `Lore Section Replacement`). No warning, also when it has no target. |
| `Unmatched` | The erratum names no single installed object. |

- A `Words` fingerprint matches when any run of that many words in the target has the same hash. `Exact` compares one whole value, such as a CP cost. `TextFingerprint` follows the same rules as the Data Library; both use the vectors in `tests/fixtures/data-package`.
- Warnings err on the side of staying. An older erratum that a newer one replaced can keep its warning.
- A newer data package replaces the whole list. A package without a checklist and every other import keep it. A library without one takes the list of an imported full export. Restoring an earlier version restores the list of that version.
- A faction view holds only the entries of its factions. The list is not an input to prices, eligibility or roster results.
- Created card IDs differ between Windows and Android, because they hash JSON with the platform's newline. The checklist is built with Windows IDs, so `OfficialChanges` accepts both forms through `ReferenceModel.PlatformIds`.
- The review counts added, changed and removed entries as `Official changes`, and lists `WordingUnavailable` and `Unmatched` entries as needing a check.
- Both apps show the notices of `OfficialNotices` next to the rule: `Updated` gives `Official erratum of <date> applied.`, `WordingUnavailable` gives `This rule changed officially on <date>. The official rule applies; the text here may be out of date.`, and an FAQ gives its own line. Background text and `Unmatched` give none. Unit and detachment notices start with the name in `Field`.
- The checklist has one entry for each erratum, for the faction of its page. Every other target of an installed erratum, such as a copy in another faction, gets its notice from the errata layer through `OfficialChanges.Corrections`, by the state of the erratum. Each erratum is shown once on an object.

## Data directory

| Path inside the data directory | Contents |
| --- | --- |
| `grimlist.db` | SQLite database containing armies, entries, source records and library snapshots. |
| `sources` | Originals and normalized data of the official 10th-edition points download, and archives saved by earlier versions. **Sync data** and **Download from URL** keep no copy here. |
| `sources/bsdata-<edition>-<commit>` | A BSData download saved by an earlier version: `repository.zip`, `source.json`, `dataset.json` and `warnings.json`. Pricing repair still reads it; nothing new is written. |
| `temp` | Working directory used during PDF text extraction. |
| `backups` | JSON backups and reports created by specific repair/maintenance operations. |
| `battles`, `battle-exchanges` | Saved battles and exchanges, one JSON file each. Not in the database, so back them up too. |
| `derived-cache` | Rebuildable faction, summary and recovery caches. |

The source launcher uses the project's `.local` directory. The executable defaults to `%LOCALAPPDATA%\GrimList`; `--data-dir` overrides it. Each directory has an independent active library and saved armies. Use separate directories for different game editions or experiments.

There is no ordinary application settings file governing this layout. See [`App.xaml.cs`](../src/GrimList.Desktop/App.xaml.cs), [`Start-GrimList.ps1`](../Start-GrimList.ps1) and [`ArmyStore.cs`](../src/GrimList.Persistence/ArmyStore.cs). The mobile adapter supplies its app data directory through the same platform contract.

## Dataset format

The authoritative C# contracts are [`Models.cs`](../src/GrimList.Core/Models.cs) and the records in the feature modules. `DataJson` uses `System.Text.Json`, accepts case-insensitive property names, and writes indented JSON for exports. The dataset's `SchemaVersion` describes its structured rule data; the internal database storage version is separate.

This is a minimal synthetic dataset for understanding the format. Its units and prices are fictional:

```json
{
  "Game": "Warhammer 40,000",
  "Source": {
    "Name": "Synthetic documentation example",
    "Version": "1.0",
    "Date": "",
    "Url": "",
    "Edition": "11"
  },
  "Detachments": [
    { "Faction": "Example faction", "Name": "Example detachment" }
  ],
  "Units": [
    {
      "Faction": "Example faction",
      "Name": "Example squad",
      "MaxCopies": 3,
      "Options": [
        { "Models": 5, "Points": 80, "FromCopy": 1 },
        { "Models": 10, "Points": 150, "FromCopy": 1 },
        { "Models": 5, "Points": 95, "FromCopy": 3 }
      ]
    }
  ]
}
```

Every priced size needs a base option with `FromCopy: 1`. The copy threshold is the first copy receiving that price, not a maximum quantity. `MaxCopies` is an optional constraint independent of price tiers. This example has no character profile or warlord metadata, so importing it does not establish a fully valid army.

`Dataset.Validate` checks source names/versions, optional ISO dates, unique unit keys and price bands, valid model counts and supported structured metadata. Profiles-only imports use `Options: []` and a populated `Profile`. A unit's empty price list can also represent an unresolved import with a `PointsWarning`.

Reference-only packages set `ReferenceOnly: true`, supply `Units: []`, and include nonempty `ReferenceCards`. They require an existing unit library and a profiles/combined import mode. Each card identifies its faction, section, name, text, optional detachment/cost and optional source. Costs on reference cards become purchasable only where the relevant feature recognizes them.

For complete, round-trippable data, export an existing dataset and preserve its fields rather than recreating complex profile or loadout structures by hand.

## Identity and provenance

`UnitDefinition.Key` uses `Id` when populated and otherwise falls back to the normalized faction/name key. `DatasetMerge` assigns stable IDs to definitions without them and retains aliases. Matching uses explicit IDs and conservative normalized names/aliases; a semantic rename needs a stable ID or alias. BSData source-entry aliases help retain identity across inherited and overridden catalogue entries.

`ArmyEntry.UnitKey` resolves through `Dataset.FindUnit`, which recognizes current keys, name keys and aliases. Applying an import migrates recognized old roster keys and unit names transactionally, preserving entry IDs and selections.

A dataset-level `Source` describes its latest merged import. Individual units also have `PointsSource` and `ProfileSource`, because prices and datasheets may have come from different updates. Reference cards and detachment definitions can carry their own source. Use these per-item fields when explaining where a price or rule came from.

`Date` is a source/publication date or blank when unknown; `ImportedAt` is the local import timestamp. `Edition` is a string such as `"10"` or `"11"`. `ContentHash` identifies acquired content. Unknown editions produce warnings; known incompatible layers are rejected by merge checks. Keep editions in separate libraries even where metadata is incomplete.

## Import pipeline

The normal desktop workflow has five stages:

1. **Acquire.** Read a local file/pasted text or download a source. The source clients return a dataset, warnings and cache location.
2. **Parse.** Normalize source formats and extract the supported units, prices, profiles and reference metadata.
3. **Merge.** `DatasetMerge.Prepare` validates the incoming package, matches identities and updates the selected layers without writing the library.
4. **Preview.** `ImportWindow.Preview` compares prices, profiles and references and recalculates saved armies against the candidate library.
5. **Apply.** `ArmyStore.ApplyImportAtRevision` checks the preview's library revision and commits a new active library in one SQLite transaction. Repository implementations without revision support retain the full-snapshot comparison fallback.

Changing import fields invalidates the preview. If another operation changes the library between preview and apply, the transactional revision check rejects the stale update and requires a new preview. Saving armies or editing context does not invalidate the library revision.

### BSData

BSData is imported from local files; the upstream repositories were removed. [`BsDataClient`](../src/GrimList.Application/BsDataClient.cs) only finds and reads archives that earlier versions saved under `sources`, after checking the recorded SHA-256 hash. The `https://github.com/BSData/...` address stored with a local import is provenance, not a link that the app opens.

[`BsDataDocument`](../src/GrimList.Core/BsDataDocument.cs) reads archives and normalizes supported XML/JSON catalogue structures. The UI expects CAT sources for edition 10 and JSON catalogues for edition 11. `BsDataImporter.ImportAll` in [`BsDataArmies.cs`](../src/GrimList.Core/BsDataArmies.cs) discovers army catalogues and imports each with shared definitions available.

The importer resolves entry links, shared profiles/rules and native catalogue inheritance. Chapters can override inherited same-name entries. Linked allied definitions do not automatically become unrestricted native choices. Source variants are preserved with distinct labels where needed. Legends entries are excluded during import.

| Importer files | Extracted information |
| --- | --- |
| `BsDataProfiles`, `BsDataReferences` | Characteristics, weapons, abilities, keywords and army/detachment reference cards. |
| `BsDataPricing`, `BsDataModelPrices`, `BsDataContextPrices` | Size/copy prices, model pricing and native/allied/detachment contexts. |
| `BsDataLoadouts`, `BsDataModelConstraints` | Equipment groups, defaults, model roles and supported selection limits. |
| `BsDataAssociations`, `LeaderRules.Import` | Structural association constraints and compiled attachment semantics. |
| `BsDataMuster` | Supported detachment-dependent keyword conditions. |

Missing required dependencies can abort an import. Unsupported pricing can leave a retained profile with no price and a warning. These outcomes are distinct: a visible unit is not evidence that all of its catalogue logic was understood.

The older `BsDataImporter.Import` entry point specifically selects the Death Guard catalogue. The all-army desktop path uses `ImportAll`; new all-army integrations should follow that path.

### Official MFM and local text

[`OfficialMfmClient`](../src/GrimList.Application/OfficialMfmClient.cs) handles the optional official-source download route and accepts an injected PDF extractor. [`MfmImporter`](../src/GrimList.Core/MfmImporter.cs) extracts ordinary model-count points rows from text and supported extracted PDF layouts. The normal points parser excludes enhancement, wargear and detachment prices; it reports unsupported rows rather than inventing prices.

PDF extraction invokes an external `pdftotext` executable. Discovery checks `GRIMLIST_PDFTOTEXT`, known Git for Windows and dnGrep locations, then PATH. PDF generation for exports is a separate implementation and does not require that extractor. Scans need OCR before the text parser can use them.

[`MfmDetachmentImporter`](../src/GrimList.Core/MfmDetachmentImporter.cs) supports a separate detachment-table/reference-package maintenance workflow through the data tool. This is not the ordinary desktop points-text parser.

## Merge semantics

The selected import layer determines what changes on a matched unit:

| Layer | Main behavior |
| --- | --- |
| Points | Replaces incoming pricing information, retains existing profiles, and preserves existing category/availability metadata where the merge specifies it. |
| Profiles | Replaces supplied profiles and associated metadata, retains existing price information. |
| Combined | Updates supplied pricing and profiles together, while preserving identity and accumulated aliases. |

Units absent from a partial update remain. **Complete faction points** clears absent units' price options within included factions when the layer updates points. It does not delete those definitions or roster entries.

Detachment definitions and reference cards merge by normalized identity. Missing cards are not generally treated as deletions. For a BSData enhancement without readable bearer restrictions, merge can preserve an existing complete card and warn that it needs source review. Earlier source dates also produce warnings. These preservation rules are why the preview matters even when a download succeeds.

## SQLite persistence

[`ArmyStore`](../src/GrimList.Persistence/ArmyStore.cs) owns the shared schema and SQL behind an injected `ISqliteConnection`. The [Windows adapter](../src/GrimList.Platform.Windows/WindowsSqliteConnection.cs) calls `winsqlite3.dll`, enables foreign keys, sets a five-second busy timeout, binds SQL values and uses `BEGIN IMMEDIATE` transactions. The [Android adapter](../src/GrimList.Mobile/Platforms/Android/AndroidSqliteConnection.cs) implements the same contract using Android SQLite. Tables and columns are listed in [Data model](data-model.md#database).

`LoadDataset` reads the active snapshot and verifies its integrity before returning it. Database schema 3 stores each library as a `GLCM1` manifest over immutable, content-addressed gzip pages, split into 48 KiB binary chunks. Later snapshots reuse unchanged pages, so an update stores only what changed. No complete library string crosses Android's Java database bridge. New imports no longer write a duplicate profile/reference copy into `source_details`.

Schema 2 snapshots (`GLDS1`, one compressed library in base64 chunks), older raw JSON snapshots and legacy `source_details` remain readable in bounded slices. Existing library history and armies are retained; applying an update writes the new format atomically. Corrupt or incomplete snapshots fail rather than falling back to incomplete point tables. The full snapshot is important: the basic `points` table alone does not describe every modern contextual price or rule. Databases containing the new format require this version or newer; portable JSON exports retain their existing format.

On startup, `ArmyStore` creates missing tables and uses `PRAGMA table_info` plus additive `ALTER TABLE` statements to migrate older databases. There is no separate migration framework.

`Save` normalizes supported warlord/attachment state, upserts the army and replaces its entry rows within a transaction, preserving their list order. When supplied, editing context is saved in that same transaction. Deleting an army cascades to its entries. Entries deliberately retain their unit keys even when current data cannot resolve them, allowing validation to report a missing definition.

`ApplyImport` appends source rows and a complete dataset snapshot, updates recognized roster keys/names and the active-source pointer, and normalizes warlord selections. A warlord whose unit is missing from the new library keeps its mark. Previous library snapshots remain stored. Armies are not pinned to the source that was active when they were created.

## Pricing repair

[`PricingRepair`](../src/GrimList.Core/PricingRepair.cs) scans units with missing or unresolved pricing and compares them with a newly parsed source. The desktop can re-read a cached repository or accept a local ZIP. Cached reads verify the archive against the adjacent `source.json` hash.

Repair focuses on recoverable pricing instead of treating every incoming item as an ordinary full update. It reports recovered/unresolved entries and skips Crucible and battle-reference entries in its scan. Applying a repair checks that the library still matches the preview and saves the prior dataset, armies and report under `backups/before-pricing-repair-<timestamp>`.

Recovering a price does not prove complete army legality or complete catalogue support. Review unresolved rows and resulting army validation separately.

## Backups and recovery

A closed-app copy of `grimlist.db` is the complete routine backup of saved armies and library history. Battles are separate files: also copy `battles` and `battle-exchanges`. Preserve downloaded sources separately if you need offline re-import or diagnostics. Ordinary imports retain database snapshots but do not promise a separate backup file before every change.

**Export dataset** creates a portable active-library JSON file. It omits saved armies and previous snapshots. Repair-tool `dataset.json` and `armies.json` files are useful recovery evidence, but the desktop does not offer a general army-JSON restore command. Keep a database backup when you need a direct full restore.

To restore a database, close all instances using that directory, preserve the current file and put the backup at the same `grimlist.db` path. Restart using the intended `--data-dir`. This is separate from restoring an earlier library version, below.

### Restore an earlier library version

`LibraryWorkflow.PrepareRestoreAsync` reviews going back to a stored version. **Manage data → Restore previous version** uses it on both platforms. `ArmyStore.LibraryVersions` lists earlier versions, newest first, without the active one and without versions that have no `dataset_snapshots` row. Nothing deletes a stored version.

- A restore replaces the whole library; it does not merge. It uses the ordinary review and Apply, which stores the result as a new version, so a restore can be undone by restoring again.
- An unknown or damaged version, or one of another game or edition, is refused. An unknown edition does not match a known one. Apply refuses the review if the library changed after it was made.
- If only import times differ from the installed library, there is nothing to apply.
- Saved armies and entry IDs stay. Applying an import moves entries to the new library's unit keys, so an older version may know the same unit under another key. Restore adds the installed keys and names to the matching unit as aliases, except `bsdata:` aliases, which carry rule meaning. If two installed units match one stored unit, neither is linked.
- An entry whose unit is not in the older version is kept and reported as missing. If its unit exists there but may not be warlord, the warlord mark is cleared, as with any import.
- Startup recovery can also store one more version after any import, for example to fill a missing faction ID. The newest entry in the list is then almost equal to the active library, and the version before the import is the second one.
- Startup recovery treats a restored library like any other. It can add missing references and store that as one more version. A restored packaged catalogue also gets this check, because the packaged-catalogue exemption belongs to the revision that was installed.

## Network boundaries

The normal network operations are user-triggered data downloads and an explicit Yellowscribe upload. BSData is never downloaded, unless the user enters the URL of a supported file. The official 10th-edition points download uses its source-discovery client. **Send to Yellowscribe** sends generated roster XML to that external service. Local exports and ordinary roster editing do not require a server.

### Official updates pages

`OfficialUpdatesClient` reads the wording of official errata from `https://40k-rules.warhammer-community.com/en/<page>/updates`. Only `LibrarySync` calls it, for pages that approved errata still need, after the user presses **Sync data**. Never call it at startup or in the background.

- `<page>` has only lower-case letters and hyphens. Any other name fails without a request.
- No redirect is followed. A page can have at most 16 MiB and 120 seconds, and at most four pages are downloaded at a time.
- A request has the generic client name `GrimList/1.0` and nothing about the user or the library, except which public page is read.
- A failed page gives a message for that page and does not stop the others. Without a connection, the remaining pages are not tried after four connection failures and no answer. Cancel stops all of them.

`OfficialUpdatesPage` reads the entries from the page data inside the script tags and runs no script. It refuses a page that is damaged or has no updates, whose copies of the data differ, or whose entries differ from the visible text. The entries equal those of `mfm_errata.py` in the Data Library character for character, because text references count characters. Both read the same invented pages in `tests/fixtures/official-updates`; this does not prove a live download.

The code does not schedule unattended data refreshes. A network result becomes active only through the apply path in the desktop workflow. Console maintenance commands can apply immediately; check their behavior in [Development and testing](development.md).

Muster selections store the granting Detachment/rule, roster entry ID and optional model index. They never persist derived keywords into a unit profile. `ArmySession` normalizes orphaned selections, saves them with the roster transaction and includes them in undo/redo snapshots. Dataset Detachment definitions carry `Tags`, `CannotCombineWithTags` and optional structured `Nominations`; older libraries can compile supported explicit rule text on demand. BSData Enhancement entries retain an Upgrade flag derived from category metadata or their roster cap and shared Enhancement-cost modifiers.

## Refresh Wahapedia stratagems

**Sync data** includes this export, from the copy in `sync/` on GitHub. To load only the
Stratagems, directly from Wahapedia, open **Manage data → Advanced** on an 11th-edition catalogue
and select **Refresh Wahapedia stratagems**. Review the export timestamp, card changes and any
unmatched detachments, then apply. The updater checks `Last_update.csv`
before and after fetching the faction and stratagem tables so two different
revisions cannot be combined. Reimporting the installed revision has no
applicable changes.

**Download from URL** accepts the Wahapedia 11th-edition export page, its
folder or one of its three export CSV links. It also accepts direct HTTPS
links to BSData ZIP, CAT and GST files and GrimList or NewRecruit JSON.
For a GitHub repository, paste the direct archive or release asset link.
Downloads go into the ordinary import review before Apply.

**Use included stratagems** previews the December 25, 2026 Wahapedia export
shipped in 0.2.41. The review labels it as an offline export.

For offline use, select **Choose local source** with a ZIP containing
`Factions.csv`, `Stratagems.csv` and `Last_update.csv` from the same
11th-edition export. An existing GrimList rules-pack JSON also works through
that picker with **Datasheets only**. The app binds cards to installed
detachment IDs, keeps game-mode variants separate, and replaces the cards in
each matched scope. Missing scopes are listed for review. The operation
concerns stratagem references and does not update equipment prices.

These manual routes are strict: an ambiguous detachment, or an export that lost
a previously updated scope, stops the whole import.

`WahapediaStratagemExport.ReadForSync` is the separate reader for Sync data,
called by `LibrarySync`. It differs from the manual routes in these ways:

- If the installed export has cards for a detachment added later, it builds the
  next pack revision from the same export.
- An ambiguous or missing detachment keeps its installed cards, with the source
  of the export they came from, and is listed for review. Other detachments
  still update.
- An export older than the installed one, or a newer one with identical cards
  and scopes, counts as nothing to do. In the second case the installed pack
  keeps its earlier export date.
- A different file under the installed timestamp is still an error.

Source: [Wahapedia 11th-edition export](https://wahapedia.ru/wh40k11ed/the-rules/data-export/)
