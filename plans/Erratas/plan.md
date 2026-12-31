# Plan: official errata in GrimList

Kit folder: `plans/Erratas`. Written 2026-12-29 for app `HEAD` `c44731d` and Data Library `HEAD` `5c8ca24`, both on branch `sync-data-baseline` with uncommitted work. Paths are relative to the app repository root. "Data Library" means `GrimList.DataLibrary/`, a separate Python project with its own Git repository.

## 1. Request and scope

**Goal.** Games Workshop publishes errata at `https://40k-rules.warhammer-community.com/en/<faction>/updates`. GrimList lists them and shows a notice, but does not change the rules. The Data Library must read each erratum, find exactly what it changes, and write small typed instructions. The user reviews them. The app applies the approved ones during **Sync data**, through the existing single review and single **Apply**, on Windows and Android.

An erratum that cannot be read with certainty is never guessed. It stays listed with a reason, and the app keeps the old rule with a visible notice.

| ID | Requirement |
| --- | --- |
| REQ-01 | Every official erratum gets exactly one recorded result; the counts add up; reading is deterministic. |
| REQ-02 | An erratum becomes typed instructions, each with one target and its stored GrimList ID. |
| REQ-03 | The six example errata (table below) give the stated results. |
| REQ-04 | The user reviews a report per faction and approves with a command. Unapproved instructions never enter a release package. |
| REQ-05 | The data package carries the approved instructions, without rules text and without breaking installed apps. |
| REQ-06 | The app applies errata as a separate layer during Sync data, in one review and one Apply. |
| REQ-07 | A withdrawn erratum restores the original. A later import cannot silently undo an applied erratum. |
| REQ-08 | No old computed bonus stays active without a warning after its rule changes. |
| REQ-09 | New wording comes from the official page, and only when its fingerprint matches. |
| REQ-10 | Both platforms show the review, the notices and the official date of each changed rule. |
| REQ-11 | Points, DP, dispositions and enhancement costs do not change. Saved armies keep units and selections. |
| REQ-12 | Tests and documents in both repositories match the behavior. |
| REQ-13 | User data, preserved evidence, fixtures and Git history are protected. |

**The six examples (REQ-03)**

| Official heading | Required result |
| --- | --- |
| Autarch, Autarch Wayleaper, Path of Command Ability | On both units, replace the ability with "Tactical Leader (Once per battle round, per army)", including its name. |
| Battle Focus Army Rule, Agile Manoeuvres, Star Engines (v1.7) | Add this one named part to the installed Battle Focus rule, which does not have it. The v1.6 erratum "Agile Manoeuvres, Star Engines" is replaced by it and must not win. |
| Harbingers of Dread Army Rule, Dread Abilities (Chaos Knights) | Replace seven named parts: Deathly Terror, Despair, Doom, Darkness, Dismay, Delirium, Dominion. A separate v1.7 erratum changes the introduction. Both survive. |
| Knight Despoiler, Weapon Updates | Four melee profiles: installed A 4, 12, 4, 8 become 5, 15, 5, 10. All other values match the official table. |
| DEATH GUARD Army Rules (Strategic Commander) | Update the installed, shorter Strategic Commander rule. No duplicate. |
| DEATH GUARD - Daemon Prince of Nurgle, … Typhus – Faction Abilities | Seven units have Strategic Commander. None has it twice; Typhus already has it. |

**Non-goals.** No change to points, DP, dispositions or enhancement costs. No general rules-text interpreter. No AI model applies or approves. No automatic use of FAQs. No 10th edition. No 40kdc-data unit data. No check at startup or in the background. No publishing, uploading, release packaging or version increase. No repair of unrelated known failures.

## 2. Current-state findings

**Verified in the repository**

- `GrimList.DataLibrary/scripts/mfm_errata.py` reads the pages (`read_entries`, `parse_updates`, `read_updates`), matches headings (`Installed`, `split_heading`, `match_heading`) and writes the package's `Errata` rows (`compose_errata`). `match_heading` rejects a heading that names several units.
- `GrimList.DataLibrary/scripts/build_data_package.py` builds, validates, seals and writes the package. `validate` allows only the known sections. `refuse_rules_text` refuses any string that repeats 8 or more consecutive official words.
- `src/GrimList.Application/DataPackageRelease.cs` ignores unknown sections of format 2, but the content hash still covers them. A new optional section is therefore safe for installed apps.
- `src/GrimList.Application/LibrarySync.cs` `RunAsync` composes data, then Stratagems, then the checklist, and makes one preview with `LibraryReview.Create`.
- `Dataset` members that are not units or cards are stored whole in the snapshot manifest (`src/GrimList.Persistence/CatalogueStorage.cs`). A new optional member needs no SQLite change.
- `src/GrimList.Core/OfficialChanges.cs` works out the checklist status from the installed text; it is never stored.
- Units keep statistics in both `Profile.Characteristics` and `Profile.Models`; 460 units have no `Characteristics`: 454 have only `Models`, and 6 have neither.
- An army rule exists as one card and as an ability on each unit. All 86 units with Battle Focus (72 Aeldari, 14 Drukhari) hold the same text as the one card, which is in Aeldari. A changed army rule must change every copy.
- Other factions share units too: 120 source entries are in two or more non-Marine factions, for example Astra Militarum and Genestealer Cults (55). None mixes a Marine and a non-Marine faction. In 24 to 28 of them the abilities, weapons or keywords differ somewhere; statistics never differ. Army rule cards can have copies as well: Power from Pain is a card in Aeldari and in Drukhari.
- The checklist (`compose_errata`) writes one row per erratum, for the page's own faction. `OfficialChanges.ForObject` looks up faction and ID, so a copy in another faction, Marine or not, has no checklist row and no notice today.
- `Outrider Squad` exists in 12 Marine factions with 12 unit IDs. Only some chapters have their own official page.
- 2,205 units have `Profile.Semantics`. A `DatasheetModifier.Source` is a display name, not an ID. Effects compiled from rule text are recomputed at run time; stored modifiers are not.
- `refuse_rules_text` also refuses a name of 8 words that the page repeats. `Tactical Leader (Once per battle round, per army)` has 8 words, so such a name must be a text reference, never a literal.
- Installed Stratagems keep their rules in `Text` (`WHEN:`, `TARGET:`, `EFFECT:`, `RESTRICTIONS:`). `Details.Timing`, `Target`, `Effect` and `Restrictions` are empty on all 2,910.
- Recovery at startup finds data by exact installed values and by `ProfileSource` (`docs/effective-datasheets.md`). A changed unit no longer matches its recorded evidence.
- `python -B -m unittest discover -s tests` in the Data Library: 106 tests, OK (2026-12-29).

