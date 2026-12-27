# Orchideskit

A desktop app for tracking a personal orchid collection on Windows 11 and Linux. Add a plant by name; each gets its own ID, even when names match. Data stays on your computer.

Search by name in **My orchids** or **Archive**. Select a row to see that plant’s ID, details, notes and history. Events appear below Notes or beside the profile when there’s room.

In **My orchids**, close the Add row and choose **Select orchids** above Search. Click a row or use the arrow keys and Space. The review shows every checked name and ID even when the search has no matches. **Remove** unchecks one plant and **Undo removal** restores it. **Cancel selection** clears the checks and returns to browsing. This temporary selection doesn’t change any plant or record events.

Choose **Add event** beside the History heading and check the plant’s name and ID. Enter a year, month or full date, use **Calendar** to pick a day, or leave the date blank. The timeline uses the event date even when you record it later. Choose **Edit** beside an event to correct it.

To record a division, save a **Division** event on the mother’s timeline. Choose **Add child** on that event and keep or change the suggested name. You can add several names before saving or return to the same division later. Each child gets its own ID and starts without a purchase price. Follow the dated **Mother** and **Child** links to move between profiles, including archived orchids.

If a save succeeds but the timeline cannot refresh, check access to the collection folder and choose **Reload History**. This reloads the saved events without submitting the change again.

Drag the divider to resize the orchid list, or Tab to **Resize orchid list** and use Left and Right. Home and End take it to its limits. The window remembers its size, position, maximized state and preferred split when you close it.

## Project plan

