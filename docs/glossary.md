# Glossary

Terms used in the code and docs. Game terms are explained only as far as the app needs them; the published rules are authoritative. See [data-model.md](data-model.md) for the matching records.

## Game terms

| Term | Meaning in GrimList |
| --- | --- |
| Army, roster | A saved list of units with a points limit (`ArmyList`). |
| Entry | One selected unit in a roster (`ArmyEntry`). Two entries can use the same unit definition. |
| Faction | The army a unit belongs to, such as Death Guard. |
| Datasheet | A unit's stats, weapons, abilities and keywords (`UnitProfile`). |
| Points | The cost of a unit. It can depend on size, copy number, equipment and composition. |
| Copy number | The position of an entry among units of the same kind. Later copies can cost more (`FromCopy`). |
| Detachment | A selectable rule set for an army, with its own enhancements and stratagems. |
| DP | Detachment points: the budget for choosing detachments. Separate from unit points. |
| Disposition | The Force Disposition an army takes from its detachments. In battles it decides the primary missions. |
| Enhancement | A paid upgrade for an eligible character. |
| Upgrade | An enhancement type that can be taken up to three times and uses one enhancement choice. |
| Stratagem | A rule used during battle for command points. Shown as a reference card. |
| Warlord | The character chosen to lead the army. Stored as an entry ID. |
| Leader, Support | Characters that can attach to another unit. |
| Bodyguard | The unit a Leader or Support character is attached to. |
| Allies | Units from another faction allowed by a specific rule. |
| Muster rules | Rules about what an army may contain. |
| Nomination | Choosing an entry to receive a detachment's effect (`MusterSelection`). |
| Battleline, Epic Hero, Dedicated Transport | Unit categories that change copy limits or grouping. |
| Loadout, wargear | The equipment selected for an entry. |
| Primary, secondary | The two kinds of scoring missions in the battle tracker. |
| VP, CP | Victory points and command points. |
| Battle Ready | A 10-VP bonus recorded once per player. |

## Data sources

| Term | Meaning |
| --- | --- |
| BSData | Community catalogues; the main source of the installed units and rules. The GitHub repositories were removed, so only local files can be imported. |
| CAT, GST | BSData catalogue and game-system files. |
| MFM | Munitorum Field Manual: the published points document. |
| MFM mirror | The former `BSData/wh40k-11e-mfm` repository with parsed points. It was removed; the name remains in stored source records. |
| Wahapedia | Reference site used for stratagems and rules text. **Sync data** downloads a copy of its Stratagem export from the `sync/` folder on GitHub; **Refresh Wahapedia stratagems** downloads it from the site. |
| 40kdc-data | Community unit data, used only in local units packages while its [licence is open](data-and-storage.md#open-data-risks). |
| Yellowscribe | External service that turns a `.ros` file into a Tabletop Simulator code. |
| Edition | The game edition, stored as text: `"10"` or `"11"`. |

## Project terms

| Term | Meaning |
| --- | --- |
| Library, catalogue | The active set of units, detachments and rules (`Dataset`). |
| Source | An imported document and its provenance (`SourceInfo`). |
| Provenance | Where a value came from: name, version, date, URL and hash. |
| Snapshot | A stored copy of the library from one import. Older ones are kept. |
| Active source | The snapshot in use, named by the `active_source` setting. |
| Revision | A random value that changes when library content changes. Used to reject stale previews. |
| Import layer | What an import may change: `Points`, `Profiles` or `Combined`. |
| Preview, apply | Review an import, then commit it. |
| Sync data | The button that checks GrimList data and Wahapedia Stratagems, reads official wording that approved errata still need, and shows one review (`LibrarySync`). |
| Data package | `grimlist-data-11e.json` (format 2): official prices, costs, the errata checklist and the approved errata. Shown as **GrimList data**. |
| Points package | `mfm-points.json` (format 1): unit prices only, kept for installed apps. |
| Units package | A data package that also has datasheets from 40kdc-data. Local use only. |
| Errata checklist | The list of official changes and FAQs behind the notices (`Dataset.OfficialChanges`). It has no rules text. |
| Errata layer | The approved official errata written into a library, with the original values, so that they can be taken out again (`Dataset.Errata`). |
| Needs a check | Review entries that could not be applied. Their installed values stay. |
| Reference card | A displayed rule, stratagem or enhancement (`ReferenceCard`). |
| Coverage | How completely a source describes a scope. |
| Rules pack | A versioned override that survives catalogue updates. |
| Packaged catalogue | The library installed with the app, once per installation revision. |
| Bootstrap | Creating a library from bundled data; also the tool that builds that data. |
| Recovery | Repairing older libraries using evidence pinned to a known source. |
| Effective datasheet | A unit's stats after active rules are applied. Never saved over the original. |
| Conditional rule | A rule whose effect depends on roster or battle state. |
| Derived cache | Rebuildable files in `derived-cache/`. |
| `GLCM1`, `GLDS1` | Current and older library storage formats. |
| Battle exchange | Sharing minimal player details between two devices by QR code or text. |
| Smoke check | An automated check that drives the real desktop interface. |
| Data Library | The separate `GrimList.DataLibrary/` project for editing library data. |