**From the earlier prototype (`artifacts/errata-analysis/`, git-ignored). A starting point, not a target; do not copy it without review.** 740 errata (255 v1.7 of 2026-12-09, 485 v1.6 of 2026-10-23) and 130 FAQs. 266 already correct, 182 needed, 15 partly read, 277 not read. 194 v1.7 changes were compared with Wahapedia and all agreed. 13 targets are named by more than one erratum. 70 units have a needed ability or weapon change, and 54 of them have computed modifiers.

## 3. Locked decisions

Source: **U** = the user's request or answer, **E** = derived from repository evidence for this plan.

| ID | Decision | Source |
| --- | --- | --- |
| DEC-01 | The official MFM site is always right and overrides every other source. Wahapedia is only a second check; if it differs, official wins and the report shows it. | U |
| DEC-02 | An erratum that cannot be applied with certainty: keep the old rule visible with the "changed officially" notice. The notice says the official rule is right and this text may be out of date. Never present the old text as current. | U |
| DEC-03 | The Data Library reads the pages and creates instructions. The app does not interpret errata. | U |
| DEC-04 | The instruction set is fixed (CON-01). Each instruction has one target with a stored GrimList ID. One erratum may give several instructions. | U |
| DEC-05 | If one part of an erratum does not fit the installed data, none of it is applied and it is listed. A mixed erratum therefore waits when only its wording is missing. | U, E |
| DEC-06 | The newest instruction for a target wins. Conflicting instructions with the same date go to review. Identical duplicates count once. | U, E |
| DEC-07 | A spelling match needs the user's approval once, then it is remembered. | U |
| DEC-08 | Order, last wins: datasheets, MFM points and costs, Wahapedia Stratagems, official errata. The checklist runs after that. | U |
| DEC-09 | Errata are a separate layer with the original values stored. They are not a `RulesPack`. | U |
| DEC-10 | A computed effect of a changed rule is recalculated only if the existing parser supports the new text. Otherwise it is switched off and the unit shows a warning. | U |
| DEC-11 | Wording comes from the official page during Sync data, only if the fingerprint matches. The package has no rules text. If the page is missing, changed or offline, the old text and the notice stay. Number and keyword errata still work. | U |
| DEC-12 | Report per faction. One command approves all listed errata of a faction except the excluded numbers. An approval is tied to the exact content. | U |
| DEC-13 | Already-correct errata are approved as one group per faction and go into the package to protect the value. | U |
| DEC-14 | The first release applies v1.6 and v1.7. | U |
| DEC-15 | A small approved list of publication dates, per faction or unit, stops an older erratum from overwriting a newer Codex. No entry means the erratum applies. | U |
| DEC-16 | An erratum is withdrawn when the page says so or when the user confirms that it disappeared. Until then it stays applied and listed. | U |
| DEC-17 | Lore-only errata are information: not applied, no notice. | U |
| DEC-18 | New source text for a rule with an applied erratum: keep the erratum and list the difference in the review. | U |
| DEC-19 | Extend package format 2 with one optional section, `Corrections`. Format 1 and the existing `Errata` rows keep their meaning. | E |
| DEC-20 | Corrected values are written into the units and cards, so every screen, export and calculation uses them. The layer keeps what is needed to undo them exactly. | E |
| DEC-21 | A local package file (Advanced) applies values and does not download wording; that waits for the next Sync data. | E |
| DEC-22 | No commits. The baseline records a hash of every changed file. The user reviews and commits. | U |
| DEC-23 | An erratum also changes every proven copy in another non-Marine faction. A unit copy has the same `Profile.Associations.SourceEntryId`; an army rule copy (card or unit ability) has the identical text. The same name alone is never proof (Chaos Land Raider). If a copy differs in the part that changes, the whole erratum is `review` / `target-ambiguous`, and the explanation names the copy. The report lists the other factions. Marine factions keep their own rule (section 2, `Outrider Squad`). | U |

## 4. Target architecture

```text
official pages -> Data Library: read -> targets -> instructions -> ledger -> report
                                                       user approves (command)
                                approvals -> package section "Corrections" (no rules text)
app, Sync data: package + Wahapedia -> undo old layer -> datasheets -> costs -> Stratagems
                -> read official wording that is needed -> apply layer -> checklist
                -> one review -> one Apply
```

- Data Library: new modules beside `mfm_errata.py`, so the existing checklist rows do not change.
- `src/GrimList.Core`: the layer's types, undo and apply, page parsing, computed effects. No UI, network or SQLite.
- `src/GrimList.Application`: package section, download, sync, merge and recovery order, review lines, notices.
- Frontends only show what the shared code returns.

**Invariant.** Any code that merges, imports, repairs or recovers library data sees the library *without* the layer. The layer is applied again afterwards.

## 5. Contracts

**CON-01 Instruction.** Members that do not apply are left out.

| Member | Meaning |
| --- | --- |
| `Op` | `SetValue`, `SetWeapon`, `SetText`, `EditText`, `AddAbility`, `RemoveAbility`, `AddKeyword`, `RemoveKeyword`, `ReplacePart`, `AddPart`, `RemovePart` |
| `TargetKind`, `TargetId`, `Faction`, `TargetName` | `Unit` with the unit's `Key`, or `Card` with its stored `Details.Id` |
| `Ability`, `Section` | Ability of a unit, by installed name |
| `Weapon`, `WeaponType`, `Model` | Installed weapon name and type; model name, empty for all models |
| `Part` | Named part of a rule |
| `Values` | List of `{Field, Old, New}`. Unit: `M`, `T`, `Sv`, `InSv`, `W`, `LD`, `OC`. Weapon: `Range`, `Attacks`, `Skill`, `Strength`, `Ap`, `Damage`, `Keywords`. No other field is valid, so costs cannot be changed. |
| `Keyword`, `NewName` | Keyword to add or remove; new name of an ability or card, as a text reference (CON-02) |
| `Find`, `Wording` | Text references: text to find in the installed rule, and new text on the official page |
| `Before` | Words fingerprint of the whole installed text that was reviewed |
| `SameAs` | `{TargetKind, TargetId, Ability}`: copy the text of an installed rule, for an added ability without its own wording |

An army rule gives one instruction for each card and each unit ability with the same text, in every non-Marine faction (DEC-23). `Faction` is the faction of the target, not of the page. The report shows them as one line with a count and the other factions.

**CON-02 Text reference.** Either `Literal` (7 words or fewer) or `{Words, WordsSha256, ExactSha256, Lead, Trail}`. Find the only run of `Words` words with that hash (rules of `text_fingerprint.py` and `TextFingerprint.cs`). `Lead` and `Trail` are the numbers of non-word characters before the first and after the last word that belong to the text. For `Wording` and `NewName`, the exact text must also match `ExactSha256`, because word hashes ignore signs such as `-1` and `3+`. Zero or several matches mean "does not fit".

