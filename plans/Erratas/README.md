# Official errata: implementation kit

This kit guides separate working sessions that make GrimList read official errata and apply the approved ones during **Sync data**. It contains plans only; it changes no application file.

**Inputs:** the request and answers recorded in `plan.md` (sections 1 and 3), the app repository, and the Data Library in `GrimList.DataLibrary/`.

| File | Purpose |
| --- | --- |
| `plan.md` | Requirements, decisions, contracts, steps and acceptance checklist |
| `state.md` | Progress, current handoff, known failures, changes to prompts |
| `prompt-00-…` to `prompt-17-…` | One self-contained task for one session |
| `evidence/` | File hashes, created by the steps |

**You need:** Windows, the .NET 10 SDK with the `maui-android` workload, Python 3.12, and the archived official pages in `GrimList.DataLibrary/evidence/`. STEP-15 and STEP-16 also need the Android emulator and internet access.

## How to run it

1. Run `prompt-00-baseline.md` first. Then run the prompts in number order, each after its dependencies are `complete`.
2. Start a **new session for each prompt** and give it only that prompt file. Do not give it the whole kit.
3. After each session, review the diff and `state.md`. Commit only if you want to; no session commits.
4. If a step is `blocked`, solve the named problem and run the same prompt again.

## Your part

After STEP-05 you review the errata report and approve it, one faction at a time, with the commands in `GrimList.DataLibrary/README.md`. STEP-06 to STEP-15 can continue meanwhile. STEP-16 needs your approvals. Publishing stays with you.
