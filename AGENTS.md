# Orchideskit

Local-first orchid collection for Windows 11 and Linux. C# / .NET 10, Avalonia, SQLite.

Start with the assigned scope. Search for paths, IDs and symbols, then read the relevant sections. Reuse unchanged evidence. Keep logs local. Return totals, decisive errors, file/line references and blockers. Expand when needed for diagnosis or required inspection.

## Delegation

- Dispatched workers follow only their brief, report evidence and stop. Never delegate or edit milestone handoffs.
- Use `gpt-6.3-astra` at `high` for development, architecture, spec design, test writing and diagnosis. Raise Astra to `xhigh` for complex design or Tier 3 work. Small Tier 1 edits can stay with an Astra coordinator.
- Use `gpt-6.1-terra` at `high` for documentation lookup, broad searches, log summaries, builds, running tests (baseline, Red, Green and full verification), desktop smoke and authorized Git commits, pushes and syncs.
- Use built-in subagents for searches, independent investigations and long logs. Specify model, effort, a focused question and paths with `fork_turns="none"`.
- Linux Orca coordinators use [orca-delegation](.agents/skills/orca-delegation/SKILL.md) on both hosts. Use YOLO for all Codex sessions. Verify launches, report mismatches and never change host permissions or expand scope. Send Windows-native work to Windows 11 Codex CLI and requested independent review to Linux Pi.
- In Linux Orca dispatch fresh local Specs **immediately on Tier 2/3 authorization, before baseline or design**. Specs owns the proposal, specs, tests and harness. The coordinator routes checks to Terra without further permission and returns failures to the editor. Review the diff and reported Red without rerunning tests. **Wait for human spec approval before dispatching implementation.**
- Use fresh workers for substantial implementation, full Linux verification and desktop smoke, one per phase. One writer per checkout, edits paused during checks. The coordinator owns decisions, approvals, integration, milestone updates and acceptance.

## Milestone work

On starting or resuming milestone work, including “continue”, automatically run `python3 scripts/brief.py` (`python` on Windows) for the [active milestone](docs/milestones/README.md#active-milestone) and handoff. Ask if missing or ambiguous. Without an ID resume In progress, then first Ready, otherwise plan only. Planning and plan approval never authorize implementation. “Continue” stays within the authorized phase and never substitutes for spec approval.

Derive the story ID from the plan and run `python3 scripts/brief.py <story> context` yourself. For older plans without check IDs use `python3 scripts/brief.py <story> checks <decisions…>`. Read [dependencies](README.md#start-a-story) before coding. Resolve open product choices with the user. Consult history only for specific gaps. At [integration](README.md#milestone-maintenance) or a review pause, leave a short handoff with the next action, approval state and evidence links. At story boundaries suggest a fresh session. Never require the user to switch chats, run commands or supply a recap.

## Simple Made Easy

- Prefer plain data, pure functions and focused controls. No extra layers, frameworks or shared mutable state. `Orchid.cs` is immutable data and pure rules only. IDs identify plants. Names can repeat.
- `OrchidStore*.cs` owns parameterized SQL, transactions and [migrations](.agents/skills/sqlite-schema-change/SKILL.md). Preserve collections, never reset them. `App.axaml.cs` selects and locks the data directory.
- [Views](.agents/skills/orchideskit-ui/SKILL.md) own presentation and input only. Use `Task.Run` for blocking store and file I/O, portable APIs, compiled bindings and source-generated JSON.

<a id="required-tdd-loop"></a>

## Agentic Specification Workflow (Uncertainty-Tiered)

Establish a green baseline with `bash scripts/scratch.sh` before editing code. Classify risk before changes. Every behavior needs a running test that fails for the intended gap. Build errors, setup failures and zero matches never count as Red.

1. **Tier 1** — mechanical, docs, guardrails, isolated reproduced bug or single pure rule. Focused domain or boundary test, Red → Green, full verification, single review.
2. **Tier 2** — standard story, view, query or workflow. Write readable boundary specs under `tests/Orchideskit.Tests/Specs/` (domain, persistence or workflows via `CollectionAppDriver`). Cover success, negative cases, recovery and invariants. Show Red and pause for human spec approval. Then implement to Green, verify fully including applicable native checks and submit for risk-focused review.
3. **Tier 3** — migrations, backup/recovery, locking, OS focus/accessibility/windowing, async UI lifecycle, Native AOT, dependencies, CI or security. Propose a short Dxx first. Follow Tier 2 including migration, rollback and failure modes. Require line-by-line human inspection and native verification on both platforms.

Freeze approved specs and tests already passing on main. Never delete, skip, weaken, widen tolerances, hard-code fixture answers or bypass tested code or guardrails. Diagnose failures. Confirm requirement conflicts with the user before changing tests and preserve valid assertions. No suppressions, coverage exclusions or hook/lock bypasses without explicit recorded human approval and reason. Follow [review safeguards](README.md#review-safeguards) for recurring defects and legacy test retirement.

## Verify from the repository root

Use only `./.dotnet/dotnet`. Run [setup](README.md#develop) on fresh checkouts and SDK/lock changes. Keep restores locked. Review and commit [intentional lock updates](README.md#sdk-and-dependencies). Never edit lock files manually or commit `.dotnet/`.

Run all disposable checks through [`bash scripts/scratch.sh`](README.md#disposable-checks) (Git Bash on Windows). Keep temporary outputs under `$ArtifactsPath`, foreground steps together, locked restore before `--no-restore`. Use a fresh absolute temporary `ORCHIDESKIT_DATA_DIR` per UI or smoke run. Never use personal data.

Automatically run [full verification](README.md#full-verification) before finishing code changes and for “verify” unless scoped more narrowly. On Linux use `bash scripts/scratch.sh verify`. Include Release before milestone or release sign-off. Check `scripts/security.py --base <commit>` before pushing and `--full` before releases or scanner/policy changes. For startup, dependency, serialization or Native AOT changes publish on the current OS and run isolated [`--smoke-check`](.agents/skills/desktop-smoke-test/SKILL.md). Cross-publishing alone is insufficient. Report actual Red, Green, build, suite totals, coverage, native results and gaps. Never claim completion when blocked.
