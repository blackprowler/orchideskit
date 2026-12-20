---
name: orca-delegation
description: Route Orchideskit Windows-native verification and independent code reviews from a Linux Orca coordinator to supervised workers. Use also for read-only Windows host checks.
---

# Delegate from Linux

If Orca supplied Task and Dispatch IDs, follow the dispatch preamble, report through Orca and stop. Never start another worker.

## Choose the scope

- For Windows host checks, Windows builds, runtime tests, desktop smoke tests or Windows publishing checks, dispatch Codex to the paired Windows 11 VM. For a two-platform request, run the Linux portion locally.
- For an independent code review, dispatch Pi on Linux with read-only scope. Include the review question and exact diff or commit range.
- Keep routine investigation and implementation local. A Windows mention in documentation alone needs no worker.

## Dispatch and verify

1. Load Orca's installed `orchestration` skill and its `references/placement-and-remote.md` for remote work. Follow its CLI selection, placement and recovery instructions. On Linux outside Orca, bare `orca` can start the screen reader.
2. Check `agent installed` on the execution host. For Windows, discover the paired environment with `host list --json` and match the project ID in `project setups` on both hosts. Require a ready local Git setup on the VM. Report missing prerequisites or ask about ambiguous targets. Never silently substitute a host or agent.
3. For code checks, record the target commit and inspect `git status --short`, including untracked files. A separate checkout cannot see local edits. For local review of edits, use the current worktree and keep the diff stable. For remote changes, use a revision available on both hosts. If relevant edits are missing, report the gap before testing. Do not commit or push to arrange a test.
4. Use `orchestration worker-start` with a focused spec. For Windows use `--on <server-id> --agent codex --worktree new-child --repo id:<remote-repo-id>` and the shared `--base-branch <ref>` for code checks. For local review use `--environment local --agent pi --worktree current`. For a host-only probe use `--setup skip` and request only OS, agent ID and Git HEAD. No build or app launch.
5. Include the relevant AGENTS.md rules in the brief, especially if the worker lacks these instructions. Require the worker to confirm OS, HEAD and working tree before code checks and stop on a mismatch. Specify allowed actions, expected results and any relevant skills. Keep source and milestone files unchanged. Use a fresh absolute temporary `ORCHIDESKIT_DATA_DIR` for every UI run.
6. Collect the worker's completion report by Dispatch ID. Check the actual host, agent, revision, commands, results, skips and blockers against the request. Report each platform separately. A launch receipt proves dispatch only. A host probe proves connectivity only.
