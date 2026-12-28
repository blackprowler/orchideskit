---
name: orca-delegation
description: Route Orchideskit work from Linux Orca to Astra for design and development, Terra for lookups, checks and Git, or Linux Pi for requested reviews.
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
| Architecture, Specs, Implementation, diagnosis | `--model gpt-6.3-astra --effort high` |
| Complex design and Tier 3 Astra assignments | `--model gpt-6.3-astra --effort xhigh` |
| Documentation lookup, search, log summaries, builds, tests, smoke, Git | `--model gpt-6.1-terra --effort high` |

Use the trusted hosts' YOLO preset. Verify `permissions: YOLO mode` in the live terminal or the matching Codex launch flag `--dangerously-bypass-approvals-and-sandbox`. Report missing evidence or a mismatch. Never silently substitute defaults or change host settings.

## Choose the workspace

Reuse a worker for follow-ups in the same role and phase. Serialize writes, checks of the same checkout and desktop runs sharing a display. For concurrent writers use `--worktree new-child --base-branch <ref>` with committed prerequisites and require [checkout evidence](references/cleanup.md) in the brief. Integrate and inspect before full verification.

| Role | Scope to send |
| --- | --- |
| 📋 Specs | Dispatch first on Tier 2/3 authorization. Read dependencies while Terra runs the baseline. After it passes, write the Tier 3 proposal if needed, specs, tests and harness only. |
| 🔨 Implementation | Approved specs, Red evidence and assigned files. Return changes and focused test filters. |
| 🧪 Focused checks | Run the baseline immediately after Specs starts. For Red and Green use the editor's test filters. Return totals and decisive failures. |
| 🧪 Linux verification | Stable integrated diff, [full checks](../../../README.md#full-verification) or requested subset. Report without edits. |
| 🖥️ Linux smoke | [Desktop checks](../desktop-smoke-test/SKILL.md), relevant tasks, observations and gaps. |
| 🪟 Windows verification | [Windows 11 Codex CLI](references/windows.md) for requested host or native checks. A mention alone needs no worker. |
| 🔎 Lookup | Use a built-in subagent for docs, broad searches or long logs. Return paths, lines or links and a short answer. |
| 📦 Git | Only authorized commit, push or sync steps. Supply paths, branch, remote and expected revision. Run [pre-push checks](../../../README.md#local-security-checks) before pushing. Stop on conflicts or unexpected changes. |
| 🔍 Independent review | Only on request. Linux `--agent pi`, exact stable diff or range and review question. Read only. |

Share the checkout for sequential Linux work, including pending edits. This Tier 2 example assumes an authorized `story` ID and clean HEAD at `revision`.

```sh
orca-ide orchestration worker-start --environment local --agent codex --worktree current \
  --model gpt-6.3-astra --effort high \
  --task-title "📋 Specs — $story" \
  --spec "Name your terminal 📋 Specs — $story. Clean $revision. Run python3 scripts/brief.py for the handoff, then python3 scripts/brief.py $story checks. Read dependencies and decisions by ID. Return proposed cases without edits. On a passing baseline follow-up, write only specs and harness. Return test filters for Terra.
Placement: this machine (local), Linux spec work."
```

Send the passing baseline to Specs to begin edits. Return unexpected failures to the same editor for diagnosis. Reuse unchanged results.

Record Run and Dispatch IDs, host, distinct terminal receipt, workspace identity, starting revision and any disposable checkout created here. Use `--keep-open` when requested. If Orca is unavailable and no worker may still be writing, use a fresh local Codex subagent with the same model, effort and brief unless the user required Orca. Report the route or blocker.

## Brief and verify

- Filter inventories and receipts to the relevant IDs and fields before reading them. Omit terminal previews, cursors and unrelated sessions. Preserve errors and next actions. Never replay a transcript to learn whether a task finished.
- Send the goal, revision and pending changes, allowed actions/files, relevant IDs, skills, checks and stop condition. A fixed command needs only the target diff and check instructions. Reference shared sources by ID or path. Supply missing rules for older revisions. Only Specs and Implementation edit source files.
- Require [scratch](../../../README.md#disposable-checks) in every test brief, even for older revisions. Without it use a unique temporary directory for all outputs and remove just that directory in an exit trap or PowerShell `finally`. Fresh absolute temporary data directory per UI run. Never link an SDK across checkouts.
- Ask for **one short result per phase**. Include host, agent, revision, changed paths, commands, passed/failed/skipped counts, coverage if measured, decisive failure lines and blockers. Keep logs with the worker. Use `worker_done` matched by Dispatch ID, request only missing evidence and inspect the relevant diff once. Successful dispatch alone proves no check passed.
- Record proposals and send spec corrections back to Specs. Wait for human spec approval. Keep Tier 3 inspection and both platforms. Pause edits during verification and review. Report each platform separately.

## Finish the assignment

After recording results and finishing follow-ups, [release workers and remove disposable verification worktrees](references/cleanup.md) automatically on both hosts before reporting. Preserve ongoing review, explicit keep requests and uncertain resources. Report removals and retained resources with reasons.
