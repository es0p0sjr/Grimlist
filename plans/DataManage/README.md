# Sync data program

**Purpose.** One **Sync data** button on Windows and Android that checks for new data, shows one review, and saves everything with one Apply. This folder holds the plans and the prompts to build it. It contains no application code.

**Request inputs.** Your feature request and your two rounds of answers (29 December 2026). The decisions are recorded in `program.md`, sections 1 and 9.

## Plans, in order

| Plan | Result | Prompts |
| --- | --- | --- |
| `plan_01_sync_foundation` | The button, the review, Restore, and no dead downloads | 00 to 08 |
| `plan_02_costs_and_errata` | Official costs and a list of official rules changes | 01 to 09 |
| `plan_03_units_and_closeout` | Units from 40kdc-data, final checks and documents | 01 to 07 |
| `plan_04_errata_operations` | Errata that need a new operation in the app: 3 built on 2026-12-31, `SetModelCount` not chosen | none |

## Before you start

1. Commit the present uncommitted work on a new branch, in **both** repositories: this one and `GrimList.DataLibrary/`. Prompt 00 stops if this is missing.
2. Have .NET 10, the `maui-android` workload, Python 3.12, `pdftotext`, the JDK, the Android SDK and the emulator `Medium_Phone_API_35` available.
3. Set your coding tool's command time limit high enough for a full regression. Prompts may not run commands in the background.

## How to run it

1. Follow the numbers: plan 01 first, prompts in order. Never run two prompts at once.
2. Start a fresh session for each prompt, and send that one prompt file as the whole request. Another compatible tool or provider may run any prompt.
3. Do not give a session this whole folder. Each prompt names the few files it needs.
4. After each prompt, review the code diff, the plan's `state.md`, and any change in `program_state.md`. Then commit it yourself, in each repository that changed.
5. If a prompt ends `blocked`, read its state row, decide, and run the same prompt again.

## What only you can do

- Approve spelling matches after plan 02 prompt 01.
- Publish the costs and errata package after plan 02 prompt 08.
- Ask the 40kdc-data maintainer about the licence. The units package must stay unpublished until it is confirmed.