**CON-03 Ledger.** One result for each erratum: `change`, `already-correct`, `superseded`, `information` or `review`, with a reason code for the last two. Reason codes: `lore-only`, `no-target`, `target-not-found`, `target-ambiguous`, `spelling`, `unit-missing`, `not-understood`, `rule-not-installed`, `same-date-conflict`, `newer-source`, `disappeared`. FAQs are counted apart. If any part is not understood, the whole erratum is `review`.

**CON-04 Approvals** in `GrimList.DataLibrary/compatibility/`, without rules text:

- `errata-approvals.json`: `{Format: 1, Names: [{Page, OfficialName, InstalledKeys}], Errata: [{Page, EntryId, Decision, Sha256, Erratum}]}`. `Decision` is `apply` or `withdrawn`. `Erratum` is the CON-05 object. `Sha256` covers that object and the exact official body.
- `errata-newer-sources.json`: `{Format: 1, Sources: [{Page, UnitKey, Published, Source}]}`; an empty `UnitKey` means the whole faction. The rows of every target's faction count, also for copies. An erratum with a date before `Published` gets `review` / `newer-source`.

**CON-05 Package section `Corrections`** (optional in `Data`):

```json
{"Format": 1, "Errata": [{"Page": "aeldari", "EntryId": "<official UUID>", "Version": "v1.7",
  "Published": "2026-12-09", "Heading": "<120 characters at most>", "Instructions": ["CON-01"]}]}
```

The list is complete and in the order of application: oldest first, then page order. A missing erratum is withdrawn. A missing *section* leaves the installed layer unchanged. An erratum is identified by `Page` and `EntryId`. The app refuses unknown members inside the section.

**CON-06 App layer** in `src/GrimList.Core/OfficialErrata.cs`:

- `Dataset.Errata`: optional `ErrataLayer(Revision, Errata, Originals, Texts)`, left out of JSON when null. `Errata` holds every erratum of the package with `State` and `Reason`. `State` is `Applied`, `AlreadyCorrect`, `WaitingForWording` or `DoesNotFit`.
- `Originals` holds only the members that changed. `Texts` holds long texts once, by SHA-256: originals and verified official wording. Official text stays on the device.
- `OfficialErrata.Remove(Dataset)` restores the originals and returns a library without a layer. `OfficialErrata.Apply(Dataset, ErrataLayer)` returns the corrected library. `Remove(Apply(x)) == x`. Applying the same layer twice gives the same content. No times or random values are stored.
- IDs, aliases, `ProfileSource`, `StatsSource`, card `Source` and every price stay unchanged. A scoped (one-faction) dataset is never changed by these functions.

**CON-07 Computed effects.** After a rule text changes, stored modifiers whose `Source` is that rule are removed, the matching `ScopedAbility` gets the new text without modifiers, and a changed card loses its stored `Modifiers`. The parser then reads the new text. If an effect existed before and none is computed now, add the warning `<rule>: the official rule changed on <date>. GrimList does not calculate its new effect.` A change that affects only capitals or punctuation keeps the effect.

**CON-08 Official page.** `OfficialUpdatesPage` (Core) gives the same entries and body text as the Data Library's `read_entries`, proven by shared invented vectors. `OfficialUpdatesClient` (Application) downloads only `https://40k-rules.warhammer-community.com/en/<page>/updates`, only for pages whose wording is approved and not yet stored, 16 MiB at most, with no redirect to another host and a generic client name. A failed page affects only its own errata.

**CON-09 Screens.** `OfficialNotices` returns the texts for both platforms. Applied or already correct: `Official erratum of <date> applied.` and no warning. Not applied: `This rule changed officially on <date>. The official rule applies; the text here may be out of date.` For errata in the layer, every target of an instruction gets the notice, also a copy without a checklist row.

## 6. Data model

- **Package:** one new optional section (CON-05). Revisions `grimlist-data-11e-2026.12.29.1` (bound) and `.2026.12.29.2` (used by a local package) must not be reused.
- **App library:** one new optional `Dataset` member (CON-06), inside the existing snapshot. No table change. Older snapshots have no layer and stay readable.
- **Restore:** a library version contains its own layer, so its errata return with it.
- **Recovery:** the contracts in `src/GrimList.Application/LibraryRecoveryVersion.cs` that depend on corrected data are raised.
- **Approvals:** two new JSON files (CON-04), kept in the Data Library's Git.

## 7. Source inventory

| Area | Files |
| --- | --- |
| Page reader and matcher | `GrimList.DataLibrary/scripts/mfm_errata.py`, `mfm_costs.py`, `text_fingerprint.py`, `poll_official_40k.py` |
| Package builder | `GrimList.DataLibrary/scripts/build_data_package.py`, `GrimList.DataLibrary/FORMAT.md` |
| Official pages (local, ignored) | `GrimList.DataLibrary/evidence/official-40k-poll/` |
| Package in the app | `src/GrimList.Application/DataPackageRelease.cs`, `DataPackageUpdate.cs`; included copy `src/GrimList.Application/Resources/updates/grimlist-data-11e.json` |
| Sync, review, import | `LibrarySync.cs`, `LibraryReview.cs`, `LibraryWorkflow.cs`, `LibrarySourceLinks.cs`, `OfficialNotices.cs` in `src/GrimList.Application/` |
| Recovery | `ImportProjection.cs`, `ReferenceLibraryRecovery.cs`, `EnhancementLibraryRepair.cs`, `EffectiveDatasheetRecovery.cs`, `CustodesLibraryUpgrade.cs`, `LibraryRecoveryVersion.cs`, `FactionLibrary.cs` in `src/GrimList.Application/` |
| Core | `Models.cs`, `ReferenceModel.cs`, `DatasetMerge.cs`, `OfficialChanges.cs`, `TextFingerprint.cs`, `EffectiveUnitState.cs`, `OfficialCosts.cs` in `src/GrimList.Core/` |
| Storage | `src/GrimList.Persistence/ArmyStore.cs`, `CatalogueStorage.cs` |
| Windows | `SyncWindow.xaml.cs`, `OfficialNotice.cs`, `MainWindow.xaml.cs`, `MainWindow.Enhancements.cs`, `DetachmentSelector.xaml.cs`, `SmokeChecks.LibrarySync.cs` in `src/GrimList.Desktop/` |
| Android | `MainPage.Sync.cs`, `MainPage.Unit.cs`, `MainPage.Rules.cs`, `MainPage.References.cs` in `src/GrimList.Mobile/` |
| Tests | `tests/GrimList.Tests/Program.cs`, `LibrarySyncChecks.cs`, `DataPackageChecks.cs`; `GrimList.DataLibrary/tests/` |
| Reference only | `artifacts/errata-analysis/` (official text, never in Git), `plans/DataManage/` (finished, never changed) |