To resume work, follow the [active milestone on the roadmap](docs/milestones/README.md#active-milestone) to its handoff. Each milestone has its own plan, backlog, decisions and session history. Completed plans document the workflows to preserve.

The [desktop design guide](docs/design/README.md#desktop-direction) records the chosen workspace, the three visual references and the shared design rules.

## Develop

From the repository root, run setup once after cloning and again after SDK or dependency updates:

| Platform | Setup |
| --- | --- |
| Windows 11 (PowerShell) | `./setup.ps1` |
| Linux (Bash, curl, tar) | `./setup.sh` |

Setup installs the exact SDK from `global.json` into `.dotnet/` and restores locked packages into `.dotnet/packages/`. No global SDK, administrator access or shell activation is needed. Use the local executable in either shell:

```sh
./.dotnet/dotnet build
./.dotnet/dotnet run --project src/Orchideskit
```

Linux needs the [.NET system dependencies](https://learn.microsoft.com/dotnet/core/install/linux) and, to run the UI, X11 or XWayland and fontconfig. SQLite is bundled.

The app creates `collection.db` in `%LOCALAPPDATA%\Orchideskit` on Windows or `$XDG_DATA_HOME/Orchideskit` (normally `~/.local/share/Orchideskit`) on Linux. Set `ORCHIDESKIT_DATA_DIR` to an absolute directory to use a separate collection. Window preferences live beside the database in `collection.db-window.json`, not in collection backups.

### Disposable checks

From the repository root, use Bash on Linux or Git Bash on Windows. The first command runs the full test suite. The second runs a focused check.

```bash
bash scripts/scratch.sh
bash scripts/scratch.sh ./.dotnet/dotnet test --filter 'FullyQualifiedName~SmokeCheckTests'
```

From PowerShell with a standard Git for Windows installation, run `& "$env:ProgramFiles\Git\bin\bash.exe" scripts/scratch.sh`.

Each invocation creates its own `artifacts/run.*` directory. [The script](scripts/scratch.sh) directs .NET build outputs, test results and a fresh `ORCHIDESKIT_DATA_DIR` there. It removes that directory when the command exits, including on failure, and returns the command's status. The SDK, package cache, security tools and other runs stay in place. Direct `./.dotnet/dotnet test` still uses the normal incremental build directories.

Run dependent steps together so the build and reports remain available until the last check finishes. For example, on Linux after installing the [security tools](#local-security-checks), run [the repository checks](AGENTS.md#verify-from-the-repository-root) in one directory.

```bash
bash scripts/scratch.sh bash -ec '
  ./.dotnet/dotnet restore --locked-mode
  git diff --check
  python3 -B -m unittest discover -s scripts
  python3 scripts/code_health.py
  ./.dotnet/dotnet format --verify-no-changes --no-restore
  ./.dotnet/dotnet build -warnaserror
  ./.dotnet/dotnet test
  python3 scripts/security.py
'
```

Keep processes in the foreground. Explicit output paths override the defaults, so point temporary files at `"$ArtifactsPath"` inside the command. Save any requested reports or releases elsewhere before exit. After a crash, inspect the specific run before removing it. Never sweep all of `artifacts/`.

## Back up and recover

Open a collection in only one copy of Orchideskit at a time. If another copy has it open, close that copy and restart. The `collection.db-lock` file can remain in the data folder after closing; do not delete it.

From **My orchids** or **Archive**, choose **More → Back up** to save an independent `.db` file. Keep a copy somewhere separate from the computer.

Choose **More → Recover** to open a local backup. Recovery replaces the entire collection, including archived plants and history. It does not merge entries. If you have any plants, Orchideskit asks for confirmation, then saves and checks a safety copy in `Recovery backups` beside `collection.db` before replacing anything. To undo, choose **More → Recover** again and open the safety copy shown after recovery.

If the app reports a **damaged collection** at startup, choose **More → Recover** and confirm the replacement. Orchideskit checks the backup first and keeps the original as `Recovery backups/Damaged-….db` for possible repair. This is not a working undo copy. If the file is a symbolic link or has SQLite journal files, recovery stops rather than risk mixing files. Keep the whole data folder intact, including any `-wal`, `-shm` or `-journal` files.

## SDK and dependencies

- To rebuild the local environment, delete `.dotnet/` and rerun setup. This does not touch the collection. Unset `NUGET_PACKAGES` if it overrides the repository cache.
- Normal restores are locked. If a restore fails unexpectedly, check the project and lock-file changes rather than regenerating the locks.
- For an intentional dependency change, edit the relevant `.csproj`. For an SDK upgrade, change `global.json` and rerun setup to install it. If the new SDK changes implicit packages, the locked restore will stop until you refresh the locks.

Refresh **only for an intentional change**, then review and commit the affected `packages.lock.json` files with it:

```sh
./.dotnet/dotnet restore --force-evaluate -p:RestoreLockedMode=false
./.dotnet/dotnet restore --locked-mode
./.dotnet/dotnet test --no-restore
```

## Native builds

Install the [Native AOT build prerequisites](https://learn.microsoft.com/dotnet/core/deploying/native-aot/#prerequisites). Setup restores both targets; publish the matching one **on the target OS**:

```sh
./.dotnet/dotnet publish src/Orchideskit -c Release -r win-x64 --no-restore -o artifacts/win-x64
./.dotnet/dotnet publish src/Orchideskit -c Release -r linux-x64 --no-restore -o artifacts/linux-x64
```

Keep the executable and native libraries together. No .NET installation is needed on the destination machine.

## Local security checks

After SDK setup, use Python 3 (`python` on Windows) from the root. No GitHub service or account is required to run the checks.

```sh
python3 scripts/security.py                  # changes relative to HEAD, including untracked files
python3 scripts/security.py --base origin/main  # include committed differences from this revision
python3 scripts/security.py --full           # before release and periodically, even on a clean tree
```

| When | Checks |
| --- | --- |
| Each build / restore | SDK Roslyn analyzers / NuGet Audit (direct and transitive; high and critical block restore) |
| Any changed files | Gitleaks on staged content and non-ignored changed working files |
| C# or Avalonia changes | Build with warnings as errors and Semgrep on application and test code |
| Dependency, project or SDK changes | Code checks, forced locked restore with audit and OSV-Scanner on NuGet lock files |
| Workflow changes | Offline zizmor analysis |
| Scanner scripts, hooks, Semgrep rules or `--full` | All checks plus Gitleaks on local Git history |

Install [Gitleaks 8](https://github.com/gitleaks/gitleaks/releases) on `PATH`. After reviewing `.githooks/pre-commit`, enable the fast staged-only check once per clone with `git config --local core.hooksPath .githooks` (check for existing hooks first). This hook does not run network scans or replace the commands above.

For the remaining checks, install [OSV-Scanner 2.7.1](https://github.com/google/osv-scanner/releases/tag/v2.7.1), [zizmor 1.33.1](https://github.com/zizmorcore/zizmor/releases/tag/v1.33.1) and [Semgrep CE 1.189.0](https://pypi.org/project/semgrep/1.189.0/) on `PATH`. Verify release checksums before installation. Alternatively put verified executables in ignored `artifacts/security-tools/` and install Semgrep in an isolated environment there:

```sh
uv venv --python 3.12 artifacts/security-tools/venv
uv pip install --python artifacts/security-tools/venv semgrep==1.189.0
```

Semgrep uses seven local rules (dynamic SQL, TLS validation bypass, BinaryFormatter, SQLite isolation outside `OrchidStore`, blocking UI-thread store I/O, reflection-based JSON serialization and AOT-unsafe runtime reflection), not a remote ruleset. NuGet and OSV need advisory data from external services; OSV queries include package names and versions. Missing tools and failed checks stop the run. Resolve findings and rerun before committing. Test check selection, code-health and CI report validation with `python3 -B -m unittest discover -s scripts` and run `python3 scripts/code_health.py` before committing.

## Pull request checks

The Desktop workflow runs on Linux and Windows: it runs script unit tests and `scripts/code_health.py` (file-size caps and anti-suppression checks), checks formatting (`dotnet format`), treats build, analyzer (`SonarAnalyzer.CSharp` complexity thresholds) and publish warnings as errors, runs the full Release suite, publishes Native AOT and executes the isolated `--smoke-check` against the published binary on both `linux-x64` and `win-x64`. CI rejects skips, fewer than the ratcheted test floor, overall line coverage below 85% and core domain/store (`Orchid`, `OrchidStore`) coverage below 90%. A separate `security` job runs `python3 scripts/security.py --full` with pinned, checksum-verified scanners. Download the TRX and Cobertura reports from the workflow run. Review changes to tests, safeguards and CI explicitly.

To enforce this on `main`, a repository administrator must require pull requests and the `verify (linux-x64)`, `verify (win-x64)` and `security` status checks in a GitHub branch ruleset after their first run. Require independent approval and dismiss stale approvals if another reviewer is available.

## Coding agents

Start Codex, Google Antigravity or Pi at the repository root. See [AGENTS.md](AGENTS.md) for project rules and [.agents/skills](.agents/skills) for shared workflows. Pi discovers project skills in trusted workspaces; run `/reload` after edits.

### Orca on Linux and Windows

Start a fresh Linux coordinator session for each story and ask it to continue by story ID. The [handoff](docs/milestones/README.md#active-milestone) carries the work between sessions. The coordinator reads the relevant sections, handles small tasks directly and uses built-in subagents for broad investigations.

**Look for 🎯 Coordinator** in the sidebar. Give that session your instructions and approvals. For example, `🎯 Coordinator — M1.5-11` can dispatch `📋 Specs — M1.5-11` and later `🔨 Implementation — M1.5-11`. The [role labels](.agents/skills/orca-delegation/SKILL.md#name-the-sessions) identify sessions across workspaces. Host badges such as `Local Linux` identify where work runs. If a title is missing, match the Run's `coordinator_handle` from `orca-ide orchestration run-current --environment local --full --json` in the coordinator's shell to `orca-ide terminal list --environment local --worktree current --json`.

The [delegation rules](AGENTS.md#delegation) call for a fresh local Codex worker for each applicable phase — Tier 2/3 specs and failing tests, substantial implementation, full Linux verification and desktop smoke testing. The coordinator pauses for your spec approval before Tier 2/3 implementation. Workers return concise evidence so long build logs stay in their own sessions. Sequential workers share the checkout, including uncommitted changes. Only one writes at a time.

Requested independent reviews go to Pi on Linux. Windows verification runs through Codex on a [paired Windows 11 VM](https://orca.dev/docs/remote-servers) with its own checkout of the same Git project. Linux workers need only the local setup.

**On Linux**, open an Orca host terminal at the repository root. Start every coding agent through `ctx orchinest <agent>` so it uses the project's sandbox. Check the launcher and checkout first.

```sh
command -v ctx
orca-ide worktree current --environment local
```

If `ctx` is missing, stop and use a host terminal where the launcher is available. A shell already inside `CTX=orchinest` may lack the launcher. If Orca reports that no workspace contains this directory, register the existing checkout once with `orca-ide repo add --environment local --path "$PWD" --kind git`. Launch the coordinator from the same directory.

```sh
ctx orchinest codex
```

Have the coordinator run `orca-ide orchestration run-current --environment local` from its own shell. A null Run ID is normal before the first assignment. If it reports `no_active_sender_terminal`, check whether the sandbox and agent shell preserve `ORCA_TERMINAL_HANDLE`. Never copy another pane's handle or bypass the sandbox.

For each assignment the coordinator creates a fresh Orca terminal with `ctx orchinest codex` or, for independent review, `ctx orchinest pi`. Once the agent is ready, Orca attaches the task to that terminal. This keeps the sandbox launch explicit and gives the worker its own context.

**Check Linux delegation** by asking the coordinator to run the [read-only host check](.agents/skills/orca-delegation/SKILL.md#choose-the-workspace).

> Start a fresh local Codex worker in this checkout through Orca using `ctx orchinest codex`. Keep it open. Report CTX, OS, checkout root, full Git HEAD, agent, Run ID and Dispatch ID. Do not edit files, build, run tests or launch the app.

Look for a separate Codex session named `🧪 Linux verification — Host check` in the same Linux workspace. Confirm the wrapped launch, `CTX=orchinest` and the same checkout and revision as the coordinator. A new assignment gets its own Dispatch ID.

**On Windows**, open the checkout in Orca and sign in to Codex. Under **Settings → Agents**, select **CLI** for Codex. Our trusted VM uses **Agent permissions → Yolo**. This disables Codex's sandbox and approval prompts. Use it only on an isolated machine you trust. The [permission preset](https://orca.dev/docs/settings) can affect other agents and leaves custom launch arguments intact. Start a fresh worker to verify any change.

From Linux, check that the host list includes the paired server and its agents include `codex`. Replace `win11` with the paired server name if it differs.

```sh
orca-ide host list --json
orca-ide agent installed --environment win11 --json
```

**Check Windows delegation** with a separate request.

> Delegate a read-only host check to Codex on win11 in the existing Orchideskit main workspace. Keep the worker open. Report the Windows version, full Git HEAD, agent, interface, permissions, Run ID and Dispatch ID. Do not edit files, build, run tests or launch the app.

In the Windows workspace, look for the Codex terminal and its `permissions: YOLO mode` banner. A Codex chat uses the same coding agent with a different interface. Supervised workers inherit the host's preferences. A standalone `codex --yolo` session only tests that one launch.

After collecting the evidence, the coordinator [closes finished workers and removes disposable verification worktrees](.agents/skills/orca-delegation/SKILL.md#finish-the-assignment) on both hosts. Ask to keep a worker open if you need its terminal or checkout later. To inspect a completed run from Linux, replace the placeholders with the full IDs from the coordinator.

```sh
orca-ide orchestration worker-list --environment local --run '<run-id>'
orca-ide orchestration worker-show --environment local --dispatch '<dispatch-id>'
orca-ide orchestration inbox --environment local --terminal 'run:<run-id>' --full
```

Match the `worker_done` report to the Dispatch ID and check for `state=succeeded` on the intended host. Read the reported results too. A successful host check confirms connectivity and agent identity. Builds, tests and desktop checks are separate tasks.
