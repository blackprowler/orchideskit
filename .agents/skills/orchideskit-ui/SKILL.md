---
name: orchideskit-ui
description: Design, implement or review Orchideskit’s Avalonia desktop UI for Windows 11 and Linux. Use for AXAML layouts, controls, keyboard and focus behavior, accessibility, UI copy, interaction states, themes and Orchinest branding.
---

# Orchideskit desktop UI

Read the [desktop design guide](../../../docs/design/README.md) for visual decisions. Inspect `src/Orchideskit/App.axaml`, the affected view and its input handlers together. Follow [AGENTS.md](../../../AGENTS.md) for scope, uncertainty tiers and the test-first specification gate. A design or review request is read-only unless the user asks for changes.

## Walk the collector’s task

1. Name the task, the plant or collection it affects, and how the collector knows it worked. Trace entry, action, result and return. For a new layout, sketch the regular and narrow versions before choosing controls.
2. Reuse an existing interaction first. Keep the system window frame and standard Avalonia controls. Prefer `Button`, `TextBox` and `ListBox` to clickable panels. Use Avalonia’s `StorageProvider` for file pickers. Keep bindings compiled and business rules out of the view.
3. Decide which states apply. Don’t introduce new features just to fill out this table.

| State | What the collector should experience |
| --- | --- |
| Opening or saving | Show what is happening if there’s a wait. Keep I/O off the UI thread, prevent double submission and keep unrelated controls usable. |
| Empty or filtered | Invite the first add only when the collection is empty. For no matches, show how to clear the search or filter. If opening failed, explain that instead. |
| Selecting or editing | Show the name **and ID**. Target the ID, never a row index or name. Keep the saved row distinct from the draft. |
| Invalid or failed | Keep the draft, identify the problem near the field or action and offer a next step. Make errors readable by assistive technology; don’t rely on a transient notification or raw exception. |
| Saved or cancelled | Reflect a change only after persistence succeeds. Cancel makes no change. Preserve selection and scroll on return where possible; after Add, reveal the new row and return focus to name entry. |

## Before coding: define the change

Follow [one interaction for the same task](../../../docs/design/README.md#one-interaction-for-the-same-task). Trace the existing component across entry points. Keep the agreed behavior in the acceptance checks even when delivery spans stories. Confirm proposed differences with the collector.

Answer these briefly for the current behavior. No separate plan is needed. For a visual change, capture the affected states with disposable data before editing the UI.

- **Reference:** Which approved decision and example govern this interaction? A sketch may show an older workflow. Resolve the action’s meaning and destination before choosing its placement. Ask if the agreed sources leave a product choice open.
- **Consistency and scope:** Which existing control or value plays the same role? Compare its states and reuse the [shared styles](../../../docs/design/README.md#verified-shared-styles). For a shared change, identify affected windows, dialogs, popups and embedded controls. Flag mismatches outside the story rather than silently expanding it.
- **Transition:** What triggers the change? What should move, wrap or scroll first as space runs out? Which controls stay put, and what happens to the selected ID, draft, filter, reading position and focus on entry and return?

For example, switching from a short name to a wrapped name may move the ID and badge together below the name. At the same pane width, History should not move. “History is visible” would miss that regression.

## Trace input, not just appearance

- Give fields persistent labels and controls meaningful accessible names. Use `AutomationProperties.Name` when the visible content doesn’t supply one. Check that same-name rows can be distinguished by ear as well as by sight.
- Follow visual order with Tab and Shift+Tab. Use arrows within the list. Keep keyboard focus visible, distinct from selection and pointer hover, even when the list scrolls. A command must not require hover, right-click or double-click.
- Scope Enter to the current safe default. Preserve multiline newlines, input-method composition, text editing shortcuts and OS shortcuts. Give an editor a visible Cancel and an Escape path. In a modal, move focus inside, keep Tab there and restore focus on dismissal. Never default to a destructive action.
- **Example — Rename:** With two `Vanda` rows, open the older ID. Focus its current name. Enter in that editor must not fire the window’s `Add orchid` default. Escape returns to the same row unchanged. A failed save keeps the draft editable and the original row intact.

## Test the transition

- Write readable workflow specs via `CollectionAppDriver` under `tests/Orchideskit.Tests/Specs/Workflows/` rather than adding raw visual-tree or hardcoded-hex assertions to monolithic legacy files. Exercise **A → B → A** where reversible, holding other conditions fixed and asserting both the intended change and what must stay unchanged.
- Keep headless assertions at the behavioral, accessibility and viewport-containment boundary (visible focus, keyboard navigation order, meaningful `AutomationPeer` names without duplicate hidden labels, and no clipping/overlap at 720×600 and 1280×800). Audit WCAG palette contrast centrally in `ThemeContrastSpecs.cs` rather than repeating color hex assertions per control.
- Test both sides of a wrap, overflow or layout change when the story changes layout geometry. Avalonia headless windows can ignore resizing after `Show`; set initial dimensions before showing, or resize the workspace directly for a layout test, and repeat real window resizing natively.
- Reserve exact pixel polish, native font antialiasing, OS popup/UIA/AT-SPI routing and rendered contrast checks for native verification (`desktop-smoke-test`), not brittle template-part assertions.

## Verify and report

Compare the same task across affected entry points in the running app. Check command order, input, cancellation, selection, focus and scroll return. Identify any temporary gaps against the agreed design before requesting acceptance.

Use [desktop-smoke-test](../desktop-smoke-test/SKILL.md) for UI changes. Run the affected flow by keyboard alone and then by pointer. Try cancellation, invalid input and a safe failure where applicable. Reopen to check saved changes. Check accessible names, reading order, announced feedback and [rendered contrast](../../../docs/design/README.md#color-by-role).

Compare the running app with the approved reference during the story, not only at the final checkpoint. If a native check reveals a defect, reproduce it in a focused regression test before fixing it. If automation cannot capture the defect, explain why and record how to repeat the native check before and after the fix.

For significant UI/UX changes, show the user a sketch or flow for open decisions. Group related results into one walkthrough for acceptance. Use native before/after screenshots at relevant widths and themes, or a live demonstration. Show what happens on cancel or failure where it matters. Handle routine fixes to an agreed design independently.

For a review, put data risks and accessibility blockers before visual polish. Give the location, user impact, smallest fix and how to verify it. Distinguish code or screenshot observations from runtime checks. Report OS, theme, scale and unverified cases; a build cannot verify focus or screen reader output.

## Sources of the approach

- [Desktop Feel](https://github.com/agmmnn/desktop-feel/tree/e70bff15684fc131da5a54b77de14da0dcd92388/skills): desktop density, keyboard navigation and native window behavior, not WebView workarounds.
- [Apple Design](https://github.com/dickwu/apple-design-skill/tree/eb3fb3a0dccdd957c53a48a28c258cd9163d942b): hierarchy, restraint and recovery across a whole task, not Apple-specific controls or materials.
- [UI UX Pro Max](https://github.com/nextlevelbuilder/ui-ux-pro-max-skill/tree/9488abeb7a5cb1c24b645e9bb1bc7a6c5cc59ac1): role-based colors, state checks and Avalonia accessibility, not a generator, architecture change or new dependencies.