## 8. Step plan

Run in number order. No step is safe to run in parallel.

### STEP-00: Record the starting point

- **Prompt:** `prompt-00-baseline.md` (Baseline). **Depends on:** none.
- **Objective:** Record the exact starting state of both repositories, confirm the facts this plan uses, and fill the Known failures table.
- **Behavior:** Read-only checks, evidence in `plans/Erratas/`, evidence-based corrections of facts in pending prompts. Not included: any change to application, Data Library, test or documentation files.
- **Main paths:** `GrimList.DataLibrary/scripts/mfm_errata.py`, `GrimList.DataLibrary/scripts/build_data_package.py`, `src/GrimList.Application/LibrarySync.cs`, `src/GrimList.Application/DataPackageRelease.cs`, `tests/GrimList.Tests/Program.cs`.
- **Uses:** None.
- **Focused checks:** solution build; Android build; harness `--data-package-only`, `--datasheet-package-only`, `--library-sync-only`, `--rules-packs-only`; Data Library tests; tree fingerprint.
- **Documents:** None. Only files in `plans/Erratas/` change.
- **Risk:** A wrong starting fact spreads to later steps.
- **Exit:** `plans/Erratas/evidence/tree-00.txt` exists and its hash is in the STEP-00 row. Known failures is confirmed.

### STEP-01: Find the exact targets of a heading

- **Prompt:** `prompt-01-targets.md` (Implementation step). **Depends on:** STEP-00.
- **Objective:** Turn each official heading into exact installed targets, or into a recorded reason why not.
- **Behavior:** Target resolution, headings with several units, shared Marine units, approved spellings, the ledger. Not included: reading what an erratum changes; any change to the package's `Errata` rows.
- **Main paths:** `GrimList.DataLibrary/scripts/mfm_errata.py`, `GrimList.DataLibrary/scripts/mfm_costs.py`, `GrimList.DataLibrary/tests/test_mfm_errata.py`. New: `GrimList.DataLibrary/scripts/errata_ledger.py`, `GrimList.DataLibrary/scripts/errata_targets.py`, `GrimList.DataLibrary/tests/test_errata_targets.py`.
- **Uses:** Baseline facts.
- **Focused checks:** Data Library tests.
- **Documents:** None yet. STEP-05 documents the reader.
- **Risk:** A heading resolves to the wrong copy.
- **Exit:** `resolve` and `Ledger` are tested; `compose_errata` output is unchanged.

### STEP-02: Read numbers, weapon rows, keywords and ability lists

- **Prompt:** `prompt-02-values.md` (Implementation step). **Depends on:** STEP-01.
- **Objective:** Create exact instructions for characteristics, weapon rows, keywords, and added or removed abilities.
- **Behavior:** `SetValue`, `SetWeapon`, `AddKeyword`, `RemoveKeyword`, `AddAbility`, `RemoveAbility`, bulk tables. Not included: replacement wording and rule parts.
- **Main paths:** `GrimList.DataLibrary/scripts/errata_targets.py`, `GrimList.DataLibrary/scripts/errata_ledger.py`, `GrimList.DataLibrary/scripts/mfm_errata.py`, `GrimList.DataLibrary/tests/test_errata_targets.py`. New: `GrimList.DataLibrary/scripts/errata_instructions.py`, `GrimList.DataLibrary/tests/test_errata_values.py`.
- **Uses:** `resolve`, `Ledger`.
- **Focused checks:** Data Library tests.
- **Documents:** None yet. STEP-05 documents the reader.
- **Risk:** A malformed row is read as another value.
- **Exit:** Both examples give the exact instructions above.

### STEP-03: Read replacement wording

- **Prompt:** `prompt-03-wording.md` (Implementation step). **Depends on:** STEP-02.
- **Objective:** Create instructions for new or edited wording of abilities, Stratagems, enhancements, and detachment and army rules.
- **Behavior:** `SetText`, `EditText`, `NewName`, text references, lore-only entries. Not included: named parts of a rule, newest-wins order, downloads.
- **Main paths:** `GrimList.DataLibrary/scripts/errata_instructions.py`, `GrimList.DataLibrary/scripts/text_fingerprint.py`, `GrimList.DataLibrary/scripts/mfm_errata.py`, `GrimList.DataLibrary/tests/data/fingerprint-vectors.json`. New: `GrimList.DataLibrary/tests/test_errata_wording.py`.
- **Uses:** Instruction type, validation, ledger.
- **Focused checks:** Data Library tests.
- **Documents:** None yet. STEP-05 documents the reader.
- **Risk:** An edit hits the wrong place in a rule.
- **Exit:** No instruction holds 8 or more consecutive official words. `locate(text, text_reference(text, a, b))` returns the same text.

### STEP-04: Read rule parts and decide which erratum wins

- **Prompt:** `prompt-04-parts-and-order.md` (Implementation step). **Depends on:** STEP-03.
- **Objective:** Read named parts of army rules, and settle superseded, withdrawn and older errata.
- **Behavior:** `ReplacePart`, `AddPart`, `RemovePart`, newest wins, conflicts, page withdrawals, disappeared entries, the date list. Not included: the report and the approval files on disk.
- **Main paths:** `GrimList.DataLibrary/scripts/errata_instructions.py`, `GrimList.DataLibrary/scripts/errata_ledger.py`, `GrimList.DataLibrary/scripts/errata_targets.py`, `GrimList.DataLibrary/scripts/text_fingerprint.py`. New: `GrimList.DataLibrary/tests/test_errata_order.py`.
- **Uses:** `read_values`, `read_wording`, text references.
- **Focused checks:** Data Library tests.
- **Documents:** None yet. STEP-05 documents the reader.
- **Risk:** An older erratum wins, or a part is lost.
- **Exit:** All six examples have correct instructions. Every real erratum has exactly one result.

### STEP-05: Review report and approval command

