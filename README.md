# Orchideskit

A desktop app for tracking a personal orchid collection on Windows 11 and Linux. Add a plant by name; each gets its own ID, even when names match. Data stays on your computer.

Search by name in **My orchids** or **Archive**. Select a row to see that plant’s ID, details, notes and history. Events appear below Notes or beside the profile when there’s room.

Choose **Add photos** on the profile to select JPEG, PNG or WebP files from disk. Check the plant’s name and ID, then review the pictures. You can accept a suggested capture date, enter a year, month or full date, or leave it blank. Add a caption if you like. Unreadable files are listed by name. Repeats are skipped unless you choose **Add anyway** for each copy.

The first picture you accept becomes the main photo. Adding more leaves that choice in place. Choose **View photos** on an active or archived profile to open the diary on the newest picture. Undated pictures come last.

Select a date or use Left and Right to browse. With several pictures, choose **Gallery for profile photos** to see a grid. Click a picture or use the arrow keys and Enter to open it. Browsing leaves the main photo unchanged.

Use **+** and **−** to zoom. Drag the picture or hold Shift and use the arrow keys to pan. Choose **Fit to window** or press **0** to see the whole picture again. **Open original** shows the stored, full-resolution picture without crop or rotation edits. **Back to preview** returns to the same photo.

Choose **Full screen**, double-click the picture or press **F**. Press **F** again to return. Escape leaves full screen first, then the original if open, then the diary.

The actions below the picture apply to the selected photo in both views. Use **Set as main photo** to change the profile picture or **Edit photo** to change the date or caption. **Back to profile** returns to the same orchid.

**Replace photo** keeps the date, caption, position and main choice. It resets the crop and rotation. **Remove photo** asks for confirmation and permanently removes the picture and its edits from the diary. If you remove the main photo, the next picture takes its place, wrapping to the first at the end. An empty profile shows a sprout.

Both actions leave your source files and earlier backups untouched. Profile photos stay separate from History. If a save succeeds but the pictures don’t appear, choose **Reload photos**. If the app warns that private copies may remain, reopen the collection to retry cleanup. The app keeps files it can’t safely identify.

In **My orchids**, close the Add row and choose **Select orchids** above Search. Click a row or use the arrow keys and Space. The review shows every checked name and ID even when the search has no matches. **Remove** unchecks one plant and **Undo removal** restores it. **Cancel selection** clears the checks and returns to browsing.

To record one event for several plants, check their IDs and choose **Add event to 3 orchids**. The count follows your selection. Enter the shared details once. Choose **Add photos** beside each orchid’s name and ID. You can give each orchid different pictures or leave it without photos.

Removing a recipient drops only that orchid’s draft. **Cancel** returns to the original checks. Choose **Save to 3 orchids** to save every event and its photos together. If an import fails, correct the problem and retry the same draft. Expand the confirmation in History to review the saved names and IDs.

Choose **Add event** beside the History heading and check the plant’s name and ID. Enter a year, month or full date, use **Calendar** to pick a day, or leave the date blank. The timeline uses the event date even when you record it later. Choose **Edit** beside an event to correct it.

For one orchid, choose **Add photos** below the event note. Review the files and optional captions. **Remove from draft** leaves the source file alone. **Save changes** saves the event and its photos together. If a file changed after review, remove it from the draft and select it again.

To add more pictures later, use **Add photos** on the event in History, including in Archive. Check the event number when entries look alike. **Edit captions** changes the pictures’ captions without changing the note. Event photos follow the event date and stay separate from the profile album.

To correct a picture, choose **Manage photos** on its event in History. Select a picture with the mouse or the arrow keys.

- **Move photo** lists other events on this orchid. Check the event number and date, choose the destination and select **Move**. The picture keeps its caption and edits and takes the destination’s date.
- **Replace photo** lets you review one file. The replacement keeps the position and caption and starts without the old crop or rotation.
- **Remove photo** permanently deletes the selected picture and its edits from the collection. The event stays in History, even when the last picture goes. Your source file and earlier backups stay untouched.

Each change returns you to the original event. To hide a whole event and its remaining pictures together, remove the event in **Activity**. Restoring it brings those pictures back.

Choose **Pest control** to record a treatment for one orchid or a selection. You can add a note about what you used. Only **Fertilizing** has a separate fertilizer field.

Open **Activity** to find entries by recording time, newest first. **Review entries** takes you straight to a save. Expand a group with **Show entries** or Enter. Click an entry, or press Tab from the group and use the arrow keys to select a plant by name and ID. Choose **View orchid** to inspect its profile and History. Choose **Activity** again to return to the same entry.

