# Program state

Statuses: `pending`, `in_progress`, `complete`, `blocked`. Never rewrite completed history.

## Plans

| Plan | Status | Current prompt | Gate evidence | Latest outcome |
| --- | --- | --- | --- | --- |
| `plan_01_sync_foundation` | blocked | `prompt-00-baseline.md` | none yet | 2026-12-29: step 00 stopped at its precondition; both repositories are on `main` with uncommitted work |
| `plan_02_costs_and_errata` | pending | waits for the plan 01 gate | none yet | not started |
| `plan_03_units_and_closeout` | pending | waits for the plan 02 gate | none yet | not started |

## Global handoff

The program is written; nothing is implemented. Step 00 is blocked until the user commits the present work on a new branch in both repositories. Then run `plan_01_sync_foundation/prompt-00-baseline.md` again. Known failures is still unfilled: no build or test has run.

## Known failures

The baseline (plan 01 prompt 00) fills this table. Classifications: `pre-existing`, `environment-gated`, `flaky`.

| Test and exact command | Signature | Classification | Evidence |
| --- | --- | --- | --- |
| None recorded; the baseline has not run | none | none | none |

## Program changes (append only)

| Date | Artifact | Change | Evidence |
| --- | --- | --- | --- |
| none | none | none | none |
