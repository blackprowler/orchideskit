---
name: orchideskit-ui
description: Design, implement or review Orchideskit’s Avalonia desktop UI for Windows 11 and Linux. Use for AXAML layouts, controls, keyboard and focus behavior, accessibility, UI copy, interaction states, themes and Orchinest branding.
---

# Orchideskit desktop UI

Read the [desktop design guide](../../../docs/design/README.md) for visual decisions. Inspect `src/Orchideskit/App.axaml`, the affected view and its input handlers together. Follow [AGENTS.md](../../../AGENTS.md) for scope and TDD. A design or review request is read-only unless the user asks for changes.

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

## Trace input, not just appearance

- Give fields persistent labels and controls meaningful accessible names. Use `AutomationProperties.Name` when the visible content doesn’t supply one. Check that same-name rows can be distinguished by ear as well as by sight.
- Follow visual order with Tab and Shift+Tab. Use arrows within the list. Keep keyboard focus visible, distinct from selection and pointer hover, even when the list scrolls. A command must not require hover, right-click or double-click.
- Scope Enter to the current safe default. Preserve multiline newlines, input-method composition, text editing shortcuts and OS shortcuts. Give an editor a visible Cancel and an Escape path. In a modal, move focus inside, keep Tab there and restore focus on dismissal. Never default to a destructive action.
- **Example — Rename:** With two `Vanda` rows, open the older ID. Focus its current name. Enter in that editor must not fire the window’s `Add orchid` default. Escape returns to the same row unchanged. A failed save keeps the draft editable and the original row intact.

## Verify and report

For UI changes, use [desktop-smoke-test](../desktop-smoke-test/SKILL.md) with a fresh disposable collection. Extend it for the changed task:

- Run the flow by keyboard alone and then by pointer. Try cancellation, invalid input and a safe failure case where applicable. Check the result after reopening for saved changes.
- Check light and dark themes at default and minimum window sizes (workspace: 1280×800 where it fits and 720×600 DIPs; see [desktop window sizing](../../../docs/design/README.md#desktop-window-sizing)). Repeat at increased display and text scaling where supported. Try a long accented name, duplicates and enough rows to scroll. Look for clipped IDs, hidden focus, jumping controls and unreachable actions.
- Check accessible names, reading order, announced feedback and contrast in the affected states. Compare before/after views with the same disposable data for visual changes.

For a review, put data risks and accessibility blockers before visual polish. Give the location, user impact, smallest fix and how to verify it. Distinguish code or screenshot observations from runtime checks. Report OS, theme, scale and unverified cases; a build cannot verify focus or screen reader output.

## Sources of the approach

- [Desktop Feel](https://github.com/agmmnn/desktop-feel/tree/e70bff15684fc131da5a54b77de14da0dcd92388/skills): desktop density, keyboard navigation and native window behavior, not WebView workarounds.
- [Apple Design](https://github.com/dickwu/apple-design-skill/tree/eb3fb3a0dccdd957c53a48a28c258cd9163d942b): hierarchy, restraint and recovery across a whole task, not Apple-specific controls or materials.
- [UI UX Pro Max](https://github.com/nextlevelbuilder/ui-ux-pro-max-skill/tree/9488abeb7a5cb1c24b645e9bb1bc7a6c5cc59ac1): role-based colors, state checks and Avalonia accessibility, not a generator, architecture change or new dependencies.