To correct one entry in Activity, choose **Edit**, then **Preview changes**. Use **Back** to revise the draft, **Cancel** to discard it or **Apply changes** to update the same event in History. Changing its date moves it in History and keeps it with the original save in Activity. If the change was saved but the list couldn’t refresh, choose **Reload Activity**.

To remove several events, choose **Activity → Select entries**. Check whole groups or individual entries, then choose **Remove entries** to review them. A division with linked children blocks the whole selection, even if the children are archived. Choose **Cancel** and uncheck that division to continue.

Removed events disappear from Activity and History. To bring any of them back, open **Activity → Recently removed**, choose **Select removed entries**, check the ones you want and choose **Restore entries**. They return to their original groups. Removing or restoring events leaves each orchid’s archive status unchanged.

To record a division, save a **Division** event for one or more mothers. On each mother’s timeline, choose **Add child** on her division and keep or change the suggested name. You can add several names before saving or return to the same division later. Each child gets its own ID and starts without a purchase price. Follow the dated **Mother** and **Child** links to move between profiles, including archived orchids.

If a save succeeds but the timeline cannot refresh, check access to the collection folder and choose **Reload History**. This reloads the saved events without submitting the change again.

Drag the divider to resize the orchid list, or Tab to **Resize orchid list** and use Left and Right. Home and End take it to its limits. The window remembers its size, position, maximized state and preferred split when you close it.

## Project plan

