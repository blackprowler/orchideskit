---
name: orca-delegation
description: Route Orchideskit work from Linux Orca to Astra for design and development, Terra for lookups, checks and Git, or Linux Pi for independent review.
---

# Delegate from Linux

**Dispatched worker?** Follow your dispatch, report through Orca and stop. No delegation or milestone edits.

Coordinators follow [AGENTS.md](../../../AGENTS.md#delegation). Honor the user's host, agent, scope and keep requests. Read the compact Orca guide once per coordinator session with `orca-ide skills get orchestration`. Use `orca-ide` on Linux outside Orca. Bare `orca` can start the screen reader.

## Name the sessions

1. Confirm `worktree current --environment local` and `orchestration run-current --environment local`. Null Run ID is fine. For a different bound goal use `orchestration run-create --environment local --objective "<goal>"`. See [setup](../../../README.md#orca-on-linux-and-windows) for missing workspace or sender.
2. Match your `ORCA_TERMINAL_HANDLE` (or current Run's `result.run.coordinator_handle` via `run-current --full --json`) and checkout in `terminal list --environment local --worktree current --json`. Never borrow a handle or infer ownership from titles or selection.
3. For a single pane use `orca-ide terminal rename --environment local --terminal "$coordinator" --title "🎯 Coordinator — $scope"` with that handle and story ID or topic. For splits use `terminal set-pane-title` on just your pane. Verify. Preserve workspace names and user titles. If ambiguous or absent, leave unchanged and identify the role in the report.
4. Check `agent installed --environment local --json`. Use matching `--task-title` and worker terminal labels, role first. Read [Windows placement](references/windows.md) **only for Windows work**, before dispatch.

## Choose the model

Pass both flags on every Codex `worker-start`, including Windows and retries. Check both in the receipt. For built-in subagents set `model` and `reasoning_effort`.

| Assignment | Orca flags |
| --- | --- |
| Specs, Implementation, diagnosis by default | `--model gpt-6.3-astra --effort high` |
| Architect, UI/UX Designer, complex design and all Tier 3 Astra assignments | `--model gpt-6.3-astra --effort xhigh` |
| Documentation lookup, search, log summaries, builds, tests, smoke, Git | `--model gpt-6.1-terra --effort high` |

Use the trusted hosts' YOLO preset. Verify `permissions: YOLO mode` in the live terminal or the matching Codex launch flag `--dangerously-bypass-approvals-and-sandbox`. Report missing evidence or a mismatch. Never silently substitute defaults or change host settings.

## Bring in specialists when relevant

Follow [specialist roles](../../../AGENTS.md#specialist-roles). During scoping or a proof of concept, brief relevant specialists directly. For authorized Tier 2/3 stories, start Specs first and share any specialist advice before Specs finalizes the tests. Give each specialist a specific question, constraints, agreed decisions and relevant references. Request advice without checkout edits. Use separate workers when both are needed.

For example, ask the Architect about database recovery after an interrupted write. Ask the UI/UX Designer about simplifying a new photo picker. A full-screen viewer may need both to resolve native window ownership and how keyboard users return to History. Skip both for routine work covered by an approved design.

## Choose the workspace

Reuse a worker for follow-ups in the same role and phase. Serialize writes, checks of the same checkout and desktop runs sharing a display. For concurrent writers use `--worktree new-child --base-branch <ref>` with committed prerequisites and require [checkout evidence](references/cleanup.md) in the brief. Integrate and inspect before full verification.

| Role | Scope to send |
| --- | --- |
| 🏛️ Architect | Compare the simplest viable approaches, risks and recovery options. Recommend one in plain language with a diagram when helpful. |
| 🎨 UI/UX Designer | Use the design and review guidance in [orchideskit-ui](../orchideskit-ui/SKILL.md). Show the flow and key states with a sketch or prototype where useful. For significant changes, compare native screenshots and interaction results from the desktop checks with the approved design. |
| 📋 Specs | Dispatch first on Tier 2/3 authorization. Read dependencies while the coordinator confirms the baseline. After it passes, write the Tier 3 proposal if needed, specs, tests and harness only. |
| 🔨 Implementation | Coordinator-approved specs, Red evidence and assigned files. Return changes and focused test filters. |
| 🧪 Focused checks | Run a baseline only if needed. Batch compatible filters for focused Red or iteration. Confirm every requested group ran. Use full verification for final Green. |
| 🧪 Linux verification | Stable integrated diff, [full checks](../../../README.md#full-verification) or requested subset. Report without edits. |
| 🖥️ Linux smoke | [Desktop checks](../desktop-smoke-test/SKILL.md), relevant tasks, observations and gaps. |
| 🪟 Windows verification | [Windows 11 Codex CLI](references/windows.md) for requested host or native checks. A mention alone needs no worker. |
| 🔎 Lookup | Use a built-in subagent for docs, broad searches or long logs. Return paths, lines or links and a short answer. |
| 📦 Git | Supply authorized operations, paths, branch, expected revision and [verification evidence](../../../AGENTS.md#reuse-verification). Keep the commit hook. For push give the remote and run [pre-push checks](../../../README.md#local-security-checks). For Windows sync send the pushed SHA and require a clean fast-forward to that SHA. Stop on unexpected changes. |
| 🔍 Independent review | Required for Tier 3, otherwise on request. Give a separate Linux `--agent pi` reviewer the stable diff or range, relevant decisions and risks. Read only. Recheck fixes with the reviewer. |

Share the checkout for sequential Linux work, including pending edits. This Tier 2 example assumes an authorized `story` ID and clean HEAD at `revision`.

```sh
orca-ide orchestration worker-start --environment local --agent codex --worktree current \
  --model gpt-6.3-astra --effort high \
  --task-title "📋 Specs — $story" \
  --spec "Name your terminal 📋 Specs — $story. Clean $revision. Run python3 scripts/brief.py $story context for the story and active handoff. Read dependencies by ID. Return proposed cases without edits. On a passing baseline follow-up, write only specs and harness. Return test filters for Terra.
Placement: this machine (local), Linux spec work."
```

After Specs starts, [match the last full Green](../../../AGENTS.md#required-tdd-loop) to the current checkout. Send Specs the evidence directly on a match. Otherwise dispatch Terra for the baseline before edits. Return unexpected failures to the same editor for diagnosis.

Record Run and Dispatch IDs, host, distinct terminal receipt, workspace identity, starting revision and any disposable checkout created here. Use `--keep-open` when requested. If Orca is unavailable and no worker may still be writing, use a fresh local Codex subagent with the same model, effort and brief unless the user required Orca. Report the route or blocker.

## Brief and verify

- Filter inventories and receipts to the relevant IDs and fields before reading them. Omit terminal previews, cursors and unrelated sessions. Preserve errors and next actions. Never replay a transcript to learn whether a task finished.
- Send the goal, revision and pending changes, allowed actions/files, relevant IDs, skills, checks and stop condition. A fixed command needs only the target diff and check instructions. Reference shared sources by ID or path. Supply missing rules for older revisions. Only Specs and Implementation edit source files.
- Pass the verified revision or diff reference and a short result between phases. For Git-only work, reuse matching evidence without dispatching verification or smoke workers. Report any mismatch to the coordinator. Keep sync reports to branch, commit and clean status unless blocked.
- Require [scratch](../../../README.md#disposable-checks) in every test brief, even for older revisions. Without it use a unique temporary directory for all outputs and remove just that directory in an exit trap or PowerShell `finally`. Fresh absolute temporary data directory per UI run. Never link an SDK across checkouts.
- Ask for **one short result per phase** with totals (passed, failed, skipped), measured coverage, decisive failures, blockers and an evidence reference. Keep logs local. Use the brief and launch receipt for host, agent, revision, paths and commands. Report deviations. Match `worker_done` by Dispatch ID, request only missing evidence and inspect the relevant diff once.
- Check Red against agreed behavior. Return corrections to Specs or proceed to Implementation. Take unresolved product and design choices to the user. Pause edits during verification and review. Record findings and results by platform.

## Finish the assignment

After recording results and finishing follow-ups, [release workers and remove disposable verification worktrees](references/cleanup.md) automatically on both hosts before reporting. Preserve ongoing review, explicit keep requests and uncertain resources. Report removals and retained resources with reasons.
