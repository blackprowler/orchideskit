# Worker cleanup

In every disposable checkout brief, require the worker to report `git rev-parse HEAD`, `git status --short --untracked-files=all` and `git status --short --ignored=matching`. Inspect inside ignored directories for unexpected files, links and junctions. Identify any evidence still needed. Leave checkout removal to the coordinator.

Run these steps automatically on **both hosts** after the last follow-up, including a failed check once the evidence is saved. Record results in the report or handoff first. Keep anything needed for a retry, review or later check, such as the Windows publish for W02d. Honor requests to keep a worker open.

1. Match `worker_done` and `orchestration worker-show --environment local --dispatch "$dispatch"` to the recorded dispatch. Read `orca-ide skills get orchestration --reference references/worker-teardown.md`. A timeout, lost worker or unknown state does not establish completion.
2. Release a settled Orca-owned worker by Dispatch ID with `orca-ide orchestration worker-release --environment local --dispatch "$dispatch" --json` if still open. Inspect the receipt. Leave reused or busy terminals alone.
3. Only remove a disposable verification worktree created by this assignment. Confirm a clean, unlocked checkout at the recorded, already shared revision with only expected generated outputs. Recheck `worktree show` on its recorded host by identity. Require the same project, path and HEAD, no pin or children, and no active or uncertain users in `agent list` and `terminal list`. Never remove a main checkout or use a name pattern, age, or a clean Git status alone.
4. With `host` set to `local` or the paired server ID and `selector` from that host's `address.worktree`, use `orca-ide worktree rm --environment "$host" --worktree "$selector" --json`. Keep branches. Never force removal, delete a checkout by filesystem path or close a whole workspace to clear a blocker.
5. Verify the terminal and worktree inventories on that host. Report what was removed and any retained IDs, paths and reasons. If cleanup is pending, refused or unverifiable, leave the resource in place and record it for follow-up.