Each milestone has its own plan, backlog, decisions and session history. The [active milestone on the roadmap](docs/milestones/README.md#active-milestone) links to the current handoff.

The [desktop design guide](docs/design/README.md#desktop-direction) records the chosen workspace, the three visual references and the shared design rules.

### Start a story

Say **“Implement”** to start an agreed story or **“Continue”** to resume authorized work. The coordinator handles tests, implementation, technical review, verification and the handoff. **“Plan”** and plan approval alone stop before implementation. Say **“Verify”** for a separate check.

You decide new product behavior, significant architecture, data protection and UI/UX choices. The coordinator groups open questions, shows meaningful interface changes in the running app and brings you the milestone for acceptance. [Reviewed changes are committed locally](AGENTS.md#decisions-and-commits) once checks pass. **“Commit and sync”** also authorizes the push and synchronization of the paired Windows checkout.

To inspect the same material manually, run these examples from the repository root. On Windows use `python`.

```sh
python3 scripts/brief.py
python3 scripts/brief.py M2-00a context
python3 scripts/brief.py M2-00a checks D117 D129
```

The first command follows the roadmap to the live handoff. Use `STORY context` for one development story. It prints the backlog row with state and prerequisites, acceptance criteria, selected shared checks, decisions and a separate active milestone handoff. That handoff may concern another story. Follow the links for the design, source and related specs as needed.

The last command shows how to request excerpts explicitly. `checks` includes **all** shared checks. Use individual IDs for a group overview or specific decisions.

The coordinator records the phase, approved scope or pending decision, changed paths, last verified result and next step before a review pause. A fresh chat can resume from that handoff.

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

From the repository root, use Bash on Linux or Git Bash on Windows. The first command runs the full test suite. The second combines related filters in one build and test run. Keep the filter quoted and confirm each group ran. Separate cases that need different environments or isolation.

```bash
bash scripts/scratch.sh
bash scripts/scratch.sh ./.dotnet/dotnet test --filter 'FullyQualifiedName~SmokeCheckTests|FullyQualifiedName~ArchitectureTests'
```

From PowerShell with a standard Git for Windows installation, run `& "$env:ProgramFiles\Git\bin\bash.exe" scripts/scratch.sh`.

Each invocation creates its own `artifacts/run.*` directory. [The script](scripts/scratch.sh) directs .NET build outputs, test results and a fresh `ORCHIDESKIT_DATA_DIR` there. It removes that directory when the command exits, including on failure, and returns the command's status. The SDK, package cache, security tools and other runs stay in place. Direct `./.dotnet/dotnet test` still uses the normal incremental build directories.

Keep processes in the foreground. Explicit output paths override the defaults, so point temporary files at `"$ArtifactsPath"` inside the command. Save any requested reports or releases elsewhere before exit. After a crash, inspect the specific run before removing it. Never sweep all of `artifacts/`.

### Full verification

On Linux with the [security tools](#local-security-checks) installed, run the complete local checks from the repository root in one disposable directory.

```bash
bash scripts/scratch.sh verify
```

This stops at the first failing step and returns its status. The short report includes test totals and line coverage using the same discovery, skip and coverage checks as CI. Use `bash scripts/scratch.sh verify --verbose` when you need full diagnostics. Focused runs establish Red and guide iteration. Final Green requires full verification. Zero matches, a failed build or a setup error never demonstrate Red.

For the manual checks in Git Bash on Windows, use the following sequence. On Linux replace `python` with `python3`. The [Linux command](scripts/verify.sh) also collects coverage and validates the reports.

```bash
bash scripts/scratch.sh bash -ec '
  ./.dotnet/dotnet restore --locked-mode
  git diff --check
  python -B -m unittest discover -s scripts
  python scripts/code_health.py
  ./.dotnet/dotnet format --verify-no-changes --no-restore
  ./.dotnet/dotnet build -warnaserror --no-restore
  ./.dotnet/dotnet test --no-build
  python scripts/security.py
'
```

Before milestone or release sign-off also build with `-c Release`. Run [security checks](#local-security-checks) with `--base <commit>` before pushing committed changes and `--full` before a release or changes to scanners or policy. Keep the staged Gitleaks hook enabled. Run the applicable [native checks](.agents/skills/desktop-smoke-test/SKILL.md) separately.

## Back up and recover

Open a collection in only one copy of Orchideskit at a time. If another copy has it open, close that copy and restart. The `collection.db-lock` file can remain in the data folder after closing; do not delete it.

From **My orchids** or **Archive**, choose **More → Back up** to save a portable `.zip` file. Leave **Include photos** checked to keep all originals, captions and edits, including pictures of archived orchids and removed events. Previews rebuild locally. Clearing the checkbox saves plants and history with empty albums. Keep a copy on another device.

If you try to close Orchideskit during a backup, the window stays open and explains why. On Linux, the **Replace file?** dialog can block the close request before the explanation appears. Choose **Replace** or **Cancel** first. Wait for the result, then close the window again. If the backup fails, you can choose another destination and retry.

If Orchideskit crashes during backup, it may leave a file named `.orchideskit-….part` beside the destination or a database in the temporary folder. These files can contain photos or notes. Retrying leaves them in place. Keep them private and confirm which files belong to the interrupted backup before cleaning them up manually.

Opening an older supported collection upgrades it to database version 13. Keep a backup from before the upgrade if you need to use an earlier release. Recovering an older backup leaves the backup file unchanged.

If Orchideskit reports an **unsupported collection version**, use a release that supports that version. If it reports **invalid data**, keep the original data folder intact and get help checking a copy. Both messages leave the collection closed. Changing folder permissions will not resolve either problem.

Choose **More → Recover** and select the ZIP directly or an older photo-free `.db` backup. Recovery replaces the entire collection, including archived plants and history. Check the file and photo choice before confirming. A photo-free backup clears both albums and all main pictures, even when plant IDs match.

If your current collection has plants, Orchideskit saves and verifies a full ZIP safety copy in `Recovery backups` beside `collection.db` before replacement. To undo, choose **More → Recover** again and open the safety copy shown after recovery. If verification fails, check the backup, originals, folder access and free space before retrying.

If the app reports a **damaged collection** at startup or a **missing original** during recovery, read the separate warning carefully. **Verified undo is unavailable.** Cancel if you want to locate a missing original first. If you confirm, Orchideskit must preserve the database and all surviving files for repair before replacement. Keep the displayed `Damaged-….db` or `Incomplete-….db` together with its matching `.files` folder. Links or SQLite journals can block damaged collection recovery. Keep the whole data folder intact, including any `-wal`, `-shm` or `-journal` files.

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

During [full verification](#full-verification), ordinary code scans [reuse the build](docs/verification.md) from the same run after tests and coverage pass. Standalone and pre-push scans still build when code checks apply. A forced restore always requires a new build.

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

### Milestone maintenance

Keep one plan per milestone under [docs/milestones](docs/milestones/). Include scope, backlog with stable story IDs and dependencies, observable acceptance checks, Done criteria, completion review, decision log, session log and handoff. Link earlier decisions by ID. Preserve deferred IDs and completed history.

For `context`, give each shared check a stable ID on its own bullet, such as `- C01 Keep keyboard focus.` Within each story, start separate lines with `Decisions D117, D129.` and `Checks C01, C02.` Use `none.` for an empty list. List only applicable IDs in reading order. An optional line such as `References [Design](../design/README.md), [Source](../../src/Orchideskit/App.axaml.cs).` lists local files relative to the plan. The command checks that files exist and leaves their contents and anchors for the reader. Fix missing or ambiguous references before relying on the brief.

At integration the coordinator updates story state, verified outcomes, decisions and the session log. Keep evidence under a separate heading with the story ID. Record spec names, observed Red and Green, exact final build, passed/failed/skipped counts, coverage when measured, native checks and outstanding gaps. Link to it once. Keep `## Handoff` last and reserve it for the next action, relevant IDs, approval state and blockers. Keep it independent of the number of completed stories.

Once all in-scope stories meet the Done criteria and verification checks, review entire workflows and record the results before moving the roadmap’s single active link.

### Review safeguards

When review or native testing reveals a recurring defect, prefer a deterministic rule in `.editorconfig`, `SonarLint.xml`, `.semgrep/csharp.yml`, `ArchitectureTests.cs` or `scripts/code_health.py`. Capture behavioral contracts in a readable spec under `Specs/`. Update a [shared skill](.agents/skills/) only for judgment that cannot be automated. Keep one `.agents/skills/<name>/SKILL.md` per skill with a matching YAML name and task-specific description.

Leave legacy tests in place until the affected module changes. To retire or consolidate brittle visual-tree, color or temporary-dialog tests, cover every still-valid requirement with a readable spec, `ThemeContrastSpecs` or a deterministic guardrail, or retire the UI itself. List each `Retired test → Replaced by` in the PR’s **Review of safeguards** and lower legacy ceilings in `scripts/code_health.py` as files shrink. Preserve approved specs and confirm requirement conflicts first.

### Orca on Linux and Windows

The Linux coordinator [resumes work automatically](#start-a-story) when asked to continue. A fresh session at a story boundary keeps the conversation short. Story IDs are optional.

**Look for 🎯 Coordinator** in the sidebar. The [project defaults](.codex/config.toml) use Astra 6.3 High. The coordinator [selects the model and effort](.agents/skills/orca-delegation/SKILL.md#choose-the-model) for each assignment.

| Model | Work |
| --- | --- |
| Astra 6.3 High, Extra High for complex design or Tier 3 | Spec design, writing tests, implementation and diagnosis |
| Astra 6.3 Extra High | On-demand Architect and UI/UX Designer |
| Terra 6.1 High | Finding documentation, summarizing logs, running builds, tests and desktop smoke checks, authorized Git commits, pushes and syncs |

The coordinator brings in [specialists](AGENTS.md#specialist-roles) when a decision needs their expertise, including during initial scoping and proofs of concept. The **Architect** explains how the pieces fit together and what could go wrong. The **UI/UX Designer** shows how a task will work and checks significant changes against the running app. You get one recommendation that explains any important disagreement.

For an authorized Tier 2/3 story, 📋 Specs starts first and incorporates relevant specialist advice. The coordinator [reuses a matching full Green](AGENTS.md#required-tdd-loop) or asks Terra to establish the baseline before edits. Terra runs focused Red. The coordinator checks the failures against agreed behavior and dispatches 🔨 Implementation. Terra verifies the integrated fix. Workers share the checkout sequentially, report concise results and keep logs local.

Pi on Linux independently reviews every Tier 3 change and other work on request. Windows verification runs through Codex on a [paired Windows 11 VM](https://orca.dev/docs/remote-servers) with its own checkout of the same Git project. Linux workers need only the local setup.

**On both trusted hosts**, use **Settings → Agents → Agent permissions → Yolo**. This disables Codex's sandbox and approval prompts. The [permission preset](https://orca.dev/docs/settings) can affect other agents and leaves custom launch arguments intact. Verify each fresh Codex launch. The [project review requirements](AGENTS.md#required-tdd-loop) still apply.

**On Linux**, check the checkout and installed agents from the repository root.

```sh
orca-ide worktree current --environment local
orca-ide agent installed --environment local --json
```

If Orca reports that no workspace contains this directory, register the existing checkout once with `orca-ide repo add --environment local --path "$PWD" --kind git`. Launch the coordinator from the same directory.

```sh
orca-ide agent launch --environment local --agent codex --model gpt-6.3-astra --effort high --surface terminal --focus
```

Have the coordinator run `orca-ide orchestration run-current --environment local` in its own shell. A null Run ID is normal before the first assignment. If Orca reports `no_active_sender_terminal`, check that the shell preserves `ORCA_TERMINAL_HANDLE`. Never copy another pane's handle.

**Check Linux delegation** with a read-only request.

> Start a fresh local Codex worker in this checkout through Orca. Keep it open. Report the OS, checkout root, full Git HEAD, agent, Run ID and Dispatch ID. Do not edit files, build, run tests or launch the app.

Confirm a separate Codex session and Dispatch ID in the same workspace at the same revision. Check the receipt for `gpt-6.1-terra` and `high`, then [verify YOLO](.agents/skills/orca-delegation/SKILL.md#choose-the-model) for that session.

**On Windows**, open the checkout in Orca and sign in to Codex. Under **Settings → Agents**, select **CLI** for Codex.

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
