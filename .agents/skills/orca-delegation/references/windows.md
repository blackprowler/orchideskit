# Windows placement and verification

Read `orca-ide skills get orchestration --reference references/placement-and-remote.md`. Follow its placement and recovery instructions.

Find the paired server with `host list --json` and check its installed agents. Match `projectId` in `project setups --environment local --json` and `project setups --environment <server-id> --json`. Require a ready Git checkout with `hostId: local` on the VM. Each host has its own `repoId`.

For Windows checks use `--on <server-id> --agent codex --model gpt-6.1-terra --effort high --task-title "🪟 Windows verification — $scope"`. Repeat both model and effort on retries. Address remote workers by Dispatch ID. Choose the workspace by task.

**Read-only Windows host check**

- Find the existing checkout in `worktree list --environment <server-id> --json`. Use `worktree show --environment <server-id> --worktree path:<remote-path> --json` and pass the returned `address.worktree` as `--worktree`. Existing workspaces skip setup automatically. Omit `--repo`, `--setup` and branch creation flags.
- Request Windows edition and version, checkout root, full Git HEAD, agent ID, interface and permissions. No edits, setup, build, tests or app launch.

**Windows code check**

- Record the target commit and inspect `git status --short --untracked-files=all`. A separate checkout cannot see local edits. If the revision or relevant changes are unavailable on Windows, report the gap before testing. Do not commit or push to arrange a test.
- Use `--worktree new-child --repo id:<remote-repo-id> --base-branch <shared-ref> --setup skip` to skip automatic Orca workspace scripts. Have the worker verify OS, HEAD and working tree before any setup. Stop on a mismatch. In the fresh checkout run `./setup.ps1` and use `./.dotnet/dotnet`.

## Verify the launch and checkout

- Match agent, model, effort and `mode: terminal` in the launch receipt. Check `permissions: YOLO mode` separately in `orchestration worker-read --dispatch <dispatch-id> --source terminal` while the worker is open. Report unknowns or mismatches. Keep the VM settings and scope unchanged.

Follow [cleanup](cleanup.md) on both hosts.
