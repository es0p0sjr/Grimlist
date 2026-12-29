# Plan 02: Costs and errata

**Purpose.** Bring official detachment points, dispositions, enhancement costs and a checklist of official rules changes into Sync data, through a new package that you publish.

**Prerequisites.** Plan 01 is `complete` in `plans/DataManage/program_state.md`, and its work is committed.

**Inputs from plan 01.** C1 `PointsUpdate.Compose`, C2 `LibraryReview.Create`, C3 `WahapediaStratagemExport.ReadForSync`, C4 `LibrarySync`. Prompt 01 checks that they exist; the plan 01 gate row holds the evidence.

**Prompt order.** Use a fresh session for each:

1. `prompt-01-official-extraction.md`
2. `prompt-02-package-format-2.md`
3. `prompt-03-cost-storage.md`
4. `prompt-04-package-in-sync.md`
5. `prompt-05-errata-extraction.md`
6. `prompt-06-errata-in-app.md`
7. `prompt-07-screens-for-changes.md`
8. `prompt-08-final-package.md`
9. `prompt-09-gate.md`

**Your decisions.** After prompt 01, open `GrimList.DataLibrary/reports/mfm-name-approvals.md` and set `"approved": true` in `GrimList.DataLibrary/compatibility/mfm-name-approvals.json` for the spelling matches you accept. Prompt 08 uses what is approved by then. You publish the package yourself, following `PUBLISHING.md` from prompt 08.

**Usage.** Send one prompt file as the whole request. Review the diff and `state.md`, then commit. Some steps change `GrimList.DataLibrary/`, which is a separate repository with its own commit.

**Gate.** Prompt 09 is a separate gate. There is no baseline prompt; prompt 01 checks the plan 01 contracts in its initial actions.