- **Prompt:** `prompt-05-review-and-approvals.md` (Implementation step). **Depends on:** STEP-04.
- **Objective:** Give the user a clear report per faction and one command to approve it.
- **Behavior:** Report, comparison with Wahapedia, stored approvals, name approvals, withdrawals. Not included: approving real errata (the user does this); the package.
- **Main paths:** `GrimList.DataLibrary/scripts/errata_ledger.py`, `GrimList.DataLibrary/scripts/mfm_costs.py`, `GrimList.DataLibrary/scripts/mfm_errata.py`, `GrimList.DataLibrary/README.md`. New: `GrimList.DataLibrary/scripts/review_errata.py`, `GrimList.DataLibrary/tests/test_review_errata.py`.
- **Uses:** `read_all`.
- **Focused checks:** Data Library tests.
- **Documents:** `GrimList.DataLibrary/README.md` (workflow), `GrimList.DataLibrary/FORMAT.md` (approval files), `GrimList.DataLibrary/AGENTS.md` (one short rule: only the user approves).
- **Risk:** An approval covers content that the user did not see.
- **Exit:** The user has a report for each faction and the exact commands. **User checkpoint:** say in Current handoff that the user reviews and approves now. STEP-06 to STEP-15 use invented data and may continue; STEP-16 needs the approvals.

### STEP-06: Add approved errata to the data package

- **Prompt:** `prompt-06-package-section.md` (Implementation step). **Depends on:** STEP-05.
- **Objective:** Write approved instructions to a new optional package section, and nothing else.
- **Behavior:** Section `Corrections`, validation, build output, format document. Not included: the app; a release build; binding a revision.
- **Main paths:** `GrimList.DataLibrary/scripts/build_data_package.py`, `GrimList.DataLibrary/scripts/review_errata.py`, `GrimList.DataLibrary/scripts/errata_instructions.py`, `GrimList.DataLibrary/tests/test_data_package.py`, `GrimList.DataLibrary/FORMAT.md`.
- **Uses:** Approval files and their loader.
- **Focused checks:** Data Library tests.
- **Documents:** `GrimList.DataLibrary/FORMAT.md`.
- **Risk:** An unapproved instruction or rules text enters a package.
- **Exit:** The new section is validated and tested, and old output is unchanged without approvals.

### STEP-07: Errata layer in Core

- **Prompt:** `prompt-07-core-layer.md` (Implementation step). **Depends on:** STEP-06.
- **Objective:** Add the errata layer to the shared library model, with exact apply and undo for values.
- **Behavior:** Types, validation, `Apply` and `Remove` for `SetValue`, `SetWeapon`, keywords, `AddAbility` with `SameAs`, `RemoveAbility`. Not included: Sync data, wording, rule parts, computed effects, screens.
- **Main paths:** `src/GrimList.Core/Models.cs`, `src/GrimList.Core/OfficialChanges.cs`, `src/GrimList.Core/TextFingerprint.cs`, `src/GrimList.Core/ReferenceModel.cs`, `tests/GrimList.Tests/Program.cs`, `tests/GrimList.Tests/LibrarySyncChecks.cs`. New: `src/GrimList.Core/OfficialErrata.cs`, `tests/GrimList.Tests/OfficialErrataChecks.cs`.
- **Uses:** Section format from STEP-06.
- **Focused checks:** solution build; harness `--data-package-only`, `--official-errata-only`.
- **Documents:** `docs/data-model.md` (new member), `docs/testing.md` (new flag).
- **Risk:** Undo is not exact and a later import works on corrected data.
- **Exit:** `Remove(Apply(x))` equals `x` in JSON for every operation.

### STEP-08: Apply errata during Sync data

- **Prompt:** `prompt-08-sync-and-review.md` (Implementation step). **Depends on:** STEP-07.
- **Objective:** Read the package section and apply the errata in the existing review and Apply.
- **Behavior:** Package reading, order in Sync data, local package import, review lines. Not included: wording downloads, other import paths, recovery, screens' layout.
- **Main paths:** `src/GrimList.Core/OfficialErrata.cs`, `src/GrimList.Application/DataPackageRelease.cs`, `src/GrimList.Application/DataPackageUpdate.cs`, `src/GrimList.Application/LibrarySync.cs`, `src/GrimList.Application/LibraryReview.cs`, `src/GrimList.Application/LibraryWorkflow.cs`, `tests/GrimList.Tests/LibrarySyncChecks.cs`.
- **Uses:** `OfficialErrata`, `--official-errata-only`.
- **Focused checks:** solution build; harness `--data-package-only`, `--datasheet-package-only`, `--library-sync-only`, `--official-errata-only`.
- **Documents:** `docs/data-and-storage.md`, `docs/architecture.md` (sync order).
- **Risk:** A second sync always reports a change.
- **Exit:** An invented package applies value errata through Sync data with one review and one Apply.
- **Size exception:** Seven source files, because sync and review must agree.

### STEP-09: Protect errata in every other library path

- **Prompt:** `prompt-09-merge-and-recovery.md` (Implementation step). **Depends on:** STEP-08.
- **Objective:** Keep applied errata correct through imports, repairs, new packaged catalogues, restarts and restores.
- **Behavior:** Merges, persisted and displayed recovery, packaged catalogue, restore, faction loading, export. Not included: new instruction types and screens.
- **Main paths:** `src/GrimList.Core/OfficialErrata.cs`, `src/GrimList.Core/DatasetMerge.cs`, `src/GrimList.Persistence/ArmyStore.cs`, `src/GrimList.Application/ImportProjection.cs`, `src/GrimList.Application/ReferenceLibraryRecovery.cs`, `src/GrimList.Application/EnhancementLibraryRepair.cs`, `src/GrimList.Application/EffectiveDatasheetRecovery.cs`, `src/GrimList.Application/CustodesLibraryUpgrade.cs`, `src/GrimList.Application/FactionLibrary.cs`, `src/GrimList.Application/LibraryRecoveryVersion.cs`.
- **Uses:** `ComposeErrata`, stored evidence.
- **Focused checks:** solution build; harness `--library-sync-only`, `--official-errata-only`, `--packaged-library-only`, `--reference-recovery-only`, `--startup-revisions-only`.
- **Documents:** `docs/effective-datasheets.md`, `docs/architecture.md`, `docs/data-and-storage.md` (merge and restore).
- **Risk:** Startup recovery silently brings back old data.
- **Exit:** No covered path undoes, repeats or hides an applied erratum.
- **Size exception:** More than eight source files: the same small rule in each library path, tested together.

### STEP-10: Switch off old computed effects

- **Prompt:** `prompt-10-computed-effects.md` (Implementation step). **Depends on:** STEP-09.
- **Objective:** Make sure that no computed bonus of a changed rule stays active without a warning.
- **Behavior:** Stored modifiers of units and cards, warnings, undo. Not included: a new rules parser; wording downloads.
- **Main paths:** `src/GrimList.Core/OfficialErrata.cs`, `src/GrimList.Core/EffectiveUnitState.cs`, `src/GrimList.Core/DatasheetRuleText.cs`, `src/GrimList.Core/AttachedEffects.cs`, `tests/GrimList.Tests/EffectiveDatasheetChecks.cs`. New: `src/GrimList.Core/OfficialErrataEffects.cs`.
- **Uses:** Layer with undo; protected paths.
- **Focused checks:** solution build; harness `--conditional-only`, `--effective-only`, `--official-errata-only`, `--weapon-rules-only`.
- **Documents:** `docs/effective-datasheets.md`.
- **Risk:** An effect from a source with another name stays active.
- **Exit:** No test unit keeps an old bonus without a warning.

