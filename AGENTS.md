# Orchideskit

Local-first orchid collection for Windows 11 and Linux. C# / .NET 10, Avalonia, SQLite.

## Simple Made Easy

- Change one behavior at a time. Prefer plain data and functions to new layers, frameworks or shared mutable state.
- `src/Orchideskit/Orchid.cs` holds immutable data and pure rules. An ID identifies a plant; two plants can share a name.
- `OrchidStore.cs` owns parameterized SQL. Preserve existing collections. Never reset a database to fix a schema mismatch.
- `App.axaml.cs` selects the data directory. `MainWindow.axaml` and its code-behind own presentation and input, not business rules or SQL. Keep blocking I/O off the UI thread.
- Keep paths and APIs portable. Use compiled bindings and check native publishing when changing dependencies.

## Delegation

- In an Orca session on Linux, act as coordinator. Automatically use [orca-delegation](.agents/skills/orca-delegation/SKILL.md) for Windows-native checks (Codex CLI on Windows 11) and requested independent code reviews (Pi on Linux). Run Linux checks locally. Respect explicit user choices of host, agent and scope.
- Our [trusted Windows VM](README.md#orca-on-linux-and-windows) uses Codex CLI in YOLO mode. Verify the actual launch and report any mismatch. Leave host permissions unchanged. Full access never expands the worker's brief.
- The coordinator owns implementation, integration, milestone updates and acceptance. A dispatched worker follows its brief, reports evidence and never delegates further. Standalone sessions can still work directly on their own host.
- Use local subagents when broad searches, independent investigations or lengthy logs would crowd the main context window. Handle other small, targeted tasks directly.
- Give each subagent a focused question and ask for concise findings with file paths and line numbers where useful. Verify key findings and review any edits without repeating the investigation.

## Milestone work

- **Start at the [roadmap’s active milestone](docs/milestones/README.md#active-milestone).** Follow its link to the latest handoff. The roadmap alone identifies the active milestone. If it is missing or ambiguous, ask rather than guessing from file order.
- **Plan each milestone in its own document** under `docs/milestones/`. Include scope, backlog, story IDs and dependencies, observable acceptance checks, Done criteria, completion review, decision log, session log and handoff. Link to earlier decisions by ID instead of copying them.
- **Stay within the agreed scope.** Planning or approving a plan never authorizes implementation. Without a story ID, resume `In progress` or take the first `Ready` story. If neither exists, follow the handoff for planning only. Before coding, read the chosen story, its dependencies, relevant decisions and latest handoff. Clarify unresolved product choices with the user.
- **Keep the plan current.** In the same change set, update story state, check only verified outcomes and append a session entry. Log decisions and scope changes with reasons. Preserve deferred story IDs and record the target milestone or mark it undecided. Update the handoff with blockers and the next concrete step.
- **Review before closing.** When all in-scope stories meet the plan’s Done criteria and the checks below, review the complete workflows and record the results. Resolve blocking gaps before marking the milestone Done. Preserve completed plans, decisions and verification history.
- **Transition through the roadmap.** Update milestone statuses and point the single active link to the next agreed plan’s `#handoff`, or state that none is active. Do not hard-code the current milestone in these rules.

## Required TDD loop

Work on one behavior at a time. Run the full suite before changing code to establish a baseline. Investigate unexpected failures before proceeding.

- **Learn from related fixes.** Check the closest existing implementation, its regression tests and relevant findings in the milestone log. Reuse a proven solution when the same requirement applies.
- **Name what must stay unchanged.** Alongside the intended change, identify the existing behavior or state most at risk. Keep it covered through the change.
- **Verify the test conditions.** Check that the data, action and resulting state actually exercise the requirement. For example, prove the view scrolled away from its starting position before testing that it returns.

1. **Red:** For each feature or bug fix, first write a focused test in `tests/Orchideskit.Tests` (or use an existing failing test). Assert an observable outcome from the requirement, not the current implementation. Run it before changing production code. Confirm the test actually ran and failed for the expected reason. A build error, setup failure or zero matching tests is not red. If it passes, investigate what is missing before implementing anything.
2. **Green:** Make the smallest general production change that satisfies the requirement. Rerun the same test unchanged and confirm it passes.
3. **Refactor:** Clean up only while green. Rerun relevant tests after each edit. Run the full build and unfiltered suite below before moving to the next behavior and after the final code change.

For behavior-preserving refactors, start with passing coverage, adding characterization tests first if needed. For behavior that cannot be automated, explain why and record a reproducible before/after check using the relevant skill. Documentation-only edits need no new application tests.

### When a check fails

- Diagnose the cause. Never delete, skip, weaken or filter out a failing test to get green. Never suppress errors, retry until lucky, hard-code fixture answers or bypass the code under test.
- If a test appears wrong, identify the conflicting requirement before changing it. Preserve all still-valid assertions and explain the correction. If the intended behavior is unclear, stop and ask.
- Rerun the failed check after the fix, then the full suite. If blocked, report the failure and what remains unverified. Do not claim completion.
- In the handoff, name each behavior's test, the observed red failure and green result, and the final build and suite results (including skips). Report only checks actually run.

## Verify from the repository root

- Use `./.dotnet/dotnet` in every shell, not a system SDK. On a fresh checkout or after SDK/lock changes, run `./setup.sh` (Linux) or `./setup.ps1` (Windows PowerShell). No activation required. Never commit `.dotnet/`.
- Run `./.dotnet/dotnet build` and `./.dotnet/dotnet test`. Use `./.dotnet/dotnet test --filter "FullyQualifiedName~TestName"` for focused runs only, never as a substitute for the full suite.
- Restores are locked by default. Never bypass a mismatch just to pass a build. For an intentional SDK or dependency update follow [README.md](README.md#sdk-and-dependencies), review and commit the generated `packages.lock.json` changes. Do not edit lock files manually.
- Never use personal data for testing. Set `ORCHIDESKIT_DATA_DIR` to a new absolute temporary directory before running the UI.
- Report what ran and what could not be verified. Cross-publishing is not a runtime test.

## Local security checks

- After a change set and before committing, run `python3 scripts/security.py` (`python` on Windows). It selects checks from staged, unstaged and untracked paths. Don't run history or network scans on each TDD iteration. Keep the staged Gitleaks hook enabled.
- Before pushing already committed changes, compare to the branch point with `--base <commit>`. Run `--full` before releases, after security policy changes or when the base is uncertain. For scanner changes also run `python3 -B -m unittest discover -s scripts`. See [README.md](README.md#local-security-checks).
- A missing tool, incomplete scan or finding is not a pass. Diagnose, fix and rerun. Don't bypass hooks, suppress results, relax thresholds or add exclusions without explicit human approval. Report the checks run and any gaps; redact secrets.

## Shared skills

Codex, Google Antigravity and Pi use `.agents/skills/<name>/SKILL.md`. Keep a single copy with matching `name` and a task-specific `description` in YAML frontmatter.

- [orchideskit-ui](.agents/skills/orchideskit-ui/SKILL.md) — use when designing, implementing or reviewing Avalonia UI, input, accessibility, copy or branding.
- [desktop-smoke-test](.agents/skills/desktop-smoke-test/SKILL.md) — check startup, persistence and affected UI transitions in an isolated collection.
- `sqlite-schema-change` — evolve the schema without losing plants.
