# Orchideskit roadmap

Orchideskit helps a collector identify each orchid and remember what happened to it over time. The collection stays on the collector’s computer, on Windows 11 or Linux.

## Active milestone

[M2 — Orchid photo diary](02-bloom-photos.md#handoff) · [M2-01a Add and date profile photos](02-bloom-photos.md#m2-01a-add-and-date-profile-photos) is in progress. Both native pickers passed. See the [desktop review](02-bloom-photos.md#m2-01a-native-file-selection) for remaining gaps.

## M1 — A usable orchid collection · Done

The collector can start with just the name on a tag, tell two plants with the same name apart and find either one again.

- **Scope:** Name search, editable profiles, dated history, links between divisions and their source, archiving, local backup and recovery.
- **Why first:** With more than 100 orchids and no personal numbering system, the collector needs to know which plant a record belongs to before building a history around it.
- **Builds on:** The original app already saves each plant with its own ID, even when names repeat.

The [M1 plan](01-collection-management.md) records completed stories, acceptance checks and verification results.

## M1.5 — Desktop experience · Done

The collector can record a completed activity once for one or several orchids, review each plant’s history and edit several details together without losing her place.

- **Scope:** [B — Workspace](../design/sketches/b-workspace.webp) is the default. Combine sidebar navigation, a unified profile editor and a timeline. Select plants for each activity without defining groups or locations. Use [Activity](01.5-desktop-experience.md#activity) to review, edit, remove or restore events across plants. Use a [freely resizable desktop workspace](../design/README.md#desktop-window-sizing) in both themes.
- **Why here:** M1 gives us complete tasks to evaluate. Improve them before photos and care management add more controls.
- **Builds on:** M1 collection management, including history. The workspace must feel complete without photos.

The collector approved the [Phase 0 native workspace](01.5-desktop-experience.md#phase-0--workspace-foundation-and-visual-transition). Browsing, finding and adding orchids, [backup and recovery from More](01.5-desktop-experience.md#m15-04-verification) and [archiving and restoring orchids](01.5-desktop-experience.md#m15-05-verification) are complete. Resizing and reopening the workspace passed on Linux.

On Windows 11, [minimum size and the divider](01.5-windows-validation.md#w02b-evidence), [snap and reopen in both builds](01.5-windows-validation.md#w02c-evidence), [collection protection](01.5-windows-validation.md#w03--protect-collections-on-windows) and [the current workspace](01.5-windows-validation.md#w04--exercise-the-current-workspace) passed. The VM also passed [Native AOT publish](01.5-windows-validation.md#w01b-evidence), [published startup and restart](01.5-windows-validation.md#w01d-evidence), [Narrator with a listener](01.5-windows-validation.md#w05e-evidence) and [global focus in all three calendars](01.5-windows-validation.md#calendar-focus-in-orchideskit). **24 checks passed.** The collector deferred the [two-display check](01.5-windows-validation.md#w02d-evidence) beyond M1.5.

**[M1.5-V04c — Native visual checkpoint](01.5-desktop-experience.md#v04c-collector-review) · Done.** The [full-width Add row](01.5-desktop-experience.md#m15-v04c-add-row-verification), [stable navigation](01.5-desktop-experience.md#m15-v04c-navigation-verification), [Edit details and More menus](01.5-desktop-experience.md#m15-v04c-menu-verification), [grayscale text rendering](01.5-desktop-experience.md#m15-v04c-typography-verification), [stable History position](01.5-desktop-experience.md#m15-v04c-history-verification), [linked heading focus](01.5-desktop-experience.md#m15-v04c-heading-verification), [acquisition date color](01.5-desktop-experience.md#m15-v04c-date-verification), [classification badge placement](01.5-desktop-experience.md#m15-v04c-badge-verification), [inset Classify orchid list](01.5-desktop-experience.md#m15-v04c-choice-list-verification), [shared vertical scrollbars](01.5-desktop-experience.md#m15-v04c-scrollbar-verification) and [Back in the header](01.5-desktop-experience.md#m15-v04c-back-verification) are verified on Linux. The collector approved all seven individual checks and the complete native workspace.

[Shared controls and typography](01.5-desktop-experience.md#m15-v01-verification), the [persistent list scrollbar](01.5-desktop-experience.md#m15-v02a-verification), the [resize divider](01.5-desktop-experience.md#m15-v02b-verification), [navigation and list appearance](01.5-desktop-experience.md#m15-v03a-verification), [search](01.5-desktop-experience.md#m15-v03b-verification), [on-demand Add](01.5-desktop-experience.md#m15-v03c-verification), [repeated adds](01.5-desktop-experience.md#m15-v03d-verification), [draft preservation](01.5-desktop-experience.md#m15-v03e-verification), the [Edit details menu](01.5-desktop-experience.md#m15-v04a-verification) and [profile presentation](01.5-desktop-experience.md#m15-v04b-verification) passed their initial checks.

The [plant timeline](01.5-desktop-experience.md#m15-06-verification) keeps the current event in view as the window changes size. [Add event](01.5-desktop-experience.md#m15-07-verification) records one event for the selected orchid, including in Archive. [Edit](01.5-desktop-experience.md#m15-08-verification) follows a corrected event to its new date and preserves its recording time. [Add child](01.5-desktop-experience.md#m15-09-verification) links new orchids to a saved division from the mother’s timeline. The separate History window has been retired.

[Select orchids](01.5-desktop-experience.md#m15-10-verification) keeps checked plants across searches. Review every name and ID, remove a plant from the selection or undo the removal even when the search has no matches.

[Record one session for several orchids](01.5-desktop-experience.md#m15-11-verification) saves one event per recipient in a single transaction. Expand the confirmation in History to check the names and IDs. Each mother’s Division has its own **Add child** action.

[Activity and Review entries](01.5-desktop-experience.md#m15-12-verification) find the exact save and show its recording time to the minute. Expand a session to check each orchid’s name and ID.

[Inspect a plant and correct an entry](01.5-desktop-experience.md#m15-13-verification) lets you return to your place in Activity and preview a change to one event. The correction appears in the plant’s History and stays in the original session.

[Edit several entries](01.5-desktop-experience.md#m15-14-verification) lets you correct a batch. You can remove and restore [one event](01.5-desktop-experience.md#m15-15-verification) or [a selection](01.5-desktop-experience.md#m15-16-verification).

[Edit a profile](01.5-desktop-experience.md#m15-17-final-verification) brings all six fields together. [Switching orchids or closing with unsaved edits](01.5-desktop-experience.md#m15-18-verification) offers Save, Discard and Cancel. A failed save keeps the draft open.

The [stacked profile](01.5-desktop-experience.md#m15-v06-verification) now fills the available width. On wide windows, History stays beside the profile in the existing 40/60 split.

[Pest control](01.5-desktop-experience.md#m15-20-verification) is the sixth event type. Record a treatment for one orchid or several selected orchids.

[History icons](01.5-desktop-experience.md#m15-v07-verification) now distinguish all eight event categories by shape and color in both themes. All 34 in-scope stories and the [milestone review](01.5-desktop-experience.md#milestone-review) are complete. The collector accepted the [Linux Close limitation during file replacement](01.5-desktop-experience.md#native-review-after-d105-and-d106) (D109).

[A — Table](../design/sketches/a-native.webp) is an optional comparison view for **after M1.5**; its target milestone is still open.

**Deferred Linux accessibility checks.** [Verify spoken feedback with a listener (D110)](01.5-desktop-experience.md#deferred-linux-spoken-feedback), including [the collapsed Event type list (D108)](01.5-desktop-experience.md#deferred-linux-event-type-selection). The saved selection was correct. Both listening checks remain open beyond M1.5 and do not block M2.

## M2 — Orchid photo diary · Scope approved

The collector can browse one orchid’s [photo diary](02-bloom-photos.md#m2-04-browse-an-orchids-photo-diary) by date, one photo at a time, to inspect its roots at repotting or revisit a flowering. Each child from a division starts with its own empty albums.

- **Scope:** Add files from disk to **Profile photos**. Attach [event photos](02-bloom-photos.md#m2-02-manage-event-photos) while recording an event or later from History. The first profile photo becomes the main picture and [sidebar thumbnail](02-bloom-photos.md#sidebar-thumbnails). If [removed](02-bloom-photos.md#removing-a-photo), the next profile photo in diary order takes its place. Show [optimized copies](02-bloom-photos.md#originals-and-optimized-copies) first and open originals on request. Choose whether to [include photos in a backup](02-bloom-photos.md#backup-choices-and-safeguards). Including them lets the collector recover both albums, originals, edits and the main photo choice even if the downloads are gone.
- **Why next:** A picture of the whole plant can help identify it. Dated photos let the collector look back at details she may have missed in her notes.
- **Builds on:** The M1.5 workspace, M1’s [dated history](01-collection-management.md#m1-12-record-plant-history) and [backup and recovery](01-collection-management.md#m1-09-back-up-the-collection). Correcting a bloom’s date should not detach its photos.

The collector can select JPEG, PNG and WebP files from disk, including downloads from Google Photos. No account connection is needed. See the [approved walkthrough](02-bloom-photos.md#collector-walkthrough), [offline design sketch](../design/sketches/m2-photo-diary.html) and [M2 decisions](02-bloom-photos.md#decision-log). The [backlog](02-bloom-photos.md#backlog) retains the original bloom story (M1-13).

## M3 — Care management · Planned

The collector can see which orchids need attention next and record when the work is done.

- **Scope:** Plan care tasks, such as repotting, and record their completion. Confirm which tasks the collector wants to track and whether any need reminders.
- **Why next:** Once the collector can look back at a plant’s history, the next priority is using it to plan future care.
- **Builds on:** M1’s [plant history](01-collection-management.md#m1-12-record-plant-history). Care planning should work without assigning plants to locations.

## M4 — Distribution · Planned

The collector can install and update Orchideskit on Windows 11 or Linux without developer tools or loss of collection data.

- **Scope:** Installation and upgrades that preserve existing records, photos and care plans.
- **Before wider distribution**, include a clear notice for prospective users. “Orchideskit is a hobby project. Use it at your own risk. Keep a separate backup of your collection and photos.”
- **Why next:** Once the app covers collection management and routine care, the collector should be able to set it up and keep it current independently.
- **Builds on:** [Native builds](../../README.md#native-builds), data-preserving upgrades and local backup and recovery.

## M5 — Locations · Planned

The collector can find a physical plant and see which orchids share a spot, such as the east windowsill.

- **Scope:** Record, change or clear a plant’s location. Combine a location filter with name search and find plants with no location recorded.
- **Why later:** Name search meets the current need. Grouping by location comes after care management and distribution.
- **Builds on:** M1 profiles and search. The deferred stories retain their IDs: [M1-05 Record location](01-collection-management.md#m1-05-record-location) and [M1-08 Filter by location](01-collection-management.md#m1-08-filter-by-location).

## Later ideas

**Correcting the wrong orchid · Unscheduled.** Consider moving a photo to another plant or saving the original to disk when the download is gone. M2 allows moves between events on the same orchid.

**Plant passport · Unscheduled.** Consider including selected [profile photos](02-bloom-photos.md#m2-01-add-photos-to-an-orchid-profile) of the individual orchid in a PDF passport. Decide the contents and export workflow when planning that feature.