### STEP-11: Read the official updates page in the app

- **Prompt:** `prompt-11-official-page.md` (Implementation step). **Depends on:** STEP-10.
- **Objective:** Download an official updates page safely and read the same entries as the Data Library.
- **Behavior:** Page parsing in Core, text references in C#, download client. Not included: using the wording in rules; screens.
- **Main paths:** `GrimList.DataLibrary/scripts/mfm_costs.py`, `GrimList.DataLibrary/scripts/mfm_errata.py`, `GrimList.DataLibrary/tests/test_mfm_errata.py`, `src/GrimList.Core/TextFingerprint.cs`, `src/GrimList.Application/LibrarySourceLinks.cs`, `src/GrimList.Application/LibraryWorkflow.cs`, `tests/fixtures/manifest.json`. New: `src/GrimList.Application/OfficialUpdatesClient.cs`, `src/GrimList.Core/OfficialUpdatesPage.cs`.
- **Uses:** Shared vectors from STEP-03.
- **Focused checks:** solution build; harness `--library-sync-only`, `--official-errata-only`; Data Library tests.
- **Documents:** `docs/interfaces.md` or `docs/data-and-storage.md` section Network boundaries: the new address, when it is used, and its limits.
- **Risk:** The two readers differ by one space and every reference fails.
- **Exit:** C# and Python give the same entries and references for all shared vectors.

### STEP-12: Apply official wording

- **Prompt:** `prompt-12-rule-wording.md` (Implementation step). **Depends on:** STEP-11.
- **Objective:** Download approved wording during Sync data and apply it to abilities, Stratagems, enhancements and detachment rules.
- **Behavior:** `SetText`, `EditText`, `AddAbility` with wording, new names, missing wording. Not included: named rule parts and army rule copies; screens' layout.
- **Main paths:** `src/GrimList.Core/OfficialErrata.cs`, `src/GrimList.Core/OfficialErrataEffects.cs`, `src/GrimList.Application/OfficialUpdatesClient.cs`, `src/GrimList.Application/LibrarySync.cs`, `src/GrimList.Application/DataPackageUpdate.cs`, `src/GrimList.Core/Enhancements.cs`, `src/GrimList.Core/OfficialCosts.cs`.
- **Uses:** `OfficialUpdatesClient`, `TextReference`, effect rule.
- **Focused checks:** solution build; harness `--library-sync-only`, `--official-errata-only`, `--stratagem-refresh-only`.
- **Documents:** `docs/data-and-storage.md` (wording and its limits), `docs/architecture.md`.
- **Risk:** A wrong text is accepted, or a rename loses a selection.
- **Exit:** Wrong, missing and offline pages change nothing and leave a clear state.

### STEP-13: Apply rule parts and finish the notices

- **Prompt:** `prompt-13-rule-parts-and-notices.md` (Implementation step). **Depends on:** STEP-12.
- **Objective:** Change named parts of army rules on every copy, and give both platforms correct notices with the official date.
- **Behavior:** `ReplacePart`, `AddPart`, `RemovePart`, army rule copies, shared notice texts and checklist status. Not included: layout changes in the frontends.
- **Main paths:** `src/GrimList.Core/OfficialErrata.cs`, `src/GrimList.Core/OfficialErrataEffects.cs`, `src/GrimList.Core/OfficialChanges.cs`, `src/GrimList.Application/OfficialNotices.cs`, `src/GrimList.Application/LibraryReview.cs`, `tests/GrimList.Tests/DataPackageChecks.cs`.
- **Uses:** Text operations and page wording.
- **Focused checks:** solution build; harness `--army-rules-only`, `--data-package-only`, `--library-sync-only`, `--official-errata-only`.
- **Documents:** `docs/data-and-storage.md` section Official errata checklist; `docs/conventions.md` if a shared helper changes.
- **Risk:** A copy of an army rule keeps the old text.
- **Exit:** All instruction types work. An applied erratum shows its date and no warning.

### STEP-14: Windows screens

- **Prompt:** `prompt-14-windows-screens.md` (Implementation step). **Depends on:** STEP-13.
- **Objective:** Show errata clearly in the Windows review and on each changed rule.
- **Behavior:** Review window, notices with dates, smoke checks. Not included: Android; any rule or merge logic.
- **Main paths:** `src/GrimList.Application/OfficialNotices.cs`, `src/GrimList.Desktop/SyncWindow.xaml.cs`, `src/GrimList.Desktop/OfficialNotice.cs`, `src/GrimList.Desktop/MainWindow.xaml.cs`, `src/GrimList.Desktop/MainWindow.Enhancements.cs`, `src/GrimList.Desktop/DetachmentSelector.xaml.cs`, `src/GrimList.Desktop/SmokeChecks.LibrarySync.cs`.
- **Uses:** `ReviewGroups`, `OfficialNotices`.
- **Focused checks:** solution build; harness `--data-dir`, `--library-sync-only`, `--official-errata-only`; desktop smoke (sync).
- **Documents:** `docs/user-guide.md` (Windows parts).
- **Risk:** A place shows old text without a notice.
- **Exit:** Review and notices are visible and readable on Windows.

### STEP-15: Android screens

- **Prompt:** `prompt-15-android-screens.md` (Implementation step). **Depends on:** STEP-14.
- **Objective:** Give Android the same review, notices and dates as Windows.
- **Behavior:** Review page, notices with dates, emulator check. Not included: Windows; any rule or merge logic.
- **Main paths:** `src/GrimList.Application/OfficialNotices.cs`, `src/GrimList.Desktop/SyncWindow.xaml.cs`, `src/GrimList.Mobile/MainPage.Sync.cs`, `src/GrimList.Mobile/MainPage.Unit.cs`, `src/GrimList.Mobile/MainPage.Rules.cs`, `src/GrimList.Mobile/MainPage.References.cs`.
- **Uses:** Shared texts; Windows layout as reference.
- **Focused checks:** Android build; harness `--official-errata-only`.
- **Documents:** `docs/user-guide.md` (Android parts), `docs/android-architecture.md` if the page structure changes.
- **Risk:** The two platforms drift apart.
- **Exit:** Android shows the same states and texts as Windows, or the missing proof is named.

### STEP-16: Candidate package and integration check

