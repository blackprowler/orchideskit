# Orchideskit desktop design

Make the collection as easy to scan as a plant register. Lead with the orchid’s name, align the ID in a predictable place and make the next action obvious. Give the window its character with one orchid mark and a purple primary action.

**Orchideskit** is the local-first Windows 11 and Linux app. **Orchinest** is the source of the visual identity. Share the mark, color roles and tone, not a second product name, sign-in prompt, sync promise or marketing copy.

[App.axaml](../../src/Orchideskit/App.axaml) defines the Fluent palette, text and interaction brushes. [MainWindow.axaml](../../src/Orchideskit/MainWindow.axaml) shows how to use them. Reuse shared resources in new views and keep palette changes central.

## Desktop direction

**B — Workspace is the default for [M1.5](../milestones/01.5-desktop-experience.md).** Keep the collection in reach while the selected plant’s details, notes and timeline take priority. Use one profile editor rather than a row of field-specific commands. Keep the list and profile together as the window resizes. The workspace should look finished without any photographs.

| Reference | Role | Timing |
| --- | --- | --- |
| [B — Workspace](sketches/b-workspace.webp) | Everyday browsing, editing and history for one plant | M1.5, default |
| [A — Table](sketches/a-native.webp) | Optional view for comparing details across plants | After M1.5, not yet scheduled |
| [C — Gallery](sketches/c-gallery.webp) | Early study of dated photos | Follow the [M2 photo diary](#m2-photo-diary) for the current design. Side-by-side comparison is deferred (D123). |

[Open the self-contained comparison viewer](sketches/index.html) in a browser to switch between all three sketches offline. They use fictional records and illustrate future features. Follow the hierarchy and workflows, not every pixel, shortcut or control shown. In particular, the photos in B are **not** an M1.5 requirement.

### Visual refinement target

The collector approved the [list with a dotted divider grip](sketches/m1.5-list-edge.svg), [light and dark styling](sketches/m1.5-visual-character.svg) for the workspace and existing dialogs, and [navigation with on-demand Add, option B](sketches/m1.5-navigation.svg) ([D49–D54](../milestones/01.5-desktop-experience.md#decision-log)). These are design targets, not verified native captures. Follow the [agreed Add interactions](../milestones/01.5-desktop-experience.md#add-interaction-review) (D55–D56) rather than the older preview’s blocking entry form.

[Open the full workspace study](sketches/m1.5-profile.html) offline. Keep the compact spacing, classification badge, visible History and lightweight Archive action from **A · Edit menu** (D57). [M1.5-17](../milestones/01.5-desktop-experience.md#m15-17-final-verification) replaces its temporary menu with **Edit profile**.

Choose **Later · Timeline** for the approved [M1.5-06](../milestones/01.5-desktop-experience.md#m15-06-read-one-plants-history) layout (D58). History follows Notes until both columns fit. On wide windows, keep the profile visible on the left (40%) while History scrolls on the right (60%). Use a fine separator, not another draggable divider. Preserve the selected plant, reading position and focus as the layout changes.

Measure the space left after the sidebar and padding, accounting for text size. At the default split and text size the sketch stacks at 720×600 and 1280×800 and uses two columns at 1600×900 and 1920×1080. Its 62 em threshold is a reference, not a fixed native window width. **Keep below notes** is a comparison control, not an app setting.

### One interaction for the same task

Use the same component and behavior wherever a task appears. Start from the agreed design and the existing implementation. Keep labels, command order, selection, keyboard and pointer input, cancellation, focus return and scrolling consistent. A narrower window can move or wrap controls. An entry point can select a different item. Neither changes how the task works.

- **Photos.** [One diary](../milestones/02-bloom-photos.md#diary-layout) serves Profile photos, Event photos, History and Archive. Full screen keeps the same picture and commands. The chosen album determines which actions apply. Only profile pictures can be main.
- **Dates.** Reuse [DateCalendarButton](../../src/Orchideskit/DateCalendarButton.axaml) for every editable date with a calendar. Keep typed precision, dismissal and focus behavior consistent. An event photo gets its date from the event.
- **Scrolling.** Use the [shared vertical scrollbar](#verified-shared-styles) in lists, text fields, dialogs and embedded viewers. Preserve the selected item, reading position and visible focus across return and resize.

For a shared change, compare the affected entry points with the same example. A delivery phase can leave a feature pending. Keep the agreed destination and its checks in the plan. Record any proposed difference, the user need and the decision before introducing a second interaction.

### Verified shared styles

[M1.5-V01](../milestones/01.5-desktop-experience.md#m15-v01-verification) applies the samples to the native list, profile and app-owned dialogs. Use these roles from [App.axaml](../../src/Orchideskit/App.axaml) rather than copying colors or fixed text heights:

- Use `Classes="dialog"` on app dialogs for the white or slate reading surface. Use `PlantTitleSize` (26 DIPs, semibold) for the profile name, `section` (18, semibold) for a section or dialog plant name, the default 15 for values, `fieldLabel` (14, semibold) for input labels and `caption` (14) for supporting IDs and hints. Leave room for wrapping. Do not style OS file pickers. Set up the title and draft at opening and [focus the initial field on load](../milestones/01.5-windows-validation.md#w05d-evidence).
- Keep a primary action solid (`accent`), secondary actions outlined (plain `Button`) and lightweight actions labeled (`quiet`). For `quiet` or an outlined button with `ContentTemplate="{StaticResource IconAction}"`, put a 20×20 `StreamGeometry` in `Tag` and keep the label in `Content`. The path and `AccessText` are decorative; the button owns the accessible name. Use `Path.lineIcon` beside profile facts.
- Actions and fields start at 36 DIPs high. Let command rows wrap, keep Cancel visible on failure and leave the field room for at least one line. Keep the 2-DIP field focus outline and the platform keyboard adorner. Change button fill and outline on press without scaling the edge (D59). Keep disabled drafts legible. When Windows restores focus without the keyboard adorner, [dialog buttons show a separate ring](../milestones/01.5-windows-validation.md#w04f-evidence). Leave 4 DIPs around the button for the gap and ring. Keep it visible under the pointer.
- All [app-owned vertical scrollbars](../milestones/01.5-desktop-experience.md#m15-v04c-scrollbar-verification) use the [collection treatment](../milestones/01.5-desktop-experience.md#m15-v02a-verification). Show the thumb only on overflow and keep it visible at rest. Reserve Fluent’s full 16-DIP drag target beside the content. Widen only the painted strip from 4 to 8 DIPs on hover or drag ([8 to 12 in high contrast](../milestones/01.5-windows-validation.md#w05c-evidence)). For controls with embedded viewers, set `ScrollViewer.AllowAutoHide="False"` on the host in `App.axaml` too.
- The collection uses a 40-DIP minimum row, a soft tint and semibold name and ID on selection. Preserve the leading marker separately from focus. At 1× and 1.5× on Linux, selected text measured 6.38:1 light / 6.53:1 dark, the focused notes outline against the field 9.72:1 / 9.68:1 and disabled text 6.25:1 / 6.73:1. Recheck the [contrast targets](#color-by-role) on rendered controls after changing templates.

Use the classification combo box in **Edit profile**. Keep the current value readable after Tab moves focus to the next field. The [standalone choice list](sketches/m1.5-classify-list.webp) records the earlier [D73 design](../milestones/01.5-desktop-experience.md#m15-v04c-choice-list-verification).

### Native foundation

The collector approved the [Phase 0 layout](../milestones/01.5-desktop-experience.md#phase-0-verification) as the starting point for the remaining workflows. By default the native sidebar takes 27% of the width, bounded to 260–380 DIPs. After adjustment it remembers the preferred proportion. The visible list stays between 240 DIPs and the smaller of 520 DIPs or 44% of the workspace. A temporary limit does not reset the preference.

Selecting a row shows the saved profile beside it. The [stacked profile](../milestones/01.5-desktop-experience.md#m15-v06-use-the-full-profile-width) fills the available width inside the pane’s padding. [Badge option A](sketches/m1.5-badge-alignment.webp) ([D72, verified on Linux](../milestones/01.5-desktop-experience.md#m15-v04c-badge-verification)) aligns the ID and classification badge with the first line of the name when both fit. Otherwise they move together below the name. Following **Child** or **Mother**, pressing Enter or double-clicking a row focuses the name and ID together. Expose [one level-one heading with the name and ID](../milestones/01.5-windows-validation.md#w05d-evidence) and keep the classification separate. Mark focus with a [slim line before the name](../milestones/01.5-desktop-experience.md#m15-v04c-heading-verification). Tab continues to **Edit profile**, **Add photos**, then **Archive orchid** or **Restore orchid**. Keep [Add photos](../milestones/02-bloom-photos.md#d150-review-and-edit-profile-photos) available after import.

Use the available width beside the [main picture or sprout](#m2-photo-diary) for the name, ID and badge. Keep the ID close to the visible text when a space falls at a line break. Reserve the profile scrollbar’s space so the heading stays put. Below 900 DIPs of workspace width, reduce the margins and gaps between facts.

**Edit profile** replaces the details and History in the profile pane ([D99](../milestones/01.5-desktop-experience.md#d99-switching-plants-with-a-draft)). Keep the saved name and ID above the fields and focus the name on entry. Keep **Save changes** and **Cancel** visible while the fields scroll. The list shows saved values until the write succeeds. Search and the divider stay usable. Escape in Search acts only on the query.

With unsaved edits, selecting another orchid, choosing **× Close editor** or closing the app offers **Save**, **Discard** and **Cancel**. Identify the original and destination plants by name and ID. Cancel or Escape in the prompt returns to the intact draft. Cancel or Escape in the editor itself abandons the edit. After a failed save, keep the draft and clear the pending switch or close. Saving the corrected draft directly keeps the current plant open.

The [plant timeline](../milestones/01.5-desktop-experience.md#m15-06-verification) lists events newest first, with undated entries last. Keep the date next to the event type when it fits. Let it wrap below at larger text sizes. Keep fertilizer and notes on separate lines. Each entry can anchor the scroll position while the layout changes.

In [History](../milestones/01.5-desktop-experience.md#m15-v07-verification), pair each type label with a distinct line icon on a softly tinted circle. Bloom uses purple, Repotting green and Pest control a rose shield. Keep the icon decorative so the label is announced once. When the platform reports high contrast, use the system foreground and background and keep the shapes. Leave profile, navigation and action icons monochrome.

Place the primary **Add event** action beside the timeline’s History heading. Tab reaches it after the reading area. On return, keep the button focused and show the [save confirmation](../milestones/01.5-desktop-experience.md#m15-07-verification) directly below it. Bring the confirmation into view when space is tight. Keep the same focus outline as the dialog buttons if the platform restores focus without a keyboard adorner.

While **Add orchid** is saving, disable **Add event**, **Edit** and **Add child** in History. Enable them again after success or failure. A draft name alone leaves these actions available. Show event feedback and **Review entries** only when the selected orchid still has the saved ID. This also applies if History cannot reload ([D105](../milestones/01.5-desktop-experience.md#final-review-correction-verification)).

Use the shared **Calendar** beside acquisition, archive, event and profile photo dates. On Windows, open a [borderless window owned by the editor](../milestones/01.5-windows-validation.md#calendar-focus-in-orchideskit) so UI Automation follows the focused grid. Align it below the button, flip above near the taskbar and keep it inside the work area. Linux uses a native flyout. Return focus to **Calendar** on dismissal. Escape, Cancel and an outside press preserve the typed date, including its precision. Consume that press before it can activate an editor command. Only **Use date** changes the draft.

Give each manually recorded event a quiet **Edit** button on the right. Include the event type and date in its accessible name. Tab from **Add event** through these buttons in timeline order. Leave automatic archive and restoration entries read-only. Cancel returns focus to the same button. After a [correction](../milestones/01.5-desktop-experience.md#m15-08-verification), follow the event by ID to its new position and keep **Edit** visibly focused, even when the note is taller than the window.

Place **Add child** below each [saved division](../milestones/01.5-desktop-experience.md#m15-09-follow-divisions-and-add-children) and include the date in its accessible name. Open the event editor with the mother’s name selected in the first child field. Keep the division type fixed during child entry. Return focus to the same action on save or cancel. Group profile links by division date and identify archived relatives. If reading events fails, show **Reload History** beside the feedback and return focus to **Add event** on reload.

Stack History below Notes and align both sections inside the scrollbar. Once 62 times the body font size fits after the sidebar, padding and scrollbar allowance, use two columns up to a combined 1460 DIPs. Tab from the profile actions to scroll long notes if they have their own scrollbar, then to scroll History. The focus outline extends beyond the reading area. Check that the adorner is visible without covering the text.

### Desktop window sizing

[M1.5 decision D32](../milestones/01.5-desktop-experience.md#decision-log) distinguishes the desktop from the app window. Use device-independent pixels (DIPs) after display scaling.

| Measure | Target |
| --- | --- |
| Smallest desktop to design for | **1280×720** before subtracting the taskbar or desktop panels. |
| First launch | **1280×800** where it fits. Reduce width and height independently so the whole window, including its frame, fits the available work area. |
| Minimum window | **720 DIPs** wide. **600 DIPs** high. Both panes and actions fit at 720×600 on Linux and [Windows 11](../milestones/01.5-windows-validation.md#w02b-evidence) at 1× and 1.5×, including 125% Windows text. **More** keeps Back up and Recover accessible from either list without selecting an orchid. [Snap and reopen](../milestones/01.5-windows-validation.md#w02c-evidence) passed in Debug and the published Windows app. [Moving between displays and disconnecting one](../milestones/01.5-windows-validation.md#w02d-evidence) is deferred beyond M1.5 (D104). |

- Use normal system resizing, snapping, maximizing and restoring. No fixed aspect ratio or app-imposed maximum. A snap region must accommodate the minimum width: half of a 1280-DIP desktop is only 640 DIPs.
- Keep navigation stable. Drag the divider or Tab from the list to **Resize orchid list**. Left and Right adjust by 16 DIPs, Home and End go to the limits. Tab continues to profile actions. Expose the width and limits to assistive technology. Remember the split, but keep both panes usable when space changes. Give extra space to the workspace and timeline without stretching form fields across the window.
- Preserve drafts, selected IDs, filters, scroll position and keyboard focus while resizing. On reopening, restore the normal window bounds and maximized state where the window system permits. If a display disappears or scaling changes, keep the window on an available work area.

During [backup](../milestones/01.5-desktop-experience.md#final-review-correction-verification), ignore each Close request the app receives and explain why in a visible live status. If the collector switches to Activity, keep backup feedback separate from event feedback. Replace the explanation with the outcome and wait for a fresh Close (D106). On Linux, [the replacement dialog can block Close](../milestones/01.5-desktop-experience.md#native-review-after-d105-and-d106) before the main window receives it. In that case the dialog stays open without an additional message (D109).

When a collection cannot open, use the existing live status for [collection guidance](../milestones/01.5-desktop-experience.md#collection-open-feedback). An unsupported version calls for a compatible release. Invalid data calls for preserving the original and checking a copy. Keep Add and More disabled in both cases. Offer **More → Recover** at startup only when SQLite reports damage (D107).

### M1.5 workspace and event editor

[Open the offline sketches](sketches/m1.5-workspace.html) in a browser. **Fit available space** follows the browser as you resize it. Choose a preset or **Custom** to test an exact width and height independently. The footer shows the rendered size. If the chosen size or the 720×600 minimum exceeds the available space, scroll the preview rather than shrinking the text. The preview uses fictional records in memory. **Reset**, reload and **Restart with** discard changes. Choose **Empty collection** or **Archived only** to try adding the first orchid or restoring an archived one. **More → Back up** and **Recover** show placement only; no files are read or written.

- **Workspace** starts on the chipped-pot `Vanda Blue` #124. Compare #123. Up and Down change the profile; Enter or double-click focuses its heading. Drag the divider or Tab to it and use Left and Right. Home and End take it to its limits. The preview remembers the split until reset. History moves beside the details when there’s room and below them otherwise. The list stays visible.
- **Select orchids** changes the list to checkboxes. Try searching for `Blue`, `Alba` and `Snow` in turn. Use Up and Down to move and Space to check a row. Review all selected IDs on the right, even when a search has no matches.
- **Add event** starts with one plant or the checked set. **Event editor** in the preview bar opens a three-plant fertilizing example instead. Cancel returns to the original selection. After saving, expand the confirmation or choose **Review entries**. For a division, try **Add child** in one mother’s history.
- **Activity** groups entries saved together. Expand a row to select individual events. With entries checked, End goes to the selection actions. Preview an edit, remove an entry or restore it in **Recently removed**. Try removing a selection that includes #117’s division. Automatic archive and restoration entries appear only in the plant’s history in this sketch.
- **Edit profile** keeps the saved orchid in the list. Change the seller and euro price together, then select another plant to try **Save**, **Discard** or **Cancel**. Change size, text or theme with a draft open. **Fail next save** simulates an event or profile failure; for an Activity change, check it before opening the dialog.

The sketch shows what the collector tried. See the [review feedback](../milestones/01.5-desktop-experience.md#m15-p03--collector-review), [decisions D33–D42](../milestones/01.5-desktop-experience.md#decision-log) and [follow-up checks](../milestones/01.5-desktop-experience.md#follow-up-review-checks) for approved changes and remaining native checks.

### Activity and corrections

[Activity](../milestones/01.5-desktop-experience.md#m15-12-verification) orders entries by when the collector saved them. History uses the event date. Show local recording time to the minute and keep separate saves in separate rows, even when both display the same time. Show **Recording time unknown** for older entries without a timestamp. Expand a group to review each plant by name and ID. Use **View orchid** to inspect one plant and return through **Activity** to the same entry.

In **Select entries**, Space checks an entry or group. Enter expands a group and End reaches the actions after a check. Keep the count visible. In the [batch editor](../milestones/01.5-desktop-experience.md#m15-14-verification), **Multiple values** means each entry keeps its own value until the collector supplies a replacement or explicitly chooses Clear. Offer fertilizer only for a selection made entirely of Fertilizing entries. Use **Preview changes**, then **Apply changes**. Keep **Back** and **Cancel** available before applying.

[Removal](../milestones/01.5-desktop-experience.md#m15-16-verification) hides entries in Activity and History. Identify any children that block a division removal and say that the entire selection stayed unchanged. **Recently removed** lists the latest removals first. Restoring an entry returns it to its original group and leaves the plant’s archive status alone.

## Collection layout

- **Header:** Follow [option C](sketches/m1.5-header.png) and the [M1.5-V05 checks](../milestones/01.5-desktop-experience.md#m15-v05-verification). Separate the orchid mark from the three sections with a thin rule. Pair **My orchids**, **Activity** and **Archive** with a sprout, history and archive icon. Use 15-DIP semibold text at default scale. Keep the icons and labels in place and underline the active section in the accent color. Leave counts beside Search. In My orchids, wrap **Add orchid** and **More** together when needed. Archive has **More** alone. Activity has neither action.
- **[Back](../milestones/01.5-desktop-experience.md#m15-v04c-back-verification):** Show [F2](sketches/m1.5-back-refinements.webp) between **Archive** and **Add orchid** only after following **Mother** or **Child**. Each press retraces one link, switching between **My orchids** and **Archive** as needed without losing earlier links. Restore the search and list position. If the previous orchid no longer matches, temporarily show it alongside the results without counting it as a match. Hide Back at the starting orchid. Direct row selection, Enter and double-click never show Back. Enter on the heading returns to the list. Shift+Tab through the list can still reach Back. Shorten **Back to Dendrobium Nobile #117** to **Back to #117**, then **Back** as space narrows. Keep the full destination in the tooltip and accessible name. Showing or hiding Back must not move navigation, actions or the profile. [Try the sketch](sketches/m1.5-back.html) · [Navigation decisions](../milestones/01.5-desktop-experience.md#m15-v04c-back-comparison).
- For **More**, use the [collection menu](../milestones/01.5-desktop-experience.md#m15-v04c-menu-verification) with `FlyoutPresenterClasses="collection"`. Use the profile surface, a fine border, a 5-DIP inset and a minimum width of 240 DIPs. Tint the open button and the highlighted row. Add a 2-DIP outline for keyboard focus, even if the pointer rests on that row. Return visible focus to the button on dismissal. On Windows, [keep this menu inside the main window](../milestones/01.5-windows-validation.md#w05d-evidence) so UI Automation follows the first command and the editor it opens. Calendars need room beyond the dialog.
- **Search:** lead the tinted sidebar with **Search by name**. Show the current list’s total beside the label, for example **128 total**. While filtering, show **3 of 128**. A temporarily visible nonmatching orchid contributes only to the total. Announce changes politely. Use a magnifier on the left and, for a nonempty query, an inline × named **Clear search** on the right. Keep the action keyboard accessible and scoped to Search.
- **Select orchids** sits above Search in My orchids when there are active plants and the Add row is closed. Keep it visible when a search has no matches. While choosing, replace the profile with a review and show **Cancel selection** in the same position. Keep the count above the scrolling review. Pair the name and ID with the distinguishing note. Use one Tab stop for the checkbox list, arrows to move and Space to check. **Remove** focuses **Undo removal**, which restores the last removed row and returns focus to Search. See [D94](../milestones/01.5-desktop-experience.md#decision-log).
- **[Add event to 3 orchids](../milestones/01.5-desktop-experience.md#m15-11-verification)** shows the selected count. List every recipient by name and ID beside the shared draft. When Tab reaches **Remove**, keep the entire row in view if it fits. Removal changes only the draft. **Cancel** returns to the original checks and search. After a save, focus the confirmation in History. Enter shows or hides all saved names and IDs.
- **Entry:** in My orchids, **Add orchid** opens a [full-width row below the header](../milestones/01.5-desktop-experience.md#m15-v04c-add-row-verification) (D61). Keep navigation and browsing available. Align **Orchid name** with **Search by name**, expand the field and put **Cancel** (or **Done**) then **Add orchid** at the right edge. Use the same order for Tab. If larger text needs more room, move both actions together below the field.
- **Rows:** keep one scrollable list in the remaining space. In an Avalonia `Grid`, reserve a narrow leading column for the selection marker, then use `*,Auto` for a wrapping name and a trailing, aligned `#ID`. The marker stays when focus moves; the outline follows focus. Keep the ID legible even when the name spans lines or the row is selected. Use spacing or a subtle separator instead of a card per plant.
- **Scrolling:** Keep the [shared scrollbar](#verified-shared-styles) clear of the divider. Keep the whole focused row in view if selection adds a line.
- **Resizing:** Center the [six-dot grip](../milestones/01.5-desktop-experience.md#m15-v02b-verification) on the 1-DIP pane boundary. Keep the whole 12-DIP drag target clear of the scrollbar. On hover, drag or keyboard focus, replace the grip with a continuous 2-DIP accent line. Keep the horizontal resize cursor and keyboard focus outline.
- **Rhythm:** use device-independent pixels (DIPs). Start with 4 for tight label spacing, 8 between related controls, 12 between groups and 24 at the window edge. Preserve Fluent control padding, hit areas and focus outlines. Let content grow with text size.

### M2 sidebar thumbnails

The collector chose **B** in the [sidebar study](sketches/m2-sidebar.html) ([still image](sketches/m2-sidebar.png), [D118](../milestones/02-bloom-photos.md#sidebar-thumbnails)). Use the same [thumbnail](../../src/Orchideskit/SidebarThumbnail.axaml) in [My orchids and Archive](../../src/Orchideskit/OrchidResults.axaml) and [Select orchids](../../src/Orchideskit/OrchidChoices.axaml).

| From left to right | Regular list | Narrow list or larger text |
| --- | --- | --- |
| Selection marker | Reserve its existing space on every row. | Keep it clear of the picture and focus outline. |
| Main profile photo | Use a 32 × 32 DIP square with softly rounded corners. Center a small sprout in the same space when there is no profile photo. | Keep the square the same size and center it vertically. |
| Orchid name | Give the name the remaining width. | Wrap the full name and grow the row beyond its 40 DIP minimum. |
| ID | Align `#ID` at the trailing edge. | Keep it on one line beside the wrapped name. |

Keep the row a single selection target. Clicking the picture selects the orchid. Arrows move through the list. Enter or double-click still focuses the profile heading. Announce the name and ID once, with no extra Tab stop for the image. Keep keyboard focus distinct from selection.

In **Select orchids**, put the picture inside the checkbox and give the distinguishing note the full width below the picture, name and ID. Clicking the picture toggles the checkbox once. Preserve the [selection controls](../milestones/01.5-desktop-experience.md#decision-log) and checked plants across searches.

Show the same saved photo and edits as the profile. A square thumbnail must leave the saved crop untouched. Reserve its space while the preview loads. Filtering, scrolling or switching plants must never show a previous row’s picture. Event photos never fill this space. Follow the [main photo removal rule](../milestones/02-bloom-photos.md#removing-a-photo) in both places.

### M2 photo diary

[Open the offline sketch](sketches/m2-photo-diary.html) in a browser. Use the numbered scenes and switch between **1280 × 800** and **720 × 600**. The [approved walkthrough](../milestones/02-bloom-photos.md#collector-walkthrough) covers the whole task, including recovery.

- **Profile.** Give the main photo a large square beside the name and ID. The sketch uses 384 × 384 at regular width and 228 × 228 at narrow width. These are reference sizes. Keep the [sidebar square](#m2-sidebar-thumbnails) at 32 DIPs. Try **Start without photo** to see the compact sprout.
- **[Current profile album](../milestones/02-bloom-photos.md#d155-profile-photo-changes).** With photos, Tab continues from **Archive orchid** or **Restore orchid** to **View photos**. Open the album in the same pane with focus on **Back to profile**. Keep the orchid list visible. Show the main choice and identify each picture by ID. On removal, focus **Cancel** and wait for the matching picture before enabling **Remove**. Return to the same search, orchid, reading position and action. After the last removal, focus **Add photos**.
- **History.** Show all previews below the note, each in a 64 × 64 DIP square. Wrap the pictures as the pane narrows. Selecting a picture opens it directly. The photo count opens that event. A square display frame leaves the saved crop and original untouched.
- **Event identity.** In History, the diary list and the photo heading, place a smaller, muted date beside the event type and the note on its own line in regular body text. Match the event list’s type labels to the sidebar names. Try the two Blooms dated 12 May 2026 on Vanda Blue #124.
- **Adding photos.** Review readable files, duplicates and failures before saving. Keep each shared event recipient’s pictures beside that orchid’s name and ID, separate from the shared event fields. The [approved refinements](../milestones/02-bloom-photos.md#adding-photos) go beyond the sketch. Keep **Add photos** available on populated profiles and History rows and support browsing several profile photos and changing the main one.
- **[Shared diary](../milestones/02-bloom-photos.md#diary-layout).** **View photos** opens the [profile diary](../milestones/02-bloom-photos.md#d159-profile-diary) on the first picture in date order. Use the dated list, arrows or 192 DIP grid to choose a photo. Keep one set of actions below the viewer with the icon and label treatment of **Open original**. Keep **Remove photo** apart at the far end. Use the [viewing controls](../milestones/02-bloom-photos.md#d160-profile-viewer) in the profile diary and full screen. M2-04 adds the History entry point on the chosen event picture. Use scene 3 and F in the sketch to compare both modes.
- **Viewer.** Keep one picture in focus with its caption and position. Move the dated list below the viewer when space runs out. Keep the picture selected across resizes and full-screen transitions. Restore focus and reading position on return. If the opener disappeared, focus an available photo action on the same event or profile. Distinguish otherwise identical events by a stable identifier on screen and in accessible names.
- **[Edit photo](../milestones/02-bloom-photos.md#d168-crop-and-rotate-one-photo).** Keep the album, photo number and tabs in place when switching between **Details** and **Crop and rotate**. Show the whole picture with the trimmed area dimmed. Drag the corners to resize or the inside to move the crop. Type edge values in pixels or use Up and Down for one-pixel steps. Place the fields below the photo at narrow widths. **Reset edits** affects framing only. Save both tabs together and return focus to **Edit photo**. In full screen, confirm the saved photo number until the selection changes.

| Viewer action | Pointer | Keyboard |
| --- | --- | --- |
| Browse profile photos or the current event | Left and right arrows on the image | Left and Right |
| Zoom and pan | **−** or **+**, then drag | **−** or **+**, then Shift with the arrow keys |
| Recenter the whole photo | **Fit to window** beside the read-only zoom indicator | **0** |
| Enter or leave full screen | Expand or restore icon, or double-click the picture | **F** to toggle, Escape to leave |
| Inspect the unedited copy | **Open original**, then **Back to preview** | Tab to the action and activate it |

The grid selects a picture within the same viewer in both albums. The [approved viewer](../milestones/02-bloom-photos.md#diary-layout) shows one photo at a time. The sketch uses fictional records and sample crops. Photo action buttons explain their effect. File selection, saves and opening the original are simulated. The native viewer must load the stored full-resolution original.

**Sketch checks.** Linux Chromium at both sizes covered the six previews, same-date events, navigation, zoom, fit and focus when leaving full screen and returning to History. The sketch provides design evidence only. Native Windows 11 and Linux checks remain part of the [milestone plan](../milestones/02-bloom-photos.md#done-criteria).

## Color by role

These are **opaque reference pairs** from the Orchinest palette and its dark mark. Ratios use WCAG relative luminance, rounded to two decimals. The first color is the foreground.

| Role | Light | Dark |
| --- | --- | --- |
| Text on canvas | Deep Slate `#1a202c` on Cloud White `#f7fafc` · 15.57:1 | Cloud White `#f7fafc` on Deep Slate `#1a202c` · 15.57:1 |
| Primary action | Cloud White `#f7fafc` on Royal Purple `#6b46c1` · 6.12:1 | Deep Slate `#1a202c` on petal lilac `#c084fc` · 6.18:1 |

- Keep Vibrant Violet `#9333ea` in the petals. Don’t introduce a competing secondary action color.
- Emerald `#10b981` suggests success and Amber `#f59e0b` draws attention. Against Cloud White they reach only **2.42:1** and **2.05:1**. Use them there only as decoration alongside explicit, high-contrast text. On Deep Slate the dark mark’s `#34d399` and `#fcd34d` reach 8.49:1 and 11.32:1. Keep errors distinct from warnings and explain them in words.
- Prefer Fluent theme brushes via `{DynamicResource …}` and `Classes="accent"`. Put new shared roles in light and dark theme resources, never literal colors in row templates. Preserve system accessibility preferences over branding.
- Check the **actual** foreground and background after opacity and overlays, including hover, pressed, selected and focused states. Require at least 4.5:1 for text, including IDs and hints, and 3:1 for meaningful icons, essential control boundaries and focus indicators against adjacent colors. Never encode state by color alone.

## Type and imagery

Use the platform UI font and [shared type roles](#verified-shared-styles) (D51). Use regular weight for content and semibold for headings and emphasis. Use alignment and weight, not faint text, to make IDs secondary. Allow larger text.

On Linux, [App.axaml.cs](../../src/Orchideskit/App.axaml.cs) applies [grayscale antialiasing](../milestones/01.5-desktop-experience.md#m15-v04c-typography-verification) to each window and popup (D65). The [Windows 11 comparison](../milestones/01.5-windows-validation.md#w05b-evidence) found colored edges on all three surfaces. Text remained legible without clipping. Windows retains the platform default pending a separate rendering decision.

If branded fonts are introduced, use Playfair Display 700 for a wordmark or 600 for an occasional display title, and Inter 400/600 for UI. Don’t assume either font is installed or fetch fonts at runtime. Package licensed files locally and verify fallback glyphs and native builds.

| For light backgrounds | For dark backgrounds |
| --- | --- |
| ![Orchinest light-surface mark](orchinest-on-light.svg) | ![Orchinest dark-surface mark](orchinest-on-dark.svg) |

The SVGs are the source artwork. The app draws the same five circles with Avalonia shapes and theme brushes so it scales offline without an SVG library. When changing the artwork, compare the rendered header against both masters. Choose by the surface behind the mark. Preserve the square 64×64 viewBox, transparent margin, overlapping petals and gradients. Check at the intended size on both platforms. Don’t stretch, recolor or repeat the mark in rows. For actions, use consistent monochrome glyphs with clear labels instead of the logo or emoji. Keep motion optional and respect reduced motion.

## Voice

Use short, sentence-case verbs and name the object when it helps: “Add orchid”, “Rename”, “Save changes”. Put the next step where the collector needs it. For example:

| Situation | Example |
| --- | --- |
| First use | Add your first orchid to start your collection. |
| No matches | No orchids match this search. Try another name or clear the search. |
| Blank name | Enter an orchid name. |
| Failed rename with draft retained | Couldn’t rename Vanda #12. Try saving again. |

Use the [Orchideskit UI skill](../../.agents/skills/orchideskit-ui/SKILL.md) to check a flow or review a change.
