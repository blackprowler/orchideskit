# Orchideskit

Local-first orchid collection for Windows 11 and Linux. C# / .NET 10, Avalonia, SQLite.

Start with the assigned scope. Search for paths, IDs and symbols, then read the relevant sections. Reuse unchanged evidence. Keep logs local. Return totals, decisive errors, file/line references and blockers. Expand when needed for diagnosis or required inspection.

## Decisions and commits

- **Reuse agreed decisions.** Ask the user about new scope, product behavior, data protection or significant architecture and UI/UX choices. Group related questions and explain the recommendation and consequences. Show significant UI changes in the running app for acceptance. The user signs off milestones.
- **Own the engineering.** Once authorized, take the work through specs, implementation, review and verification. Resolve technical issues independently. Report outcomes and gaps in plain language. Keep code, test and log details in the evidence.
- **Commit locally** when review and checks pass. Group each change with its tests, decisions, documentation and handoff. Respect explicit stops and leave unrelated edits alone. A commit never closes outstanding acceptance or verification. Get explicit permission to push, sync other checkouts, release, rewrite history or discard work.

### Reuse verification

Commit, push and sync do not trigger another test suite. Record the verified revision and a compact reference to any pending changes, including new files. Reuse passing results when the checked content, platform, configuration and relevant environment match, even across commits or sessions. Rerun affected checks if inputs changed or evidence is missing or contradictory.

