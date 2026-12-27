---
name: desktop-smoke-test
description: Check Orchideskit startup, persistence, input and visual transitions in a disposable collection. Use after Avalonia, startup, packaging or native dependency changes.
---

# Desktop smoke test

## Startup and persistence

Run from the repository root after the local SDK setup in [AGENTS.md](../../../AGENTS.md). Use [disposable checks](../../../README.md#disposable-checks) in Bash on Linux or Git Bash on Windows. The two launches share one fresh absolute `ORCHIDESKIT_DATA_DIR`. Closing the first window starts the second. Exiting the command removes the test collection and build.

```bash
bash scripts/scratch.sh bash -ec '
  ./.dotnet/dotnet run --project src/Orchideskit
  ./.dotnet/dotnet run --project src/Orchideskit --no-build
'
```

For automated comparisons, keep the harness, temporary publishes, caches, captures and fictional collections under `$ArtifactsPath`. Use a separate data directory for each scenario and reuse it only for that scenario's restarts. Wait for every app and helper to exit, compare results and save requested evidence before the wrapper exits.

1. Check that the empty collection opens, the count is zero and blank input adds nothing.
2. Add `Phalaenopsis 'Léa'` twice, once with Enter and once with the button. Expect two distinct IDs, newest first.
3. Close and relaunch with the same directory. Check both names, IDs and order. Resize to the smallest window and check the controls remain usable.
4. For packaging changes repeat with the published executable instead of the SDK command, starting in another fresh directory.

## Native UI checks

For UI changes, exercise the [affected task](../orchideskit-ui/SKILL.md#verify-and-report) in light and dark at [default and minimum sizes](../../../docs/design/README.md#desktop-window-sizing) (1280×800 where it fits and 720×600 DIPs). Repeat at increased display and text scaling where supported. For visual changes, compare before and after at actual size using the same fictional data, theme, scale and window size. Include neighboring controls in the comparison.

Choose the relevant cases below for the change. These supplement the story’s checks; don’t multiply every case by every setting.

| Risk | Try this in the running app |
| --- | --- |
| Content and selection | Switch between same-name plants with different IDs, then from a short name to a long accented name and back. Compare missing and recorded values. Check that the selected ID matches the profile, IDs stay legible and actions remain reachable. |
| Layout and scrolling | Try empty, populated and overflowing views. Scroll to a recognizable item away from either end. Shrink width and height separately, then together. Cross the wrap or overflow point in both directions. Check what stays in view, including focus and the whole selected row if it grows. |
| Navigation and drafts | Switch sections and back with unequal counts. Compare label and action positions. With a draft, check which state survives the round trip. After explicit discard, reopen and try Undo: the discarded draft must not return. |
| Menus and dialogs | Open by keyboard and pointer. For a menu or choice list, hover a row, then arrow away and back without moving the pointer. Check the visible focus outline. Dismiss and check that focus returns visibly to the opener and the selected ID is unchanged. |
| Shared styles | Compare the affected control with its peers in the workspace, a dialog and a popup where used. Check embedded controls too, such as a scrollbar in overflowing notes. |

## Report

Record the OS, build, display, theme, window size, scale, steps, observations and gaps. Distinguish enlarged app text from OS text scaling and accessibility inspection from spoken output. If no display is available, use a virtual display or explicitly mark UI checks unverified.
