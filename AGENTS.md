# Orchideskit

Local-first orchid collection for Windows 11 and Linux. C# / .NET 10, Avalonia, SQLite.

## Simple Made Easy

- Prefer plain data, pure functions and focused Avalonia controls over new layers, frameworks, mock frameworks or shared mutable state.
- `src/Orchideskit/Orchid.cs` holds immutable data and pure rules — no Avalonia, SQLite, I/O or system clock access. An ID identifies a plant; two plants can share a name.
- `OrchidStore*.cs` owns all parameterized SQL, migrations and transactions. Preserve existing collections. Never reset a database to fix a schema mismatch.
- `App.axaml.cs` selects the data directory and locks the collection. Views (`MainWindow*.cs`, dialogs and `*.axaml`) own presentation and input, not business rules or SQL. Keep blocking store and file I/O off the UI thread via `Task.Run`.
- Keep paths and APIs portable, bindings compiled, JSON source-generated, and verify Native AOT publishing and `--smoke-check` when changing dependencies or serialization.
- Formatting, analyzer/complexity thresholds, file-size budgets, architectural boundaries and security rules are enforced deterministically (`Directory.Build.props`, `.editorconfig`, `SonarLint.xml`, `ArchitectureTests.cs`, `scripts/code_health.py`, `.semgrep/csharp.yml`, `scripts/security.py`). Never bypass them.

## Delegation

