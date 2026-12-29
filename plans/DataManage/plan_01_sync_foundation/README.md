# Plan 01: Sync foundation

**Purpose.** Give Windows and Android one **Sync data** button, one combined review, one Apply, and Restore, using the data sources that exist today. This is useful on its own and can be released without plans 02 and 03.

**Prerequisites.** You have committed the earlier uncommitted work on a new branch in both repositories (the app and `GrimList.DataLibrary/`). Prompt 00 stops if you have not.

**Inputs from earlier plans.** None.

**Prompt order.** Use a fresh session for each:

1. `prompt-00-baseline.md`
2. `prompt-01-shared-review.md`
3. `prompt-02-stratagem-sync-import.md`
4. `prompt-03-sync-service.md`
5. `prompt-04-restore-version.md`
6. `prompt-05-windows-screens.md`
7. `prompt-06-android-screens.md`
8. `prompt-07-remove-dead-downloads.md`
9. `prompt-08-gate.md`

**Usage.** Send one prompt file as the whole request. After it finishes, review the diff and `state.md`, then commit. Sessions never commit.

**Gate.** Prompt 08 is a separate gate. Plan 02 must not start until it is `complete`.
