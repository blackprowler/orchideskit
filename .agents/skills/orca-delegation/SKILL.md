---
name: orca-delegation
description: Use as the Linux Orca coordinator to label sessions by role and delegate specs, implementation, verification and smoke checks to local Codex workers, Windows checks to Codex CLI on Windows 11 and requested independent reviews to Pi on Linux.
---

# Delegate from Linux

If Orca supplied Task and Dispatch IDs, follow the dispatch preamble, report through Orca and stop. Never start another worker.

## Split the work

Follow [AGENTS.md](../../../AGENTS.md#delegation) and the user's scope. Start a **fresh** supervised worker per phase. Keep follow-ups and focused checks with that worker. Only small Tier 1 tasks stay with the coordinator.

| Title prefix | Worker | Boundary |
| --- | --- | --- |
| 📋 Specs | Linux Codex | Start before design. Establish a green baseline, draft the Tier 3 proposal if needed, design specs, edit tests and supporting harness only. Run all builds, focused tests and reruns through Red. Report evidence and stop. |
| 🔨 Implementation | Linux Codex | For substantial changes, include approved scope, frozen specs and Red evidence. Make the assigned changes and run focused checks through Green. |
| 🧪 Linux verification | Linux Codex | Run the [full checks](../../../AGENTS.md#verify-from-the-repository-root) on the stable integrated diff or the requested host check. Report results without fixing code. |
| 🖥️ Linux smoke | Linux Codex | Follow [desktop-smoke-test](../desktop-smoke-test/SKILL.md). Report observations and any checks requiring a person. |
| 🪟 Windows verification | Windows 11 Codex CLI | Use the paired VM for host, build, publish and native checks. A Windows mention alone needs no worker. |
| 🔍 Independent review | Linux Pi | Only when requested. Provide the review question and exact stable diff or commit range. Read only. |

Dispatch automatically once the story is authorized. The coordinator records the proposal, reviews the diff and Red evidence, then presents the specs for human approval before implementation. Send corrections back to the Specs worker. Preserve Tier 3 inspection and two-platform verification.

## Check placement

1. Read the compact guide once with `orca-ide skills get orchestration`. For remote work also load `--reference references/placement-and-remote.md`. Follow its CLI selection, placement and recovery instructions. On Linux outside Orca use `orca-ide`. Bare `orca` can start the screen reader.
2. Verify the coordinator with `worktree current --environment local` and `orchestration run-current --environment local`. A null Run ID is fine before the first dispatch. For a different goal than the bound Run, use `orchestration run-create --environment local --objective "<goal>"`. If the workspace or sender is missing, see [Orca setup](../../../README.md#orca-on-linux-and-windows). Never borrow another terminal's handle.
3. Check `agent installed --environment local --json` for the requested Linux agent. Respect explicit host and agent choices.
4. For Windows only, find the paired server with `host list --json` and check its installed agents. Match `projectId` in `project setups --environment local --json` and `project setups --environment <server-id> --json`. Require a ready Git checkout with `hostId: local` on the VM. Each host has its own `repoId`.

## Name the sessions

Put the role first so it stays visible in a narrow sidebar. Append ` — ` and the story ID or a short topic. Apply the label when taking on a new goal. Preserve an explicit user title.

- Use your own `ORCA_TERMINAL_HANDLE` or the current Run's `result.run.coordinator_handle` from `orchestration run-current --environment local --full --json`. Confirm the checkout and handle in `terminal list --environment local --worktree current --json`. Never infer ownership from a name or the selected row.
- For a single-pane tab, set `coordinator` to that handle and run `orca-ide terminal rename --environment local --terminal "$coordinator" --title "🎯 Coordinator — $scope"` with the assigned scope. For a split tab use `terminal set-pane-title` on just your pane. Verify the result. If the target is ambiguous or has no terminal, leave it unchanged and identify the role in the report.
- Pass the role label as `--task-title`. Have each worker apply that label to its own terminal using the same rule. Track results by Run and Dispatch IDs. Leave workspace and host names unchanged.

## Choose the workspace

Use `orchestration worker-start` with a focused spec. Add `--keep-open` when the user wants to inspect the worker after completion.

**Linux**

Use `--agent codex --worktree current` for a fresh session in the same checkout. Use `--agent pi` for requested independent review. For example, set `story` to the authorized story ID and include any additional constraints in the brief.

```sh
orca-ide orchestration worker-start --environment local --agent codex --worktree current \
  --task-title "📋 Specs — $story" \
  --spec "Name your terminal 📋 Specs — $story. Read the handoff, $story, dependencies and decisions. Use bash scripts/scratch.sh for the baseline and all checks. Draft any required Tier 3 proposal, design the specs and edit only tests and harness. Run through Red and report the proposal, changed files, commands, totals and expected failure evidence. Stop before implementation. No delegation or milestone edits.
Placement: this machine (local), Linux spec work."
```

- Confirm the Dispatch ID and separate worker session. If Orca is unavailable and no worker can still be writing, use a fresh local Codex subagent for the same brief unless the user required Orca. Report the route. If neither works, report the blocker. Keep spec edits and test execution out of the coordinator.
- Keep sequential work in `current` to share uncommitted changes. Allow one writer per checkout, including the coordinator. Pause edits during verification and review. Serialize builds and desktop checks that share outputs or a display.
- For concurrent writers, use `--worktree new-child --base-branch <ref>` with all prerequisites committed. Integrate and inspect changes before final verification.

For Windows use `--on <server-id> --agent codex --task-title "🪟 Windows verification — $scope"`. Address remote workers by Dispatch ID. Choose the workspace by task.

**Read-only Windows host check**

- Find the existing checkout in `worktree list --environment <server-id> --json`. Use `worktree show --environment <server-id> --worktree path:<remote-path> --json` and pass the returned `address.worktree` as `--worktree`. Existing workspaces skip setup automatically. Omit `--repo`, `--setup` and branch creation flags.
- Request Windows edition and version, checkout root, full Git HEAD, agent ID, interface and permissions. No edits, setup, build, tests or app launch.

**Windows code check**

- Record the target commit and inspect `git status --short --untracked-files=all`. A separate checkout cannot see local edits. If the revision or relevant changes are unavailable on Windows, report the gap before testing. Do not commit or push to arrange a test.
- Use `--worktree new-child --repo id:<remote-repo-id> --base-branch <shared-ref> --setup skip` to skip automatic Orca workspace scripts. Have the worker verify OS, HEAD and working tree before any setup. Stop on a mismatch. In the fresh checkout run `./setup.ps1` and use `./.dotnet/dotnet`.

## Brief and verify

Give each worker the goal, revision and pending changes, allowed files and actions, relevant skills, acceptance checks and stop condition. Link the specific story and decision IDs. Include relevant AGENTS.md rules if unavailable to the worker. Only spec and implementation workers may edit assigned files. Reserve milestone updates for the coordinator. Use a fresh absolute temporary `ORCHIDESKIT_DATA_DIR` for each UI test.

- Record the host, Dispatch ID, terminal creation receipt, workspace identity and starting commit. Distinguish a disposable verification checkout created for this assignment from an existing workspace. Carry explicit keep requests through follow-ups.
- Include [disposable checks](../../../README.md#disposable-checks) in every test brief, even for an older revision. Use Bash on Linux or Git Bash on Windows. End foreground runs before reporting. If the script is unavailable, create a unique scratch directory, direct temporary outputs there and remove only that directory in an exit trap or PowerShell `finally`. Never link a disposable SDK to another checkout.
- Before leaving a disposable checkout, report `git rev-parse HEAD`, `git status --short --untracked-files=all` and `git status --short --ignored=matching`. Inspect inside ignored directories for unexpected files, links and junctions. Identify any evidence still needed. Leave checkout removal to the coordinator.
- Check the Windows launch receipt for `agent: codex` and `mode: terminal`. A structured chat can also run Codex. Verify permissions separately. If the brief omits the permission preset, look for `permissions: YOLO mode` in `orchestration worker-read --dispatch <dispatch-id> --source terminal` while the worker is open. Report unknowns or mismatches. Do not change host settings or substitute a standalone session.
- Match `worker_done` to the Dispatch ID. Request a short report with host, agent, revision, changed files, commands, totals (including failures and skips), coverage when measured, key failure lines and blockers. Keep verbose logs with the worker. Request specific excerpts only to resolve gaps.
- Inspect edits and actual results before accepting a phase. A successful dispatch can report failing tests. Report each platform separately. A host check leaves application behavior unverified.

## Finish the assignment

Run these steps automatically on **both hosts** after the last follow-up, including a failed check once the evidence is saved. Record results in the report or handoff first. Keep anything needed for a retry, review or later check, such as the Windows publish for W02d. Honor requests to keep a worker open.

1. Match `worker_done` and `orchestration worker-show --environment local --dispatch "$dispatch"` to the recorded dispatch. Read `orca-ide skills get orchestration --reference references/worker-teardown.md`. A timeout, lost worker or unknown state does not establish completion.
2. Release a settled Orca-owned worker by Dispatch ID with `orca-ide orchestration worker-release --environment local --dispatch "$dispatch" --json` if still open. Inspect the receipt. Leave reused or busy terminals alone.
3. Only remove a disposable verification worktree created by this assignment. Confirm a clean, unlocked checkout at the recorded, already shared revision with only expected generated outputs. Recheck `worktree show` on its recorded host by identity. Require the same project, path and HEAD, no pin or children, and no active or uncertain users in `agent list` and `terminal list`. Never remove a main checkout or use a name pattern, age, or a clean Git status alone.
4. With `host` set to `local` or the paired server ID and `selector` from that host's `address.worktree`, use `orca-ide worktree rm --environment "$host" --worktree "$selector" --json`. Keep branches. Never force removal, delete a checkout by filesystem path or close a whole workspace to clear a blocker.
5. Verify the terminal and worktree inventories on that host. Report what was removed and any retained IDs, paths and reasons. If cleanup is pending, refused or unverifiable, leave the resource in place and record it for follow-up.