- **Dispatched workers** follow only their brief, report evidence and stop. Never delegate further or edit milestone handoffs. The routing below applies to coordinators. Respect explicit user choices of host, agent and scope.
- **In Orca on Linux**, automatically use [orca-delegation](.agents/skills/orca-delegation/SKILL.md). For an authorized Tier 2/3 story, dispatch a fresh local Codex Specs worker immediately, before the baseline or design. That worker owns the baseline, Tier 3 proposal, spec design, test harness edits and every build and test through Red. No separate permission is needed to start or rerun checks.
- Give substantial implementation, full Linux verification and desktop smoke testing fresh Codex workers of their own. Keep focused checks with the worker doing the edits. The coordinator may handle small Tier 1 tasks directly.
- **Name Orca sessions automatically.** At the start of each assignment, label your confirmed coordinator terminal `🎯 Coordinator — <story ID or topic>`. Give each worker terminal and task a matching [role and scope](.agents/skills/orca-delegation/SKILL.md#name-the-sessions). Keep workspace names and user-chosen titles intact.
- **Clean up automatically on Linux and Windows.** After recording the result and finishing follow-ups, [release each worker and remove its disposable verification worktree](.agents/skills/orca-delegation/SKILL.md#finish-the-assignment) before reporting back. Keep the coordinator, both main checkouts, user-requested sessions, work still under review and anything of uncertain ownership. Report retained resources and why.
- The coordinator owns decisions, human approval gates, integration, milestone updates and acceptance. Review the diff and reported Red evidence without repeating the tests. **Wait for human spec approval before dispatching Tier 2/3 implementation.** Allow one writer per checkout. Verify the integrated diff with edits paused.
- Delegate Windows-native checks to Codex CLI on Windows 11 and requested independent reviews to Pi on Linux.
- Our [trusted Windows VM](README.md#orca-on-linux-and-windows) uses Codex CLI in YOLO mode. Verify the actual launch and report any mismatch. Leave host permissions unchanged. Full access never expands the worker's brief.
- Use built-in subagents for broad searches, independent investigations and lengthy log analysis. Give each a focused question. Ask all workers for concise findings, file and line references, check results and blockers. Verify key findings and edits without replaying whole investigations or logs.

## Milestone work

- **Start at the [roadmap’s active milestone](docs/milestones/README.md#active-milestone).** Follow its link to the latest handoff. The roadmap alone identifies the active milestone. If it is missing or ambiguous, ask rather than guessing from file order.
- Prefer a fresh coordinator session per story. Read the handoff, assigned story and acceptance checks, dependencies and referenced decisions by heading or ID. Consult historical logs only for specific gaps. Leave enough in the handoff to resume without the previous conversation.
- **Plan each milestone in its own document** under `docs/milestones/`. Include scope, backlog, story IDs and dependencies, observable acceptance checks, Done criteria, completion review, decision log, session log and handoff. Link to earlier decisions by ID instead of copying them.
- **Stay within the agreed scope.** Planning or approving a plan never authorizes implementation. Without a story ID, resume `In progress` or take the first `Ready` story. If neither exists, follow the handoff for planning only. Before coding, read the chosen story, its dependencies, relevant decisions and latest handoff. Clarify unresolved product choices with the user.
- **Keep plans current without merge conflicts.** The coordinator updates story state, checked outcomes, decisions and `#handoff` at integration time rather than editing tail logs concurrently across parallel feature branches. Preserve deferred story IDs and completed history.
- **Review before closing.** When all in-scope stories meet the plan’s Done criteria and verification checks, review complete workflows and record results. Transition through the roadmap’s single active link.

<a id="required-tdd-loop"></a>

## Agentic Specification Workflow (Uncertainty-Tiered)

Match ceremony to risk. Before editing code, establish a green baseline (`./.dotnet/dotnet test`) and classify the task:

| Tier | When to use | Workflow & review gate |
| --- | --- | --- |
| **Tier 1 — Low risk / Mechanical** | Docs, formatting, lint/guardrail additions, isolated bug with clear reproduction, single pure-logic rule. | Write or update a focused pure-domain or boundary test (confirm Red → Green), implement cleanly, run full verification, single review. |
| **Tier 2 — Standard feature / Story** | New user workflow, UI view or store query with agreed acceptance criteria (e.g., M1.5-09, M1.5-10, M1.5-17). | **1. Spec Gate (Test-First Human Review):** Draft readable high-level boundary tests in `tests/Orchideskit.Tests/Specs/` (SQLite/persistence contracts, pure domain specs, and workflow specs via `CollectionAppDriver`) covering happy paths, negative cases, error recovery and what must stay unchanged. Run them to prove **Red** for the expected behavioral gap. **Pause for human review and approval of the spec tests.**<br>**2. Autonomous Implementation:** Once approved, implement freely within automated guardrails until green, run full verification and applicable native smoke checks, then submit for risk-focused review. |
| **Tier 3 — High risk / High uncertainty** | SQLite schema migrations, backup/recovery or locking logic, OS-specific focus/accessibility/windowing, async UI lifecycle changes, Native AOT/dependency/CI/security changes. | Short design/decision proposal (`Dxx`) → **Spec Gate** (including migration, rollback and failure-mode tests) → implementation → **mandatory line-by-line human inspection**, independent review when requested, and native two-platform verification. Never relax code inspection on Tier 3. |

### Strict Red-Before-Green & Zero Test-Tampering Rules

- **Verify Red:** Every behavioral change starts with an executable high-level or pure-domain test that runs and fails for the expected requirement gap. A build error, setup failure or zero matching tests is not Red.
- **Freeze Approved Specs:** Once a spec test is approved (or already passing on `main`), never delete, skip, weaken, widen tolerances, hard-code fixture answers or bypass code under test to get green.
- **When a Check Fails:** Diagnose the root cause. If an existing test conflicts with a new requirement, name the conflicting requirement, preserve all still-valid assertions and confirm with the user before changing it. If blocked, report the failure and what remains unverified; never claim completion.
- **No Guardrail Suppression:** Never add `#pragma warning disable`, `[SuppressMessage]`, `// nosem`, `[Fact(Skip = ...)]`, coverage exclusions, or hook/lock bypasses without explicit human approval and a recorded reason.
- **Keep Handoffs Verifiable:** Name the spec/regression tests, the observed Red failure and Green result, and exact final build, suite (passed/failed/skipped), coverage and native check outcomes. Report only checks actually run.

### Turning Review Feedback into Automated Rules

When human review or native testing reveals a recurring defect or architectural smell, do not leave the lesson only in prose:

1. Prefer promoting it to a **deterministic guardrail** (`.editorconfig`, `SonarLint.xml`, `.semgrep/csharp.yml`, `ArchitectureTests.cs`, or `scripts/code_health.py`).
2. If behavioral or contractual, capture it in a **readable high-level spec** (`Specs/Workflows/`, `Specs/Persistence/`, `Specs/Domain/`, or `Specs/AccessibilityAndLayout/`).
3. Update a shared skill (`.agents/skills/<name>/SKILL.md`) only when judgment cannot be automated (such as visual composition or screen-reader ergonomics).

### Opportunistic Pruning of Legacy Brittle Tests

Do not blindly delete legacy tests upfront. When modifying a module with brittle visual-tree, hardcoded-hex or temporary-dialog tests (such as `CollectionWindow*Tests.cs`), consolidate or retire affected legacy tests **only** when:

1. Every still-valid user-visible requirement is covered by a readable spec in `Specs/`, centralized `ThemeContrastSpecs`, or a deterministic guardrail (or the legacy UI surface itself is being retired, e.g. M1.5-17).
2. Each retired or consolidated test is explicitly listed in the PR’s `## Review of safeguards` section with its replacement (`Retired test → Replaced by`).
3. Legacy ceilings in `scripts/code_health.py` are ratcheted down as files shrink.

## Verify from the repository root

- Use `./.dotnet/dotnet` in every shell, not a system SDK. On a fresh checkout or after SDK/lock changes, run `./setup.sh` (Linux) or `./setup.ps1` (Windows PowerShell). Never commit `.dotnet/`.
- Run disposable checks, including the baseline, Red and full suite, through [`bash scripts/scratch.sh`](README.md#disposable-checks) on Linux and Windows (Git Bash). With no arguments this runs `./.dotnet/dotnet test`. For dependent commands use one foreground script inside the wrapper, starting with a locked restore before any `--no-restore` step. Keep temporary publishes, coverage, logs and captures inside `$ArtifactsPath`. Read the results and save requested evidence before exit. Keep intentional deliverables outside it.
- Run full verification before finishing any code change:
  - `git diff --check`
  - `python3 -B -m unittest discover -s scripts` (`python` on Windows)
  - `python3 scripts/code_health.py`
  - `./.dotnet/dotnet format --verify-no-changes --no-restore`
  - `./.dotnet/dotnet build -warnaserror` (and Release `-c Release` before milestone/release sign-off)
  - `./.dotnet/dotnet test` (use `--filter "FullyQualifiedName~TestName"` for iteration only, never as a substitute for the full unfiltered suite)
  - `python3 scripts/security.py` (compares working tree to `HEAD`; run `--base <commit>` before pushing committed changes, `--full` before releases or scanner/policy changes; keep the staged Gitleaks hook enabled)
- For Native AOT, startup, dependency or serialization changes, publish for the current OS and run the isolated `--smoke-check` against a fresh temporary `ORCHIDESKIT_DATA_DIR`.
- Restores are locked by default. Never bypass a mismatch just to pass a build. Follow [README.md](README.md#sdk-and-dependencies) for intentional SDK or dependency updates, review and commit generated `packages.lock.json` changes, and never edit lock files manually.
- Never use personal data for testing. Always set `ORCHIDESKIT_DATA_DIR` to a new absolute temporary directory before running the UI or `--smoke-check`.
- Report what ran and what could not be verified. Cross-publishing is not a runtime test.

## Shared skills

Codex, Google Antigravity and Pi use `.agents/skills/<name>/SKILL.md`. Keep a single copy with matching `name` and a task-specific `description` in YAML frontmatter.

- [orchideskit-ui](.agents/skills/orchideskit-ui/SKILL.md) — Avalonia desktop UI design, accessibility, keyboard/focus behavior, copy and branding.
- [desktop-smoke-test](.agents/skills/desktop-smoke-test/SKILL.md) — Native startup, persistence and UI checks in an isolated collection.
- [sqlite-schema-change](.agents/skills/sqlite-schema-change/SKILL.md) — Data-preserving SQLite migrations.
- [orca-delegation](.agents/skills/orca-delegation/SKILL.md) — Linux Codex workers for specs, implementation and verification, Windows-native checks and requested Pi reviews.
