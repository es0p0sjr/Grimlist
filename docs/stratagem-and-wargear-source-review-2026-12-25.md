# Stratagem and wargear source review, 2026-12-25

## Stratagems

Wahapedia is the better source for the checked current card text. Games
Workshop's December Update Log remains the authority for checking errata. The
comparison used the installed Windows backup, current Wahapedia pages and
40kdc commit `3020ada1eab676da822502293880cc0828835bc8`.

- **Unleash the Lions.** Wahapedia includes the December erratum covering
  previously used abilities, persisting effects and existing enhancements.
  The installed card lacks that detail. 40kdc still labels the card
  pre-launch provisional and renders a short description of the split.
  [Games Workshop December update](https://www.warhammer-community.com/en-gb/articles/xtb6voup/warhammer-40000-december-update-forces-of-the-imperium/)
  [Wahapedia Adeptus Custodes](https://wahapedia.ru/wh40k11ed/factions/adeptus-custodes/#Lions-of-the-Emperor)
- **Vigil Unending.** The 40kdc trigger and Wahapedia both identify a
  Terminator unit. 40kdc's generated card also adds a contradictory Character
  restriction from a separate eligibility field. The source labels this
  record with the December revision.
  [Wahapedia Adeptus Custodes](https://wahapedia.ru/wh40k11ed/factions/adeptus-custodes/#Lions-of-the-Emperor)
- **Putrid Detonation.** The 40kdc record is provisional and its renderer
  produces no usable effect. Wahapedia and the installed Death Guard card
  both give an effect covering automatic Deadly Demise and the Afflicted
  condition.
  [Wahapedia Death Guard](https://wahapedia.ru/wh40k11ed/factions/death-guard/#Virulent-Vectorium)

40kdc has 1,313 native stratagem records, including 10 core cards. All 1,313
resolve to an ability record. Of these, 166 stratagem records are labelled
pre-launch provisional. The checked December-labelled contradiction means
the date alone is insufficient to certify current card text. The generated
NewRecruit export supplies zero stratagems to GrimList's existing importer.
[40kdc release](https://github.com/wn-mitch/40kdc-data/releases)

Wahapedia publishes a linked CSV export. The current pages could be inspected
through web research. The session's download proxy refused connections, and
the export workbook and bulk CSV files were unavailable through the web
research tool. The installed catalogue has 1,727 active stored stratagems and
17 removed records. A complete replacement requires the current export and
detachment matching. The live catalogue has not been changed.
[Wahapedia 11th-edition data export](https://wahapedia.ru/wh40k11ed/the-rules/data-export/)

## Wargear prices

Use the **Wargear Options** rows on each faction's official Munitorum Field
Manual page for the per-item price. GrimList's compact MFM update covers unit
size and copy-tier prices. The catalogue's equipment-selection costs feed
`WargearCosts` separately. The 40kdc NewRecruit export contains explicit
equipment costs, including paid components and bundle quantities. The native
40kdc `wargear_options` table labels all 1,263 rows free in this snapshot.
[Official Munitorum Field Manual](https://40k-rules.warhammer-community.com/)

| Unit and option | Installed Windows | 40kdc NewRecruit |
| --- | ---: | ---: |
| Adeptus Mechanicus Ironstrider Ballistarii, twin cognis lascannon | +10 pts | +5 pts |
| Death Guard Defiler, Hades lascannon | +15 pts | +10 pts |

The December Death Guard screenshot in the independent data project confirms
+10 pts per Hades lascannon. The December MFM change summary reports +5 pts
per twin cognis lascannon. The label-based comparison identified 99 candidate
price differences. This preliminary count also covers chapter copies of the
same datasheets and does not establish that each difference is a correction.
Bundle and option mapping must be verified before an equipment price import.
[Death Guard verification](../GrimList.DataLibrary/changes/0003-death-guard-december/README.md)
[December MFM change summary](https://spikeybits.com/munitorum-field-manual-points-update-10th-edition-40k-changes-guide/)

## Import from the supplied export

The user supplied the three CSVs. Wahapedia identifies the export as
2026-12-25 11:57:40. The rehearsal installed 2,910 active cards, including
10 core cards, in 666 scopes across 34 factions and Core. The active
stratagems in the reopened rehearsal all have the new export's provenance.
The user armies, unit prices, profiles and loadouts passed read-back checks.
The old Core cards did not appear alongside the replacement cards. The
current Unleash the Lions errata was present through normal army rule lookup.
SQLite integrity passed and importing the same revision again was a no-op.

The export had no match for Sanctified Orators, Brute Bosses or Wurrband.
These scopes were left open for review. The matched-play Daemonic Incursion
scope used Wahapedia's detachment ID `000000779`. The same-name scope with ID
`000000953` belongs to Boarding Actions.

The portable rules pack, offline CSV ZIP and rehearsal are in
`artifacts/wahapedia-stratagems/2026-12-25-final/`. To use the portable rules
pack in the installed app, choose **Manage data → Choose local source →
Datasheets only → Preview → Apply**. The updated source builds also offer
**Refresh Wahapedia stratagems**. The live Windows database is outside this
session's writable workspace and no Android device was attached.