- **Commit** after matching the staged content to the reviewed changes. Keep the staged Gitleaks hook enabled.
- **Push** only after the [pre-push security checks](README.md#local-security-checks) against the remote base. A pre-commit scan does not cover this step.
- **Sync** a clean checkout by fast-forward only. Confirm the expected branch, exact pushed commit and clean status. Stop on divergence or unexpected edits.

## Delegation

- Dispatched workers follow only their brief, report evidence and stop. Never delegate or edit milestone handoffs.
- Use `gpt-6.3-astra` at `high` for development, spec design, test writing and diagnosis. Use `xhigh` for complex design, Tier 3 work and both [specialist roles](#specialist-roles). Small Tier 1 edits can stay with an Astra coordinator.
- Use `gpt-6.1-terra` at `high` for documentation lookup, broad searches, log summaries, builds, running tests (baseline, Red, Green and full verification), desktop smoke and authorized Git commits, pushes and syncs.
- Use built-in subagents for searches, independent investigations and long logs. Specify model, effort, a focused question and paths with `fork_turns="none"`.
- Linux Orca coordinators use [orca-delegation](.agents/skills/orca-delegation/SKILL.md) on both hosts. Use YOLO for all Codex sessions. Verify launches, report mismatches and never change host permissions or expand scope. Send Windows-native work to Windows 11 Codex CLI and independent reviews to Linux Pi.
- In Linux Orca dispatch fresh local Specs **immediately on Tier 2/3 authorization, before baseline or design**. Specs owns the proposal, specs, tests and harness. The coordinator routes checks to Terra and failures to the editor. Review the diff and reported Red against agreed behavior without rerunning tests, then dispatch implementation.
- Use fresh workers for substantial implementation, full Linux verification and desktop smoke, one per phase. One writer per checkout, edits paused during checks. The coordinator owns technical decisions, integration and milestone updates.

### Coordinator context

Coordinators keep a [local checkpoint](.agents/skills/orca-delegation/SKILL.md#manage-coordinator-context) under `artifacts/coordinator/` for Tier 2/3 and other long tasks. Record authorization, decisions, evidence and the next action. Refresh at phase boundaries and recover from it after a compaction or interruption.

Split complex work by risk within the approved scope. Continue across packages without asking for routine approvals. Keep the integrated review, verification, acceptance and stop conditions intact. Delegate detailed investigation and read only what each decision needs.

### Specialist roles

At initial scoping, proof of concept, milestone planning or review, and whenever a significant design choice arises (including Tier 3), assess each role independently. Dispatch only for a relevant question. Reuse settled decisions for routine work.

- **Architect** advises on system boundaries, storage, dependencies, data integrity and recovery. Challenge unnecessary complexity and explain the simplest viable option, trade-offs and failure modes.
- **UI/UX Designer** advises on new or changed workflows, layouts, interaction and accessibility. Challenge unnecessary steps. For significant UI changes, show the proposed design early and compare the running app with it during review.

Both use `gpt-6.3-astra` at `xhigh`. They advise within scope. The coordinator combines their advice and flags material disagreements. Specialists cannot override decisions or sign off their own work.

## Milestone work

On starting or resuming milestone work, automatically run `python3 scripts/brief.py` (`python` on Windows) for the [active milestone](docs/milestones/README.md#active-milestone) and handoff. Without an ID resume In progress, then first Ready, otherwise plan only. Ask if the scope remains unclear. “Continue” resumes authorized work across engineering phases. Planning and plan approval alone never authorize implementation.

Derive the story ID from the plan and run `python3 scripts/brief.py <story> context` yourself. For older plans without check IDs use `python3 scripts/brief.py <story> checks <decisions…>`. Read [dependencies](README.md#start-a-story) before coding. Consult history only for specific gaps. At [integration](README.md#milestone-maintenance) or a review pause, leave a short handoff with the next action, approval state and evidence links. Never require the user to switch chats, run commands or supply a recap.

## Simple Made Easy

- Prefer plain data, pure functions and focused controls. No extra layers, frameworks or shared mutable state. `Orchid.cs` is immutable data and pure rules only. IDs identify plants. Names can repeat.
- `OrchidStore*.cs` owns parameterized SQL, transactions and [migrations](.agents/skills/sqlite-schema-change/SKILL.md). Preserve collections, never reset them. `App.axaml.cs` selects and locks the data directory.
- [Views](.agents/skills/orchideskit-ui/SKILL.md) own presentation and input only. Use `Task.Run` for blocking store and file I/O, portable APIs, compiled bindings and source-generated JSON.

<a id="required-tdd-loop"></a>

## Agentic Specification Workflow (Uncertainty-Tiered)

Classify risk before changes. Before editing code, [reuse](#reuse-verification) the last passing full suite as the baseline if it covers the same inputs, including tests, SDK and dependencies. Otherwise run `bash scripts/scratch.sh`. A focused pass cannot establish the baseline.

Use focused Red by default. [Batch related filters](README.md#disposable-checks) and confirm every intended case ran. Each new behavior needs a test that fails for the expected gap. Widen Red when shared changes could affect other tests or the evidence is unclear. Build errors, setup failures and zero matches never count as Red. Iterate with focused checks as needed. Run full verification on the integrated fix for Green.

1. **Tier 1** — mechanical, docs, guardrails, isolated reproduced bug or single pure rule. Focused domain or boundary test, Red → Green, full verification, single review. For prose-only edits, review the diff, check whitespace and validate affected links or examples. Keep pre-commit checks. No application baseline or suite is needed.
2. **Tier 2** — standard story, view, query or workflow. Write readable boundary specs under `tests/Orchideskit.Tests/Specs/` (domain, persistence or workflows via `CollectionAppDriver`). Cover success, negative cases, recovery and invariants. The coordinator approves specs at Red. Implement to Green, verify fully including applicable native checks and review the risks.
3. **Tier 3** — migrations, backup/recovery, locking, OS focus/accessibility/windowing, async UI lifecycle, Native AOT, dependencies, CI or security. Record a short Dxx proposal first. Follow Tier 2 including migration, rollback and failure modes. Require independent technical review of the final changes by a separate agent and native verification on both platforms. Resolve findings before acceptance.

Freeze approved specs and tests already passing on main. Never delete, skip, weaken, widen tolerances, hard-code fixture answers or bypass tested code or guardrails. Diagnose failures. Confirm requirement conflicts with the user before changing tests and preserve valid assertions. No suppressions, coverage exclusions or hook/lock bypasses without explicit recorded human approval and reason. Follow [review safeguards](README.md#review-safeguards) for recurring defects and legacy test retirement.

## Verify from the repository root

Use only `./.dotnet/dotnet`. Run [setup](README.md#develop) on fresh checkouts and SDK/lock changes. Keep restores locked. Review and commit [intentional lock updates](README.md#sdk-and-dependencies). Never edit lock files manually or commit `.dotnet/`.

Run all disposable checks through [`bash scripts/scratch.sh`](README.md#disposable-checks) (Git Bash on Windows). Keep temporary outputs under `$ArtifactsPath`, foreground steps together, locked restore before `--no-restore`. Use a fresh absolute temporary `ORCHIDESKIT_DATA_DIR` per UI or smoke run. Never use personal data.

Require [full verification](README.md#full-verification) of the final code changes. An explicit “verify” requests a fresh full run unless scoped more narrowly. On Linux use `bash scripts/scratch.sh verify`. Include Release before milestone or release sign-off. Check `scripts/security.py --base <commit>` before pushing and `--full` before releases or scanner/policy changes. For startup, dependency, serialization or Native AOT changes publish on the current OS and run isolated [`--smoke-check`](.agents/skills/desktop-smoke-test/SKILL.md). Cross-publishing alone is insufficient. Report actual Red, Green, build, suite totals, coverage, native results and gaps. Never claim completion when blocked.