- **Prompt:** `prompt-16-integration-gate.md` (Integration/edge step). **Depends on:** STEP-15.
- **Objective:** Build a local candidate with the approved errata and prove the whole path on both platforms.
- **Behavior:** Candidate package, included copy, copy of a real library, live runs, full regression, tree fingerprint. Not included: new features, publishing, version increase, installers.
- **Main paths:** `GrimList.DataLibrary/README.md`, `GrimList.DataLibrary/compatibility/errata-approvals.json`, `src/GrimList.Application/LibrarySync.cs`, `tests/GrimList.Tests/OfficialErrataChecks.cs`.
- **Uses:** All earlier steps and the user's approvals.
- **Focused checks:** solution build; Android build; harness `--data-dir`; full regression; desktop smoke (sync); Data Library tests; tree fingerprint.
- **Documents:** Only facts that this step proves (new counts, known failures) in `docs/testing.md`. STEP-17 owns the rest.
- **Risk:** Real data shows a case that invented tests did not have.
- **Exit:** Each acceptance item that needs a run has recorded evidence. `plans/Erratas/evidence/tree-16.txt` exists.
- **Size exception:** Broad checks are recorded here on purpose, once, for reuse in STEP-17. The commands make this prompt longer.

### STEP-17: Documentation and final audit

- **Prompt:** `prompt-17-final-audit.md` (Final audit). **Depends on:** STEP-16.
- **Objective:** Bring the documents up to date, decide each acceptance item on evidence, and reconcile Git.
- **Behavior:** Canonical documents, acceptance and traceability, reuse of evidence, small corrections of proven defects. Not included: new features, new rules, publishing.
- **Main paths:** `GrimList.DataLibrary/FORMAT.md`, `GrimList.DataLibrary/README.md`.
- **Uses:** Fingerprint and results of STEP-16.
- **Focused checks:** solution build; harness `--official-errata-only`; Data Library tests; tree fingerprint.
- **Documents:** `AGENTS.md` (only where needed), `README.md`, `docs/data-and-storage.md`, `docs/architecture.md`, `docs/data-model.md`, `docs/effective-datasheets.md`, `docs/interfaces.md`, `docs/testing.md`, `docs/user-guide.md`, `docs/conventions.md`, `docs/codebase-structure.md`, `GrimList.DataLibrary/AGENTS.md`, `GrimList.DataLibrary/README.md`, `GrimList.DataLibrary/FORMAT.md`.
- **Risk:** Old evidence is used for changed code.
- **Exit:** Each acceptance item is ticked with evidence or reported as open. The user has the list of changed files and the remaining manual tasks: review, commit, publish.

**Integration decision.** STEP-16 is a separate integration step, because the Data Library, the package, both apps and the user's approvals meet there for the first time. STEP-17 owns documentation, acceptance and Git reconciliation.

## 9. Acceptance checklist

The final audit ticks these with evidence.

- [x] **ACC-01** Every erratum has exactly one result (applied, already correct, replaced, or listed with a reason) and the counts add up. *(Steps 01, 04; evidence: real-page test, report)* **Proof:** STEP-16 `test_errata_targets` on the real pages; report totals read in STEP-17: 740 = 173 changes + 344 already correct + 15 replaced + 5 information + 203 with a reason.
- [x] **ACC-02** All six examples give the stated results. *(Steps 02, 03, 04, 12, 13, 16; evidence: real-page test, package check)* **Proof:** STEP-17 harness check of the six examples with the archived wording: pass; targets and values of the examples read in the package in STEP-17; STEP-16 `test_the_six_examples`.
- [x] **ACC-03** A heading with several units gives an instruction per unit; with one unit missing, nothing is applied. *(Steps 01, 07; evidence: targets and layer checks)* **Proof:** STEP-16 `test_every_named_unit_is_a_target`, `test_one_missing_unit_stops_the_whole_erratum`; STEP-17 harness `one part that does not fit stops the whole erratum`.
- [x] **ACC-04** A Space Marines erratum reaches every correct copy of a shared unit (Outrider Squad: 12). An erratum of another faction reaches every proven copy (Battle Focus: 72 Aeldari and 14 Drukhari units), and never a unit that only has the same name. *(Steps 01, 03, 04, 16; evidence: targets test, package check)* **Proof:** Package read in STEP-17: Outrider Squad 12 units in 12 factions; Battle Focus 72 Aeldari and 14 Drukhari units and one card. STEP-16 `test_only_the_same_source_entry_proves_a_copy`.
- [x] **ACC-05** Vague entries without a target always go to review. *(Steps 01; evidence: targets test)* **Proof:** STEP-16 `test_without_a_clear_owner_nothing_is_picked` and the real ledger (`no-target` 14, all in review).
- [x] **ACC-06** The reader gives the same output for the same input. *(Steps 04; evidence: determinism test)* **Proof:** STEP-16 `test_the_whole_ledger`; STEP-17 `test_output_is_repeatable`.
- [ ] **ACC-07** The report shows target, old, new, official date and Wahapedia result. *(Steps 05; evidence: report test, user review)* **Open:** the report test passes (STEP-17 `test_old_and_new_values_and_copies`, `test_wahapedia`), but no record says that the user read the report. The approvals were run after the user answered "Proceed".
- [x] **ACC-08** An unapproved instruction never enters a release package. *(Steps 05, 06; evidence: package tests)* **Proof:** STEP-17 `tests.test_data_package`: pass; the package and the approval file name the same 517 errata.
- [x] **ACC-09** The same single review shows old and new values, with one Apply. *(Steps 08, 14, 15; evidence: sync checks, screens)* **Proof:** STEP-17 harness `one review with both sources, one Apply, then no change`; STEP-14 desktop smoke and STEP-15 emulator.
- [x] **ACC-10** Cancel, a failed download or an error leaves the library unchanged. *(Steps 08, 12; evidence: sync checks)* **Proof:** STEP-17 harness: cancel, failed, offline, damaged and changed pages.
- [x] **ACC-11** A second sync without new data reports no errata change. *(Steps 08, 12, 16; evidence: sync checks, live run)* **Proof:** STEP-17 harness; STEP-16 second live sync on Windows, Android and the copy of the real library: no changes.
- [x] **ACC-12** A withdrawn erratum restores the original; restoring an earlier version restores its errata. *(Steps 07, 08, 09; evidence: layer and restore checks)* **Proof:** STEP-17 harness `a withdrawn erratum restores the original`, `restore brings back exactly the errata of that version`.
- [x] **ACC-13** A later Stratagem or datasheet update does not silently remove an applied erratum. *(Steps 08, 09, 12; evidence: merge checks)* **Proof:** STEP-17 harness: later Stratagem update, new datasheet, imports and repairs keep the erratum and report the difference.
- [x] **ACC-14** An old erratum does not overwrite a newer listed Codex or datasheet. *(Steps 04, 05; evidence: order test)* **Proof:** STEP-16 `test_a_newer_source_stops_an_older_erratum`. The real list is empty.
- [x] **ACC-15** No computed bonus of a replaced rule stays active without a warning; tested with such a unit. *(Steps 10; evidence: effects checks)* **Proof:** STEP-17 harness, all `Errata effects` checks: pass.
- [x] **ACC-16** Wording is used only when the fingerprint matches; otherwise old text and notice stay. *(Steps 11, 12; evidence: page and wording checks)* **Proof:** STEP-17 harness, all `Errata wording` and `Errata wording sync` checks: pass.
- [x] **ACC-17** The package has no rules text, proven automatically. *(Steps 06, 16; evidence: package tests)* **Proof:** STEP-17 `test_rules_text_is_refused` and a scan of the package, approvals and all other changed files against the archived pages.
- [x] **ACC-18** Points, DP, dispositions and enhancement costs are unchanged by the layer. *(Steps 07, 12, 16; evidence: cost comparison)* **Proof:** STEP-17 harness `Included errata: values apply without a network, texts wait, costs stay and undo is exact`.
- [x] **ACC-19** Saved armies keep units and selections; changed totals and validity are shown. *(Steps 08, 09, 12, 16; evidence: army checks, 12-army copy)* **Proof:** STEP-16 copy of the real library: all 12 armies keep units, selections, totals and validity; STEP-17 harness `a saved army keeps its entries`.
- [x] **ACC-20** Reopening keeps the errata; startup recovery does not undo or repeat them. *(Steps 09; evidence: restart checks)* **Proof:** STEP-17 harness `reopening twice changes nothing`; STEP-16 reopen of the real copy and restart on Android.
- [x] **ACC-21** Both platforms show the same results and the official date; an applied erratum has no "changed officially" warning. *(Steps 13, 14, 15; evidence: notice checks, smoke, emulator)* **Proof:** STEP-17 harness, `Errata notices` checks; STEP-14 desktop smoke; STEP-15 emulator.
- [x] **ACC-22** Both builds pass; the full regression has only known failures; Data Library tests and master validation pass. *(Steps 16, 17; evidence: command results)* **Proof:** STEP-17 solution build. Reused from STEP-16 with an equal fingerprint: Android build, all 99 check calls (729 pass, 1 known failure), 220 Data Library tests, master validation. `Test-Regression.ps1` itself did not run.
- [x] **ACC-23** One live Sync data run is recorded for Windows and Android, or the reason why not is stated. *(Steps 16; evidence: live run record)* **Proof:** STEP-16 live run on Windows and on an Android emulator. The GrimList data file is not online, so the included copy was used. The later fix for a missing connection has only a simulated check.
- [x] **ACC-24** The documents match the behavior. *(Steps every step, 17; evidence: final audit)* **Proof:** STEP-17: documents compared with the code; corrections listed in the STEP-17 row of `state.md`.

