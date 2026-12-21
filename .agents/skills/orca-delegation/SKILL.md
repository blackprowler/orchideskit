---
name: orca-delegation
description: Use Orca on Linux to delegate read-only host checks and native verification to Codex CLI on Windows 11, or requested independent code reviews to Pi on Linux.
---

# Delegate from Linux

If Orca supplied Task and Dispatch IDs, follow the dispatch preamble, report through Orca and stop. Never start another worker.

## Choose the scope

- For Windows host checks, Windows builds, runtime tests, desktop smoke tests or Windows publishing checks, dispatch Codex to the paired Windows 11 VM. For a two-platform request, run the Linux portion locally.
- For an independent code review, dispatch Pi on Linux with read-only scope. Include the review question and exact diff or commit range.
- Keep routine investigation and implementation local. A Windows mention in documentation alone needs no worker.

## Check placement

1. Load Orca's installed `orchestration` skill and its `references/placement-and-remote.md` for remote work. Follow its CLI selection, placement and recovery instructions. On Linux outside Orca use `orca-ide`. Bare `orca` can start the screen reader.
2. Verify the coordinator with `worktree current --environment local` and `orchestration run-current`. A null Run ID is fine before the first dispatch. If the workspace or sender is missing, see [Orca setup](../../../README.md#orca-on-linux-and-windows). Never borrow another terminal's handle.
3. Check `agent installed` on the execution host. For Windows, find the paired server with `host list --json`. Match `projectId` in `project setups --environment local --json` and `project setups --environment <server-id> --json`. Require a ready Git checkout with `hostId: local` on the VM. Each host has its own `repoId`. Report missing prerequisites or ask about ambiguous targets. Never silently substitute a host or agent.

## Choose the workspace

Use `orchestration worker-start` with a focused spec. Add `--keep-open` when the user wants to inspect the worker after completion. For Windows use `--on <server-id> --agent codex` and choose the workspace by task.

**Read-only Windows host check**

- Find the existing checkout in `worktree list --environment <server-id> --json`. Use `worktree show --environment <server-id> --worktree path:<remote-path> --json` and pass the returned `address.worktree` as `--worktree`. Existing workspaces skip setup automatically. Omit `--repo`, `--setup` and branch creation flags.
- Request Windows edition and version, checkout root, full Git HEAD, agent ID, interface and permissions. No edits, setup, build, tests or app launch.

**Windows code check**

- Record the target commit and inspect `git status --short --untracked-files=all`. A separate checkout cannot see local edits. If the revision or relevant changes are unavailable on Windows, report the gap before testing. Do not commit or push to arrange a test.
- Use `--worktree new-child --repo id:<remote-repo-id> --base-branch <shared-ref> --setup skip` to skip automatic Orca workspace scripts. Have the worker verify OS, HEAD and working tree before any setup. Stop on a mismatch. In the fresh checkout run `./setup.ps1` and use `./.dotnet/dotnet`.

**Independent review on Linux**

Use `--environment local --agent pi --worktree current` and keep the diff stable.

## Brief and verify

Include the relevant AGENTS.md rules in the brief, especially if the worker lacks these instructions. Specify allowed actions, expected results and any relevant skills. Keep source and milestone files unchanged. Use a fresh absolute temporary `ORCHIDESKIT_DATA_DIR` for every UI run.

- Check the Windows launch receipt for `agent: codex` and `mode: terminal`. A structured chat can also run Codex. Verify permissions separately. If the brief omits the permission preset, look for `permissions: YOLO mode` in `orchestration worker-read --dispatch <dispatch-id> --source terminal` while the worker is open. Report unknowns or mismatches. Do not change host settings or substitute a standalone session.
- Collect the `worker_done` report matching the Dispatch ID. Check the actual host, agent, revision, commands, results, skips and blockers against the brief. Report each platform separately. A launch receipt proves dispatch only. A host check leaves application behavior unverified.
