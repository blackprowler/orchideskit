# Orchideskit

Local-first orchid collection for Windows 11 and Linux. C# / .NET 10, Avalonia, SQLite.

Start with the assigned scope. Search for paths, IDs and symbols, then read the relevant sections. Reuse unchanged evidence. Keep logs local. Return totals, decisive errors, file/line references and blockers. Expand when needed for diagnosis or required inspection.

## Delegation

- Dispatched workers follow only their brief, report evidence and stop. Never delegate or edit milestone handoffs.
- Coordinators in Linux Orca automatically use [orca-delegation](.agents/skills/orca-delegation/SKILL.md) for role labels on assignment, placement, supervision and cleanup on both hosts. Respect user scope, host, agent, titles and keep requests.
- In Linux Orca dispatch a fresh local Codex Specs worker **immediately on Tier 2/3 authorization, before baseline or design**. It owns baseline, proposal, spec design, tests, harness and all checks through Red. Checks need no separate permission. Review the diff and reported Red without rerunning tests. **Wait for human spec approval before dispatching implementation.**
- Use fresh Codex workers for substantial implementation, full Linux verification and desktop smoke, one per phase. Small Tier 1 tasks can stay local. Keep focused checks with the editor. One writer per checkout, edits paused for verification. Use built-in subagents for broad searches, independent investigations and long logs. Give them a focused question and paths, with `fork_turns="none"` where available.
- Send Windows-native checks to Windows 11 Codex CLI. Verify the trusted VM's YOLO launch, report mismatches and never change permissions or expand scope. Requested independent review goes to Linux Pi. The coordinator owns decisions, approvals, integration, milestone updates and acceptance.

## Milestone work

On starting or resuming milestone work, including “continue”, automatically run `python3 scripts/brief.py` (`python` on Windows) for the [active milestone](docs/milestones/README.md#active-milestone) and handoff. Ask if missing or ambiguous. Without an ID resume In progress, then first Ready, otherwise plan only. Planning and plan approval never authorize implementation. “Continue” stays within the authorized phase and never substitutes for spec approval.

Derive IDs from the plan and run `python3 scripts/brief.py <story> checks <decisions…>` yourself. Read [dependencies](README.md#start-a-story) before coding. Resolve open product choices with the user. Consult history only for specific gaps. At [integration](README.md#milestone-maintenance) or a review pause, leave a short handoff with the next action, approval state and evidence links. At story boundaries suggest a fresh session. Never require the user to switch chats, run commands or supply a recap.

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