## 10. Test strategy

- **Data Library:** `unittest` with invented pages and an invented library, as in `GrimList.DataLibrary/tests/test_mfm_errata.py`. Tests on the real archived pages check only names, numbers, counts and hashes, and are skipped when the ignored evidence is missing.
- **App:** one new class `tests/GrimList.Tests/OfficialErrataChecks.cs` with its own early-exit flag `--official-errata-only`. New fixtures hold invented text only.
- **Shared vectors:** the page reader is checked by the same invented vectors in Python and C#.
- **Focused checks** run in each step. The full regression, the Android build with a live run and the 12-army copy run in STEP-16. STEP-17 reuses that evidence when the files have not changed.
- Fixture tests are never proof of a live download.

## 11. Risks, assumptions, open questions

| ID | Risk | Response |
| --- | --- | --- |
| RISK-01 | A wrong reading changes a rule silently. | Every change needs approval; uncertain text goes to review; second check with Wahapedia; `Before` and `Old` values in the report. |
| RISK-02 | Startup recovery undoes or repeats an erratum. | Invariant in section 4; STEP-09 tests reopen and restart. |
| RISK-03 | An old bonus stays active. | CON-07 and STEP-10. |
| RISK-04 | The official page changes its technical format. | Fingerprints fail closed: old text and notice. |
| RISK-05 | Official text reaches Git or a package. | `refuse_rules_text`; reports only in the ignored `.work/`; invented fixtures. |
| RISK-06 | A new enhancement name breaks saved armies. | STEP-12 keeps the saved selection, or the erratum gets `DoesNotFit`. |
| RISK-07 | Army rule copies make the package or review too large. | Package limit of 16 MiB is checked; the review groups copies. |
| RISK-08 | The online package is not published, so a live download of it returns 404. | STEP-16 puts the candidate in the app's included copy; the live part is Wahapedia and the official pages. |

**Assumptions.** No open assumption. Facts that can change (official pages, tool versions) are checked again by STEP-00 or by the step that uses them.

**Open questions.** None. The approval of the real errata is a user task between STEP-05 and STEP-16, not a planning question.

## 12. Traceability

| Requirement | Decisions, contracts | Steps | Acceptance |
| --- | --- | --- | --- |
| REQ-01 | DEC-06, DEC-17, CON-03 | 01–05 | ACC-01, ACC-05, ACC-06 |
| REQ-02 | DEC-03 to DEC-05, DEC-23, CON-01, CON-02 | 01–04 | ACC-03, ACC-04 |
| REQ-03 | CON-01 | 02–04, 12, 13, 16 | ACC-02 |
| REQ-04 | DEC-07, DEC-12, DEC-13, CON-04 | 05, 06 | ACC-07, ACC-08 |
| REQ-05 | DEC-14, DEC-19, CON-05 | 06, 08, 16 | ACC-08, ACC-17 |
| REQ-06 | DEC-08, DEC-20, DEC-21, CON-06 | 07, 08 | ACC-09 to ACC-11 |
| REQ-07 | DEC-09, DEC-15, DEC-16, DEC-18, CON-06 | 04, 05, 08, 09 | ACC-12 to ACC-14, ACC-20 |
| REQ-08 | DEC-10, CON-07 | 10 | ACC-15 |
| REQ-09 | DEC-11, CON-02, CON-08 | 11–13 | ACC-16, ACC-17 |
| REQ-10 | DEC-01, DEC-02, CON-09 | 13–15 | ACC-21 |
| REQ-11 | CON-01 | 07, 09, 12, 16 | ACC-18, ACC-19 |
| REQ-12 | – | every step, 17 | ACC-22 to ACC-24 |
| REQ-13 | DEC-22 | every step, 17 | ACC-22 (Git reconciliation in STEP-17) |
