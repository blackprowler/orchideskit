# Orchideskit

Local-first orchid collection for Windows 11 and Linux. C# / .NET 10, Avalonia, SQLite.

## Simple Made Easy

- Change one behavior at a time. Prefer plain data and functions to new layers, frameworks or shared mutable state.
- `src/Orchideskit/Orchid.cs` holds immutable data and pure rules. An ID identifies a plant; two plants can share a name.
- `OrchidStore.cs` owns parameterized SQL. Preserve existing collections. Never reset a database to fix a schema mismatch.
- `App.axaml.cs` selects the data directory. `MainWindow.axaml` and its code-behind own presentation and input, not business rules or SQL. Keep blocking I/O off the UI thread.
- Keep paths and APIs portable. Use compiled bindings and check native publishing when changing dependencies.

## Milestone work

- Start with the [active milestone: M1.5 — Desktop experience](docs/milestones/01.5-desktop-experience.md#handoff). Each milestone owns its backlog, decisions and session log. [M1](docs/milestones/01-collection-management.md) is complete; use it for historical decisions and behavior to preserve.
- Before coding, read the requested story, its dependencies, relevant decisions and latest handoff. If asked to continue without a story ID, resume work in progress or choose the first Ready story. If neither exists, follow the active handoff for planning. A planning request is not permission to implement. Clarify unresolved product choices with the user rather than guessing.
- Work only on the agreed scope. Update the story state, verified checkboxes and session log in the same change set. Record decisions with reasons, blockers and the next concrete step so a new session can resume without chat history. Follow the plan's Done criteria and the checks below.

## Required TDD loop

Work on one behavior at a time. Run the full suite before changing code to establish a baseline. Investigate unexpected failures before proceeding.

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
- `desktop-smoke-test` — exercise Avalonia with an isolated collection.
- `sqlite-schema-change` — evolve the schema without losing plants.
