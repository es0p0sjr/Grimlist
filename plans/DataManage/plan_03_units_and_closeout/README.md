# Plan 03: Units and close-out

**Purpose.** Update units, weapons and keywords from 40kdc-data through the package, then check, document and accept the whole program.

**Prerequisites.** Plans 01 and 02 are `complete` in `plans/DataManage/program_state.md`, and their work is committed. `Downloads/40kdc-data-main.zip` (version 1.6.2) is in the user profile.

**Inputs from earlier plans.** From plan 01: C2, C3, C4, C5. From plan 02: C6 to C11, and the bound costs and errata package. Prompt 01 checks that the builder and `DataPackageUpdate.Compose` exist; the gate rows hold the evidence.

**Prompt order.** Use a fresh session for each:

1. `prompt-01-kdc-pin.md`
2. `prompt-02-datasheet-section.md`
3. `prompt-03-datasheets-in-app.md`
4. `prompt-04-attribution-and-review.md`
5. `prompt-05-integration-gate.md`
6. `prompt-06-documentation.md`
7. `prompt-07-final-audit.md`

**Your decisions.** Contact the maintainer of 40kdc-data about the licence for `data/core`. Until you have a confirmation, the units package stays local and must not be published. This does not stop the program.

**Usage.** Send one prompt file as the whole request. Review the diff and `state.md`, then commit.

**Gate.** The plan gate is part of prompt 05. Prompt 07 is the final audit of the program. There is no baseline prompt; prompt 01 checks the plan 02 contracts in its initial actions.
