# Milestone 2 — Orchid photo diary

**Scope and [collector walkthrough](#collector-walkthrough) approved · 2026-12-29.** [Roadmap](README.md) · [M1.5 review](01.5-desktop-experience.md#milestone-review) · [Decision log](#decision-log) · [Handoff](#handoff)

The collector wants to look back through one orchid’s photos to see how it looked at a particular time. What did the roots look like at the last repotting? How many flowers opened last spring? She can choose files from her computer, including downloads from Google Photos (D111).

## Scope

Each orchid has two albums (D112–D116).

- **Profile photos.** Add pictures directly from disk without recording an event. Suggest the capture date from EXIF when available and let the collector specify the date. The first profile photo becomes the main photo automatically. Choose another at any time with **Set as main photo**. The profile and [sidebar thumbnail](#sidebar-thumbnails) show the same choice ([M2-01](#m2-01-add-photos-to-an-orchid-profile)).
- **Event photos.** Attach photos while recording an event or add them later from History. Photos are optional and take their date from the event. Group pictures by the specific event, even when two events have the same date and type ([M2-02](#m2-02-manage-event-photos)).

In either album, the collector can [remove a mistaken upload](#removing-a-photo), replace a picture, [crop, rotate or reset its edits](#m2-03-crop-and-rotate-photos). Both albums stay editable in Archive. An event photo can move to another event on the same orchid. Moving between albums or orchids and exporting originals are outside M2.

**[Photo diary](#m2-04-browse-an-orchids-photo-diary).** Browse by date and view one photo at a time in the workspace or full screen. Zoom in, pan across the picture and fit it back to the window using the keyboard or pointer (D134, D137). [M1-13](#m1-13-keep-bloom-photos) keeps each flowering’s pictures with its Bloom. A dedicated comparison view is outside M2 (D123).

**Divisions.** A new child orchid starts with two empty albums and the sprout in the sidebar. The mother keeps her photos, including any attached to the Division event. Follow the existing [Mother link](01.5-desktop-experience.md#m15-09-follow-divisions-and-add-children) to see her diary.

**Later idea.** A future [PDF plant passport](README.md#later-ideas) could include photos from the plant’s Profile photos album. Passport design and PDF export are outside M2.

Show an [optimized copy](#originals-and-optimized-copies) first in both albums and on the profile. **Open original** shows the full-resolution image on request. The collector can [include photos in a backup](#backup-choices-and-safeguards) to recover both albums, originals, edits and the main photo choice without access to the downloads.

Keep [B — Workspace](../design/README.md#desktop-direction) as the default. Follow the [M2 photo diary design](../design/README.md#m2-photo-diary) for photos. A plant without photos still has a complete profile and History.

### Adding photos

Choose one or more JPEG, PNG or WebP files from disk (D130). In either album, identify any unreadable files by name. Let the collector continue with the valid selection or cancel. If none are readable, explain how to choose other files. Keep an event draft intact throughout (D131).

Compare original file contents, regardless of filename or saved edits. Warn about repeats within the selection or already in this orchid’s album, including on another event. Let the collector skip each repeat or add it anyway. Each accepted copy can be edited and removed independently (D132, D138).

Keep **Add photos** available after every import on the profile and each eligible History row. In an empty profile album, the first accepted picture in review order becomes main, even if a different picture sorts first by date. Replacing a picture keeps its album, event if applicable, date, caption, position and main status. Start the new image without the previous crop or rotation (D139).

Each picture can have a short caption of its own. For example, two photos of one Repotting might say “Roots before trimming” and “New roots near the crown”. Changing a caption leaves the event note alone (D133).

### Sidebar thumbnails

**Approved · B (D118).** Show the main profile photo beside the orchid’s name so the collector can distinguish plants with the same name. The [desktop row design](../design/README.md#m2-sidebar-thumbnails) reserves a 32 DIP square for the thumbnail or sprout. Keep IDs aligned and the minimum row height at 40 DIPs. Let long names wrap as the sidebar narrows.

[Open the offline comparison](../design/sketches/m2-sidebar.html) or [view both options](../design/sketches/m2-sidebar.png). Choose **B only** and switch between Vanda Blue #124 and #123. Try **Narrow list** with the long Cattleya name. The sketch uses fictional plants.

### Removing a photo

**Remove photo** asks for confirmation in both albums (D124). Identify the picture and orchid, explain that removal cannot be undone in the diary and offer **Cancel** and **Remove**. On confirmation, delete the app’s stored original, optimized copy and edits for that picture. Leave the file the collector selected on disk, other photos and existing backups untouched. There is no photo trash or Undo.

When the main photo is removed, choose the next picture in **Profile photos** in diary order. Wrap to the first picture if the removed one was last. With May, April and March in view, removing April as the main photo selects March. Removing March next selects May. Update the profile and sidebar together. If no profile photos remain, show the sprout in both places, even if the orchid has event photos (D125, D128).

Removing a photo leaves the event intact. Removing a whole event through [Activity](01.5-desktop-experience.md#d98-recoverable-event-removal) hides its pictures from the diary. Keep them for restoration and full backups. Restoring it brings back the pictures still attached when it was removed.

## Photo diary design

[Open the offline sketch](../design/sketches/m2-photo-diary.html) to try the profile, import review, diary and shared event at both window sizes. The [desktop guide](../design/README.md#m2-photo-diary) explains what the sketch simulates. The collector approved the updated diary sketch on 2026-12-31. The grid selects a picture within the same viewer.

On the orchid profile, place **Add photos** near **Edit profile**. Open the file picker directly for Profile photos. Show the main picture in a large square beside the plant name and ID when space permits. Keep the sprout compact on an empty profile (D136). **View photos** opens the two albums. In History, **Add photos** targets that row’s event. Once photos exist, **2 photos** opens that event in Event photos.

### History and diary entries

**Approved · All below the note (D135).** Show every square preview below the History note, wrapping onto more rows as needed. When there’s no note, place the pictures directly under the event type and date. Selecting a preview opens that exact picture in the diary.

Use the [History text styles](../../src/Orchideskit/TimelineRow.axaml#L52-L61) in the diary’s event list and photo heading. Show the date in smaller, muted text beside the event type. Put the note on its own line in regular body text so it distinguishes events with the same type and date.

**New events.** Offer **Add photos** in the event editor. Show the selected pictures with the draft so the collector can check them before saving. For a [multi-orchid session](01.5-desktop-experience.md#m15-11-record-one-session-for-several-orchids), show each plant’s name and ID beside its own photo selection. Never automatically attach one plant’s photos to the whole group.

### Diary layout

**One gallery (D158).** M2-01b implements the [profile diary](#d159-profile-diary) from scene 3 of the [diary sketch](../design/sketches/m2-photo-diary.html). **View photos** opens the selected orchid’s diary on **Profile photos**. Follow the [shared interaction rule](../design/README.md#one-interaction-for-the-same-task) when adding **Event photos**. A History picture will open the same viewer on that picture. Repeat the checks below in M2-04 with both albums.

| Target in the running app | Story and check |
| --- | --- |
| Orchid name and ID, album tabs, dated list and large selected photo | [M2-04a](#m2-04a-browse-both-albums-by-date) · Compare with scene 3 of the sketch. |
| Arrows, position, caption, zoom, fit and original | [M2-04b](#m2-04b-inspect-previews-and-originals) · Inspect the same picture after resizing. |
| Dark full screen with the same picture, controls and return position | [M2-04c](#m2-04c-view-full-screen-and-return-to-history) · Compare with F in scene 3. |

**Selected photo actions (D157) · Sketch approved 2026-12-31.** Offer **Edit photo** and **Remove photo** in the diary and full screen. Only a profile picture can be main (D113). Mark **Main photo** on the current choice and offer **Set as main photo** on other profile pictures. Keep event pictures with their event. Confirm removal with the matching picture and **Cancel** focused. Use one action row below the viewing controls in both modes. Match the icons and labels of **Open original**. Keep **Edit photo**, the profile main choice and **Replace photo** together. Separate **Remove photo** at the far end. Use a filled star and a static **Main photo** label for the chosen picture. Wrap the commands without changing their order.

Open **2 photos** on a Repotting in History. Show that event in **Event photos** with the orchid’s name and ID still visible. Keep the collection list alongside the diary. Place the dated list beside the viewer at regular width and below it at narrow width. Wrap the controls as needed and keep the selected entry in view.

Use the left and right arrows to step through the selected event’s photos. Show the position, such as **2 of 6**, and the current picture’s caption if present. In full screen, keep navigation within the same event. Exit to the same picture and restore focus to the full-screen control (D137).

Use **−** and **+** to zoom. Pan to inspect details. **Fit to window** resets zoom and pan and centers the whole picture without stretching it. The read-only indicator between the zoom controls shows **Fit** or the current zoom percentage.

**Open original** loads the full-resolution, unedited copy in the same viewer. **Back to preview** restores the edited picture and list position. Closing the diary returns focus to the action that opened it, with the same search, orchid and History position. If the opener disappeared, keep focus on the same event or profile with an available photo action.

**Event corrections.** Correct a Bloom to Repotting ([M1.5 D39](01.5-desktop-experience.md#decision-log)). Its photos follow the event to Repotting. The profile album and main photo stay the same.

### Photo dates

| Album | Date shown | Example |
| --- | --- | --- |
| Profile photos | Suggest the EXIF capture date for each file. Accept a year, month, day or unknown date. Allow corrections and clearing after import. Apply the [existing date rules](01-collection-management.md#m1-04-record-acquisition-date). | A downloaded photo taken in May 2025 keeps the chosen date even after a crop or rotation. |
| Event photos | Show the current event date, including its precision. Correct it on the event. | A photo taken on 14 May attached to **Bloom · 12 May** shows 12 May. Move it to a Bloom dated **June 2025** and it shows June 2025. |

For an unknown event date, show **Date unknown** even when the file has a capture date. Importing a photo never changes the event date. Avoid using the download date or file modification time as the capture date.

Use History order for events. Sort profile photos newest first, unknown last. Break ties in import order and keep that order within each event. Preserve it across restart and recovery. If type, date and note are indistinguishable, show a stable event identifier in the diary and destination choices, including accessible names (D140, D141).

## Collector walkthrough

Search for **Vanda Blue** using the two fictional plants from the [sidebar study](../design/sketches/m2-sidebar.html). Start #124 with empty albums and #123 with a main photo. Identify #124 by its ID and the note about a chip in the blue pot.

1. Add a picture of the chipped pot to #124. Check that it replaces the sprout on the profile and in the sidebar. Add a whole-plant picture and choose **Set as main photo**. Check one suggested date and enter the other manually. Switch to #123 and back. Both rows should still match their own profiles.
2. Record **Repotting · June 2025** with a root picture. Later, select a second root picture, the first picture again and an unreadable file from History. Skip the duplicate and continue with the new picture. Caption it “New roots near the crown”. Add a mistaken upload separately and remove it, cancelling once before confirming.
   Reopen **2 photos**, use the right arrow and check the caption. **Open original**, zoom in and pan to the crown. Choose **Fit to window**. Return to the same picture and then to the Repotting in History.
3. Add two Blooms. For **12 May 2026**, choose a close-up taken on 14 May. Check the plant ID and the 12 May event date. Rotate the close-up and crop it to the flower. Browse back to **21 May 2025** and check how many flowers were open.
4. Correct the 2026 event date. Find the photo at its new date. Add a child from a Division on #124 and check the child’s empty diary. Check #123 for unintended changes.
5. Back up with photos, remove access to the downloads and recover into a fresh collection. Verify the main picture, both albums, the corrected date and the separate child diary offline. Open the unedited flower and return to the saved crop. Check that the mistaken upload is still gone.
6. Make a separate backup without photos. Check that the collector can tell which backup contains the pictures before replacing anything. Cancel recovery and verify the diary is unchanged.

## Originals and optimized copies

Keep the two versions in separate folders (D117). In the [collection data directory](../../src/Orchideskit/App.axaml.cs#L95-L113), keep both photo folders under the database’s own `collection.db.files/` root ([D145](#d145-photo-storage-and-recovery)). The photo paths below are relative to that root.

| Location | Purpose |
| --- | --- |
| `Photos/Originals/` | Copy the selected file unchanged. Keep it even if the collector deletes the download. Use it for **Open original** and rebuilding previews. |
| `Photos/Optimized/` | Keep a reusable preview with the saved crop and rotation applied. Rebuild a missing or outdated preview from the original and saved edits. |
| `collection.db` | Track photo identity, album, orchid, event when applicable, date rules, caption, main photo choice and edits. Files with the same name must stay distinct. |

**Preview size.** Use a maximum long edge of 2,048 pixels, preserve proportions and never enlarge small images. Generate previews in the background on import and after edits. Reuse them when browsing. See the [M2-00b measurements](#m2-00b-implementation-review). Check larger batches with real photos in the album screens. If necessary, prioritize visible photos and defer the rest.

### Backup choices and safeguards

**Decided (D127).** In [More → Back up](../../src/Orchideskit/MainWindow.BackupRecovery.cs#L35), let the collector choose whether to include original photos in the portable backup. The [automatic safety copy](../../src/Orchideskit/OrchidStore.Recovery.cs#L154) always includes originals.

**Agreed safeguards (D129).** Start each manual backup with **Include photos** checked. If the collector clears it, explain “This backup will save your collection and history. You won’t be able to restore your photos from it.” Identify the choice on completion and again before recovery. Making either backup leaves the live diary unchanged.

| Manual backup | Recovery result |
| --- | --- |
| With photos | Recover the database and all its originals together, including archived plants and photos needed to restore removed events. Rebuild previews from saved edits. If a required original is missing, report the failure and offer a retry. Never silently switch to a backup without photos. |
| Without photos | Recover the plants and history with empty albums and no main photo. Warn before replacing a collection that has photos. Never reuse pictures from the previous collection, even for matching IDs. |

Keep the existing [recovery routes](../../README.md#back-up-and-recover) for older photo-free `.db` backups and damaged collections. Keep automatic safety copies independent of the manual choice. Before replacing a working collection, verify that its safety copy can restore the previous records **and** photos. Stop if that fails. At damaged startup, preserve the damaged database and associated files together for possible repair. Only a verified safety copy offers undo.

**Incomplete live diary (D142).** If SQLite opens but an original is missing, a verified full safety copy may be impossible. Offer a separate recovery path with explicit confirmation. Validate the incoming backup and preserve the current records and every surviving file together for repair before replacing anything. Explain the loss and the absence of verified undo. Stop if preservation fails. A failed copy, inaccessible folder or full disk alone never permits this exception.

**[D145](#d145-photo-storage-and-recovery) sets the storage and recovery rules** for the portable format, intentional omission, original validation, upgrade compatibility and recovery after interruption. Isolate live files, staging, safety copies and preserved collections even for databases sharing a directory. Retain the [existing recovery protections](../../README.md#back-up-and-recover) from M1 D25–D27 and M1.5 D106–D107.

## Backlog

**15 stories.** The four group rows preserve the original IDs and links. Work through the individual stories in dependency order. Use the viewer in M2-04b to check crops in M2-03. Finish with M1-13 across both albums.

| Story | State | Needs |
| --- | --- | --- |
| [M2-00 Keep and recover original photos](#m2-00-keep-and-recover-original-photos) | Group | M2-00a–M2-00d |
| [M2-00a Store photo identities and upgrade collections](#m2-00a-store-photo-identities-and-upgrade-collections) | Done | [M1.5-04](01.5-desktop-experience.md#m15-04-back-up-and-recover-from-more) |
| [M2-00b Import originals and rebuild previews](#m2-00b-import-originals-and-rebuild-previews) | Done | M2-00a |
| [M2-00c Create and validate backups](#m2-00c-create-and-validate-backups) | Done | M2-00b |
| [M2-00d Recover records and photos together](#m2-00d-recover-records-and-photos-together) | Done | M2-00c |
| [M2-01 Add photos to an orchid profile](#m2-01-add-photos-to-an-orchid-profile) | Group | M2-01a–M2-01c |
| [M2-01a Add and date profile photos](#m2-01a-add-and-date-profile-photos) | Done | M2-00d, [M1.5-01](01.5-desktop-experience.md#m15-01-browse-without-leaving-the-list) |
| [M2-01b Choose and remove the main photo](#m2-01b-choose-and-remove-the-main-photo) | Done | M2-01a |
| [M2-01c Show sidebar thumbnails](#m2-01c-show-sidebar-thumbnails) | Done | M2-01b |
| [M2-02 Manage event photos](#m2-02-manage-event-photos) | Group | M2-02a–M2-02c |
| [M2-02a Attach photos in the editor and History](#m2-02a-attach-photos-in-the-editor-and-history) | Done | M2-01c, [M1.5-08](01.5-desktop-experience.md#m15-08-correct-one-event) |
| [M2-02b Correct event photos](#m2-02b-correct-event-photos) | Done | M2-02a, [M1.5-15](01.5-desktop-experience.md#m15-15-remove-and-restore-one-event) |
| [M2-02c Keep photos separate across sessions and divisions](#m2-02c-keep-photos-separate-across-sessions-and-divisions) | Done | M2-02a, [M1.5-11](01.5-desktop-experience.md#m15-11-record-one-session-for-several-orchids), [M1.5-09](01.5-desktop-experience.md#m15-09-follow-divisions-and-add-children) |
| [M2-04 Browse an orchid’s photo diary](#m2-04-browse-an-orchids-photo-diary) | Group | M2-04a–M2-04c |
| [M2-04a Browse both albums by date](#m2-04a-browse-both-albums-by-date) | Done | M2-02b, M2-02c |
| [M2-04b Inspect previews and originals](#m2-04b-inspect-previews-and-originals) | Done | M2-04a |
| [M2-04c View full screen and return to History](#m2-04c-view-full-screen-and-return-to-history) | Done | M2-04b |
| [M2-03 Crop and rotate photos](#m2-03-crop-and-rotate-photos) | Done | M2-04b |
| [M1-13 Keep bloom photos](#m1-13-keep-bloom-photos) | Done | M2-03, M2-04c, [M1-12](01-collection-management.md#m1-12-record-plant-history) |

## Stories and acceptance checks

Keep the [original photo story](01-collection-management.md#m1-13-keep-bloom-photos) under its existing ID. The following checks apply to both entry points.

- C01 Use a [backup with photos](#backup-choices-and-safeguards) for photo recovery checks unless the check explicitly calls for a backup without photos.
- C02 Identify the orchid by ID. For an event photo, also identify the exact event on that orchid. Follow the [photo date rules](#photo-dates) and keep partial and unknown event dates intact ([M1 D23](01-collection-management.md#decision-log)).
- C03 In both albums, [select several files](#adding-photos) including an unreadable one. Identify the problem file. Cancel once, then continue with the valid files and verify each is saved once. With no valid files, keep the draft and collection unchanged.
- C04 Select the same original under a different name in the same album. Verify the warning within a batch and across imports. Skip once, then allow a second copy. Change one caption and verify the other stays independent. Different files sharing a name must not trigger the warning. Check that the other album and a same-name orchid are independent.
- C05 Leave one photo uncaptioned. Add, edit and clear a caption on another. Verify the change after reopening and check that other captions, dates, profile notes and event notes stay unchanged.
- C06 Keep keyboard and pointer access in both themes at [720×600 and 1280×800](../design/README.md#desktop-window-sizing), including larger text. Check focus and reading position on return.
- C07 On cancellation or failed save, leave the collection unchanged. Explain how to retry. If only the display refresh fails after a save, reload without adding a second copy ([M1.5 D40](01.5-desktop-experience.md#decision-log)).
- C08 In the album under test, try [Remove photo](#removing-a-photo). Cancel once, then confirm. Reopen and check the photo is gone from the album, with no entry in Recently removed. Preserve other pictures, including an accepted duplicate, the source file on disk and any underlying event, even when removing its last picture. Repeat for both albums in the diary in M2-04a.
- C09 Interrupt a write or run out of space. After restart verify either the complete previous state or the complete saved change, including records, originals and edits. Check cleanup, preview rebuilding and retry without duplicates. Preserve sources and unrelated copies. A failed overwrite must preserve the previous backup.
- C10 Replace a captioned, edited picture. Cancel, fail and retry. Keep the old picture until success. Verify the replacement’s unedited framing, unchanged caption, date, position and associations. Confirm the old app copies are gone and both source files untouched.
- C11 Switch orchids, recover a different collection with matching IDs or close while images are loading. Late work must never display or write stale pictures. Keep the collection lock until all work using the collection has finished.

### M2-00 Keep and recover original photos

Follow the approved Tier 3 [storage and recovery decision](#d145-photo-storage-and-recovery). Verify each story separately, using prepared collections for features whose screens come later. Repeat the visible recovery checks with the finished albums in [M1-13](#m1-13-keep-bloom-photos).

#### M2-00a Store photo identities and upgrade collections

Decisions D113, D116, D117, D124, D127, D129, D130, D133, D139, D140, D142, D143, D145. Begin with the [backup safeguards](#backup-choices-and-safeguards) and [storage layout](#originals-and-optimized-copies). Keep photo-free backup and recovery working here. M2-00b through M2-00d exercise file import, backup and recovery with photos.

Checks C02.

References [Migrations](../../src/Orchideskit/OrchidStore.Migrations.cs), [Backup store](../../src/Orchideskit/OrchidStore.Backup.cs), [Upgrade specs](../../tests/Orchideskit.Tests/Specs/Persistence/PestControlMigrationSpecs.cs), [Prior test updates](01.5-desktop-experience.md#m15-20-spec-gate).

- [x] Upgrade a collection without photos. Check active and archived orchids, History and Recently removed. Start with empty albums and keep older backup files unchanged.
- [x] In a fresh collection and an upgraded one, reopen prepared photo records for two same-name orchids and two same-date events. Verify each photo’s identity, album, orchid ID and applicable event ID. Check dates, captions, main picture and saved edits.
- [x] Interrupt the upgrade. Reopen the previous collection intact, then retry and verify the same records without duplicates.
- [x] Reopen and write after a v12 upgrade. Preserve IDs, divisions, sessions and removal times. Reject mismatched event owners, other plants’ main photos, event photos as main and multiple mains for one plant.
- [x] Back up and recover a current photo-free collection and recover a legacy backup. Verify unchanged sources, safety-copy undo and rejection of newer versions. List any passing test changes for human approval, preserving historical fixtures and rollback expectations.

#### M2-00b Import originals and rebuild previews

Decisions D117, D130, D133, D138, D143, D144, D145, D146. Use local files and prepared records. Check the [preview size](#originals-and-optimized-copies) on both platforms with representative phone photos.

Checks C02, C07, C09.

References [Data directory](../../src/Orchideskit/App.axaml.cs), [File boundary specs](../../tests/Orchideskit.Tests/Specs/Persistence/FilesystemAndPlacementBoundarySpecs.cs), [Hard-link specs](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoHardLinkSpecs.cs).

- [x] Import JPEG, PNG and WebP on Linux and Windows 11. Reopen offline and check each original, preview and caption. Repeat after recovery in M2-00d.
- [x] Import two different files with the same name. Remove the downloads and reopen offline. Each photo has its own unchanged original and a separate optimized copy.
- [x] Reuse an existing preview. Lose a preview and rebuild it without reimporting. If resizing fails, keep the original available and offer a retry. If the original is missing, report that clearly and never present the preview as the original.
- [x] Interrupt import, including a full disk. Reopen with a consistent collection and a usable previous backup. Retry without duplicates.
- [x] Check orientation before display or editing. Try large phone images, a large selection, wrong extensions, truncated data, malformed metadata and excessive dimensions. Handle failures without losing readable photos or inventing a date.
- [x] Reject hard-linked files at the [D146 boundaries](#d146-hard-linked-files). Preserve both names and retry after unlinking.

#### M2-00c Create and validate backups

Decisions D117, D124, D127, D129, D142, D143, D145, D146, D147, D148. Use [More → Back up](#backup-choices-and-safeguards) with prepared records for both albums, an archived plant and a removed event.

Checks C01, C02, C06, C07, C09.

References [Backup store](../../src/Orchideskit/OrchidStore.Backup.cs), [Backup specs](../../tests/Orchideskit.Tests/Specs/Persistence/BackupRecoveryEdgeCaseSpecs.cs).

- [x] Include photos by default. Verify the backup contains all required originals byte for byte, including those for the archived plant and removed event. Check the completion message and unchanged live diary.
- [x] Make a backup without photos. Check the warning, completion message and unchanged live diary. Start another backup and check that **Include photos** is selected again.
- [x] Distinguish a deliberate omission from damage. A missing required original must never produce a successful full backup. Report the failure and offer a retry.
- [x] Interrupt backup, including a full disk. Reopen with a consistent collection and a usable previous backup. Retry without duplicates.
- [x] Inspect a photo-free backup for leftover originals, previews, photo records, captions, edits and main choices. Confirm none travel with it.
- [x] Start backup during simulated import, replacement, editing and removal. Inspect each snapshot for a single consistent point in time. Repeat through recovery in M2-00d. Keep the prior destination intact on failure. Reject managed photo destinations and aliases. Repeat the [Close and lock checks](../../tests/Orchideskit.Tests/Specs/Workflows/BackupCloseSpecs.cs).

#### M2-00d Recover records and photos together

Decisions D117, D127, D129, D130, D133, D140, D142, D143, D145, D146, D147, D148, D149. Use [More → Recover](#backup-choices-and-safeguards) on prepared collections with both albums, main choices, edits and matching IDs. Verify stored state and files here. M1-13 repeats the checks on screen, including sprouts and stale thumbnails.

Checks C01, C02, C06, C07, C09.

References [Recovery UI](../../src/Orchideskit/MainWindow.BackupRecovery.cs), [Backup store](../../src/Orchideskit/OrchidStore.Backup.cs), [Recovery specs](../../tests/Orchideskit.Tests/Specs/Workflows/BackupAndRecoveryWorkflowSpecs.cs).

- [x] Recover JPEG, PNG and WebP on a second computer without downloads or previews. Verify each original byte for byte, rebuild previews and check associations, edits and captions offline.
- [x] Open the intentional photo-free backup over a collection with photos. Check the warning and cancel once. Confirm on retry. Verify plants and history, empty albums and no main picture. Recover the automatic safety copy and verify both albums, edits and main pictures return.
- [x] Back up from **More** with an archived orchid and a removed event. Recover offline, restore the event and verify its original pictures. Check the archived orchid’s main photo.
- [x] Recover an older photo-free backup over a collection with matching IDs. Verify empty albums and no references to previous pictures. Use **More → Recover** on the displayed safety copy to bring the previous records, originals, edits and main photos back together.
- [x] Cancel replacement, then try an incomplete backup and a failed safety copy. Keep the current collection intact. Interrupt replacement, including a full disk. Reopen and verify a consistent collection and a usable previous backup. Retry without duplicates.
- [x] Exercise [damaged startup recovery](../../README.md#back-up-and-recover). Reject an invalid backup before replacing anything. Recover a valid one and verify that the damaged database and its photos remain available separately for repair.
- [x] With healthy SQLite and a missing live original, cancel the separate recovery path, then complete it from a valid backup. Check all surviving files and records remain available separately without an undo claim. Fail preservation and verify nothing was replaced.
- [x] Reject invalid photo links, unsafe paths and changed or missing originals before replacement. Recover between databases sharing a parent directory. Verify no file leaks between them, including after interrupted replacement and retry.

### M2-01 Add photos to an orchid profile

Start on the profile. Check the main picture there before exercising the same choice in the sidebar.

#### M2-01a Add and date profile photos

Decisions D111, D112, D113, D116, D117, D131, D132, D133, D138, D139, D140, D141, D150, D151, D152, D154. Apply the shared checks for [file selection, duplicates and captions](#adding-photos) to Profile photos.

Checks C02, C03, C04, C05, C06, C07, C09.

References [Diary design](../design/README.md#m2-photo-diary), [Profile](../../src/Orchideskit/MainWindow.Profile.cs), [Profile specs](../../tests/Orchideskit.Tests/Specs/Workflows/ProfileEditWorkflowSpecs.cs).

- [x] Start with two same-name orchids and no events. Choose a file from disk on one profile. Reopen offline without the source file. Only that orchid shows the photo and both histories remain empty.
- [x] Accept an EXIF capture date, override another and manually date a picture with no usable EXIF. Leave a fourth undated. After reopening, each photo shows the chosen date or **Date unknown**.
- [x] Add a second photo after recording a Bloom. The first photo remains available and neither profile photo is automatically attached to the Bloom.
- [x] Cancel the picker and try an unreadable file. Neither attempt changes the collection or the source files. Retry with a valid file.
- [x] Add more pictures to a populated profile, including in Archive. Correct a saved date to year, month and day precision, then clear it. Reject invalid and future dates. Reopen after each change without changing the main choice.

#### M2-01b Choose and remove the main photo

Decisions D113, D119, D121, D124, D125, D128, D136, D139, D140, D154, D155, D156, D157, D158, D159, D160. Check [removal](#removing-a-photo) on the profile, including a photo with prepared edits. M2-01c repeats the selection and fallback checks with the sidebar visible.

Checks C01, C02, C06, C07, C08, C09, C10, C11.

References [Diary design](../design/README.md#m2-photo-diary), [Profile heading](../../src/Orchideskit/ProfileTitle.axaml), [Layout specs](../../tests/Orchideskit.Tests/Specs/Workflows/ProfileWidthSpecs.cs).

- [x] Check [192 DIP album previews](#m2-01b-album-layout-review) at both window sizes with landscape and portrait photos.
- [x] Compare the running [profile diary](#d159-profile-diary) with scene 3. Select a second picture, resize from wide to narrow and back, try the grid and cancel removal. Check the selected picture, actions and focus throughout.
- [x] Review the [profile viewer](#d160-profile-viewer) against scene 3 and F. Zoom and pan, fit the picture, open the original and return. Navigate in full screen, cancel removal and check the same selection and focus on exit.
- [x] The first profile photo becomes the main photo automatically. Adding more pictures leaves the current choice in place.
- [x] Choose the second picture as the main photo. Switch orchids, return and reopen. Only this orchid shows that picture as its main photo. Choose the first instead. Both pictures remain in Profile photos.
- [x] With May, April and March in diary order, cancel removal of the main photo in April. Confirm on retry. Verify March after restart, then May when March is removed, then the sprout when the album is empty.
- [x] After confirmed photo removal, verify the stored original, preview and edits are gone. Recover a new backup and verify they stay gone. Earlier backups remain unchanged.
- [x] Archive the orchid, back up and recover without the source downloads. The archived profile retains its photos and main photo choice. Restoring the orchid preserves both.
- [x] Start with a batch containing a skipped file and dates out of order. Make the first accepted picture main. Replace it and verify it remains main. Remove it among equal dates and again among undated photos. Verify the successor after recovery.

#### M2-01c Show sidebar thumbnails

Decisions D118, D119, D125, D128, D136, D139, D143, D144, D161. Use a prepared event photo until M2-02a supports attachments. Check the [sidebar design](#sidebar-thumbnails) as previews load.

Checks C02, C06, C11.

References [Row design](../design/README.md#m2-sidebar-thumbnails), [Rows](../../src/Orchideskit/OrchidResults.axaml), [Selection specs](../../tests/Orchideskit.Tests/Specs/Workflows/OrchidSelectionWorkflowSpecs.cs).

- [x] Add an event photo first. The sidebar still shows the sprout. Add the first profile photo and verify it becomes the main photo automatically. Adding more pictures leaves the current choice in place.
- [x] Give two same-name orchids different main photos. Change one and verify that only its profile and sidebar thumbnail update, including after restart. An orchid without a main photo shows the sprout even if it has event photos.
- [x] Add profile photos out of date order. With May, April and March displayed and April set as main, cancel removal and keep April. Confirm removal and verify March on the profile and sidebar after restart. Remove March to wrap to May, then May to see both sprouts. Removing a different picture never changes the main photo.
- [x] Check [option B](#sidebar-thumbnails) at regular width, at the 240 DIP minimum and back. Keep the 40 DIP minimum row height, wrap long names and keep IDs aligned. Verify a single accessible name with plant name and ID, visible selection and distinct keyboard focus. Clicking the image selects the row.
- [x] In **Select orchids**, check the same picture or sprout beside the name, ID and distinguishing note. Clicking the picture toggles the checkbox once. Keep one Tab stop for the list, move with arrows and toggle with Space. Keep checked plants across searches.
- [x] Filter, scroll and switch #124 → #123 → #124 while previews load. Verify each photo stays with its own ID, the list keeps its position and Enter still focuses the profile heading.
- [x] Replace the main picture. Check the profile and thumbnail update together even if a previous load finishes late. Verify both with a photo-heavy collection.

### M2-02 Manage event photos

Attach photos to individual events before testing corrections, sessions and family links.

#### M2-02a Attach photos in the editor and History

Decisions D112, D113, D114, D116, D126, D131, D132, D133, D135, D136, D138, D141, D162. Apply the shared checks for [file selection, duplicates and captions](#adding-photos) to Event photos. Show the selected pictures in the draft and follow the [History layout](#history-and-diary-entries).

Checks C02, C03, C04, C05, C06, C07, C09.

References [Diary design](../design/README.md#m2-photo-diary), [Editor](../../src/Orchideskit/EventWindow.axaml), [History row](../../src/Orchideskit/TimelineRow.axaml), [History specs](../../tests/Orchideskit.Tests/Specs/Workflows/HistoryAndDivisionWorkflowSpecs.cs).

- [x] Attach photos to Bloom, Repotting, Division, General note, Fertilizing and Pest control. Verify stored album membership and each History row here. Repeat in the diary in M2-04a. Leave automatic archive and restoration entries read-only.
- [x] Give two Blooms the same date and distinct notes. Add six pictures to the first. Verify that every preview wraps below its own note at narrow width, then widen again. Also check a photo on an event with no note.
- [x] Save a new event with a photo. Add a second photo later from History. Reopen and verify both pictures belong to the same single event. Recording without photos still works.
- [x] Cancel the picker and keep the event draft intact. Cancel the draft and verify no event or photos were saved. If saving fails, keep the draft and assignments for retry without partial entries or duplicates.
- [x] Repeatedly add to a populated History row on an archived plant. Distinguish two same-type, same-date events with no notes by keyboard and pointer. Verify each destination and keep the plant archived.

#### M2-02b Correct event photos

Decisions D115, D116, D121, D124, D139, D141. Check [permanent photo removal](#removing-a-photo) separately from reversible event removal.

Checks C01, C02, C06, C07, C08, C09, C10.

References [History](../../src/Orchideskit/MainWindow.Timeline.cs), [Removal specs](../../tests/Orchideskit.Tests/Specs/Workflows/EventRemovalWorkflowSpecs.cs).

- [x] Move a photo to the correct event on that plant. Verify only that photo moves and takes the destination date. Try a conflicting EXIF date, partial event date and unknown event date. Neither event changes date.
- [x] Replace one photo and remove another. Cancel first, then save. Unrelated pictures and source downloads stay untouched. A failed replacement leaves the old picture available.
- [x] Correct the date or event type. Photos follow the event. Permanently remove one photo, then remove and restore the event through [Activity](../design/README.md#activity-and-corrections). Only the remaining pictures return, including after backup and recovery.
- [x] Move between two otherwise indistinguishable events. Keep the caption and edits. Exclude removed events, other albums and other orchids from destinations. Verify removed events’ pictures are hidden until restoration.

#### M2-02c Keep photos separate across sessions and divisions

Decisions D113, D122, D126, D141, D143, D164. Show each recipient’s name and ID beside its own selection in the [event editor](#history-and-diary-entries).

Checks C01, C02, C06, C07, C09.

References [Event sessions](../../src/Orchideskit/OrchidStore.cs), [Session specs](../../tests/Orchideskit.Tests/Specs/Workflows/EventSessionWorkflowSpecs.cs).

- [x] During a shared session, assign different pictures to two same-name orchids and leave a third without photos. After reopening, verify each event has exactly the pictures chosen for its orchid ID.
- [x] Record one event for two same-name plants. Add a photo to just one entry. Only the intended event and orchid show it. Both profile albums and main photos remain unchanged.
- [x] Give a mother profile and event photos, including one on a Division. Add two children, then another later. Each starts with empty albums and no main photo. Add a photo to just one child. Follow the family links and verify the mother and siblings are unchanged, including after backup and recovery.
- [x] Remove a recipient after assigning pictures. Cancel and reopen with the original recipients and no abandoned attachments. Repeat removal and save. No picture follows a shifted row. Fail one recipient’s import during save, retain the draft and retry the entire session once.
- [x] Remove one photographed member in Activity. Bulk-correct the other dates, then restore that member. Verify dates, photos and original group membership. A linked Division blocks the whole removal selection, including its photos.

### M2-04 Browse an orchid’s photo diary

As a collector, I want to find an older picture and inspect the details I remember, even if I added the file much later.

#### M2-04a Browse both albums by date

Decisions D116, D120, D122, D123, D135, D140, D141, D157, D158, D165. Follow the [diary layout](#diary-layout) and [History text styles](#history-and-diary-entries).

Checks C02, C06, C08, C11.

References [Diary design](../design/README.md#m2-photo-diary), [History](../../src/Orchideskit/MainWindow.Timeline.cs), [History specs](../../tests/Orchideskit.Tests/Specs/Workflows/HistoryAndDivisionWorkflowSpecs.cs).

- [x] Open **View photos** from the profile. Compare the native workspace with the [diary layout](#diary-layout). Switch from Profile photos to Event photos and back. Keep the dated list and large viewer available.
- [x] With no Blooms recorded, open the selected plant’s photos. Find an older whole-plant view in Profile photos and a picture of the roots in Event photos. Keep the plant’s name and ID visible.
- [x] Add photos out of order. Browse each album by its [photo dates](#photo-dates), newest first, with undated entries last. Keep partial dates as entered. Identify each event by its type, date and available note. Two events on the same day remain separate.
- [x] Correct a date and find the same photo at its new position. Verify a same-name plant, mother or child never contributes pictures to this diary.
- [x] Verify the six recorded event types from M2-02a. Removed events and photos removed from either album stay out of the diary.
- [x] Enter from History. Keep the selected entry visible beside the viewer at regular width and below it at narrow width. Return to the same event, search and orchid.
- [x] Browse multiple profile photos, including tied and unknown dates. Verify order after recovery. Repeat the album removal checks in the diary. If a History preview was moved, removed or replaced, return focus to a usable action on that event.

#### M2-04b Inspect previews and originals

Decisions D117, D123, D133, D134, D136, D137, D140, D144, D157, D158, D166. Use a photo with prepared edits to check [viewer controls](#diary-layout). M2-03 repeats the check with edits saved in the app.

Checks C02, C06, C11.

References [Diary design](../design/README.md#m2-photo-diary), [Viewer sketch](../design/sketches/m2-photo-diary.html).

- [x] In each album, open the grid, choose a picture and return to it from the viewer. Keep the selection, caption and position. Compare the action order and icons with scene 3.
- [x] On a second profile photo, edit the caption and choose **Set as main photo**. Verify the profile and sidebar. Cancel removal and retain the selected picture. Repeat editing and cancellation on a Bloom. The event picture never offers **Set as main photo**.
- [x] Browse optimized copies. Choose **Open original** on the main photo, then return to the same album selection.
- [x] Resize the workspace with a landscape photo, then a portrait. Keep the main picture and sidebar thumbnail square. Open the diary and verify the saved framing is unchanged.
- [x] Try the [diary layout](#diary-layout) wide, narrow and wide again with the second picture selected. Open a detail at full resolution, then return to the same album, picture and reading position. Enter from History and return to the same event. Keep the search and selected orchid intact.
- [x] Using only the keyboard, step between pictures, zoom in, pan to an edge, zoom out and fit the whole picture again. Check that the view recenters and the zoom indicator returns to **Fit**. Repeat by pointer. Check the caption follows the selected photo and that inspecting a detail leaves the saved crop, rotation and original untouched.
- [x] Navigate multiple profile pictures by keyboard and pointer. Check captions and position, open the original, then return to the same selection. Check rapid navigation with large originals.

#### M2-04c View full screen and return to History

Decisions D134, D135, D137, D141, D157, D158, D160, D165, D166, D167. Check [full-screen navigation](#diary-layout) on both platforms.

Checks C02, C06.

References [Diary design](../design/README.md#m2-photo-diary), [Focus restoration](../../src/Orchideskit/MainWindow.Navigation.cs), [Focus specs](../../tests/Orchideskit.Tests/Specs/AccessibilityAndLayout/EventSessionFocusSpecs.cs).

- [x] Repeat the selected photo actions in full screen for a profile photo and a Bloom. Verify the visible picture is the target, cancelling keeps its position and exiting returns to that picture. Compare both native views with the [diary sketch](../design/sketches/m2-photo-diary.html) before acceptance.
- [x] Open the sixth History preview on the first of two same-date Blooms. Check the date, note and photo position. Enter full screen, step back and forward, and stay within that Bloom. Exit to the same picture, then close the diary and check focus on the sixth preview.
- [x] Repeat by keyboard and pointer. Verify the caption and position follow the selected photo. Exit full screen and check focus on the full-screen control before closing the diary.
- [x] Return to the same History position, search and selected orchid after closing the diary.
- [x] Repeat after changing the originating attachment. If its opener is gone, restore focus to the same event’s available photo action.

### M2-03 Crop and rotate photos

Decisions D115, D117, D136, D139, D143, D144, D145, D168. Check the saved result in the [viewer](#m2-04b-inspect-previews-and-originals) and in both albums.

Checks C01, C02, C06, C07, C09, C11.

References [Diary design](../design/README.md#m2-photo-diary), [Preview storage](#originals-and-optimized-copies), [Viewer sketch](../design/sketches/m2-photo-diary.html).

- [x] Open a phone photo with orientation metadata. Rotate and crop it. Cancel to see the previous framing. Save and reopen to verify the chosen orientation and crop in the album and viewer.
- [x] Edit the main photo and check the profile and sidebar together. Edit a Bloom photo and check the event. In each case only the chosen picture changes. The date, main photo choice, event and original file remain intact.
- [x] After a crop and rotation, **Open original** shows the full unedited picture. Returning shows the edited preview. Rebuilding the preview preserves those edits.
- [x] Recover the collection without the downloads and verify the saved edits. A failed edit leaves the previous version available.
- [x] Choose **Reset edits** on an edited picture in each album. Cancel once, then save. Reopen and verify the whole picture with its original orientation, unchanged original bytes and saved metadata. Check all affected previews.

### M1-13 Keep bloom photos

Decisions D111, D112, D114, D116, D117, D120, D123, D126, D142, D143, D144, D169. Exercise the [collector walkthrough](#collector-walkthrough) with both albums. Repeat [M2-00d](#m2-00d-recover-records-and-photos-together) with the finished screens, including the archived plant and restored event.

Checks C01, C02, C06, C07, C11.

References [History](../../src/Orchideskit/MainWindow.Timeline.cs), [History specs](../../tests/Orchideskit.Tests/Specs/Workflows/HistoryAndDivisionWorkflowSpecs.cs), [Recovery specs](../../tests/Orchideskit.Tests/Specs/Workflows/BackupAndRecoveryWorkflowSpecs.cs).

- [x] Save a Bloom with no photo. Add a photo later, then move or delete the downloaded file. Reopen offline and verify the photo belongs to that bloom and orchid, even with two same-name plants and two same-date blooms.
- [x] Change the photos on a saved Bloom. Cancel once and verify the previous set. Save and reopen to verify the change. General profile photos and other events keep their photos.
- [x] Visit two Blooms on the same orchid one at a time. Each shows its own date, note and pictures with saved crops and rotations. Correct one date in History or Activity and find that Bloom again without changing the other.
- [x] Recover the collection with its photos when the source downloads are unavailable.
- [x] Recover an older backup without photos over a different collection that reuses IDs. Verify empty albums and sprouts on the profile and sidebar, with no stale thumbnails or previous images. Recover the safety copy and find the previous photos again.
- [x] Open the intentional photo-free backup over a collection with photos. Check the warning and cancel once. Confirm on retry. Verify plants and history, empty albums and sprouts. Recover the automatic safety copy and verify both albums, edits and main pictures return.
- [x] Repeat incomplete-diary recovery with the finished workspace. Verify the preserved collection, warnings and return to the recovered diary. Repeat the [collection scale checks](../../tests/Orchideskit.Tests/Specs/Performance/CollectionScaleSpecs.cs) with a photo-heavy collection and record browsing, memory and storage results.

## Done criteria

Follow the [specification workflow](../../AGENTS.md#required-tdd-loop) for each authorized story. Migration, recovery, native full-screen windowing and asynchronous UI lifecycle work are Tier 3. Record technical review, verification and remaining gaps by story.

Before sign-off, update [Back up and recover](../../README.md#back-up-and-recover) for the upgrade, compatibility with older releases, portable formats, inclusion choices, recovery and repair. Review any conflicts with existing picker, filename, status message and SQLite backup tests before changing them.

## Milestone review

**In review · 2027-01-02.** All 15 stories are Done. Collector sign-off is pending. The local gallery at `artifacts/m2-review/index.html` follows the [collector walkthrough](#collector-walkthrough). It distinguishes new Linux captures from earlier story reviews.

**Verified build.** At `5e8420e`, all six application and test files in `artifacts/m113/build1.sha` matched the [M1-13 verification](#m1-13-bloom-photo-review). Only milestone documentation changed after `9a1e3f2`. Reused the [full Linux verification](../../README.md#full-verification) with SDK 10.0.405 and locked dependencies. All 1,563 .NET tests passed with no failures or skips, plus 49 Python tests. Line coverage was 94.1% overall, 100% in Orchid and 95.4% in OrchidStore. Security passed. Linux and Windows 11 Release builds had no warnings or errors. Windows passed all 16 focused cases. The [collector guidance](../../README.md#back-up-and-recover) covers upgrade compatibility, backup choices, recovery, undo and repair.

**Linux walkthrough.** The app ran at 1280×800 in light mode under Mutter with automated input, a private file chooser and separate fictional collections. See `artifacts/m2-review/linux/continued-results.txt`.

- The chipped-pot note identified Vanda Blue #124. The first import replaced the sprout. Making the second picture main updated the profile and sidebar. Switching to #123 and back kept both choices.
- The June 2025 Repotting kept two photos after a second selection with a new picture, a duplicate and an unreadable file. Right Arrow revealed the caption “new roots near the crown”. Open original, Zoom in, Fit to window and Back to History kept the correct event.
- The 21 May 2025 Bloom note recorded five open flowers. The picture for 12 May 2026 stayed on Event #2 when corrected to 13 May. A separate version 8 collection opened as version 13 with both plants, their Division link and empty albums intact.
- A prepared diary recovered all 11 photos from the full ZIP. Cancelling photo-free recovery kept 11. Confirming cleared all 11 and the safety copy restored them. With a missing original, the repair copy preserved all 11 photo records and 13 surviving files with matching digests.

**Recovery after failure.** A valid external ZIP with a 33,648,640-byte database exhausted an 8 MiB private temporary disk during extraction. The previous records and files matched and temporary usage returned to zero. Retry succeeded with 75,748 KiB peak resident memory for this sample. In a separate run, a process exited after staging the incoming originals. The native app reopened first and retained the previous two plants, photo record and original file digests. One optimized preview changed. The recovery journal cleared and retry restored 10 events and 11 photos. See `artifacts/m2-review/resilience/report.txt` and [D149](#d149-recovery-and-undo).

**Collector review still needed.** The captures use test images and separate runs. Complete the walkthrough with the collector in the native workspace, including search, a suggested date, removing a mistake, panning, editing a Bloom, creating a child and recovering the corrected diary into an empty collection without downloads. Review the older collection, photo-free warning and restart after interruption together. The [child workflow](../../tests/Orchideskit.Tests/Specs/Workflows/EventSessionPhotoContinuitySpecs.cs) and [offline recovery](../../tests/Orchideskit.Tests/Specs/Workflows/BloomRecoverySpecs.cs) have automated coverage. Retain the [desktop and camera-file gaps](#m1-13-bloom-photo-review), [manual cleanup after a crash](#m2-00c-implementation-review) and [long Notes follow-up](#m2-01a-photo-layout-review).

## Decision log

[M1 D06 and D21](01-collection-management.md#decision-log) originally placed photos and comparison in M2. D123 narrows Gallery to the diary. Decision numbering continues from [M1.5 D110](01.5-desktop-experience.md#decision-log).

| ID | Applies to | Decision and reason |
| --- | --- | --- |
| D111 | M1-13 | Selecting files downloaded from Google Photos is practical for the collector. Use a local file picker. Leave Google sign-in, cloud browsing and sync outside M2. |
| D112 | M2-01, M1-13 | Support two ways to add photos from disk. The collector can add general photos directly to an orchid profile without creating an event, or attach photos to a specific event and later change the photos on a Bloom. |
| D113 | M2-01, M2-02 | Keep two albums per orchid, **Profile photos** and **Event photos**. The collector chooses a main picture from Profile photos to represent the plant on its profile. |
| D114 | M2-02, M1-13 | Allow photos on every event the collector records, including Repotting and Pest control. D123 supersedes the earlier Bloom comparison requirement. |
| D115 | M2-02, M2-03 | Editing event photos includes adding, removing, replacing and moving a photo to the correct event, plus cropping and rotating the image. |
| D116 | M2-01, M2-02, M1-13 | Use [different date rules for the two albums](#photo-dates). Let the collector specify a profile photo’s date and suggest the EXIF capture date when available. Event photos follow the event date, including corrections. |
| D117 | All M2 photos | Keep [originals and optimized copies](#originals-and-optimized-copies) in separate directories. Show the optimized image first and open the original on request. Choose the resize target after checking processing cost. |
| D118 | M2-01 | The collector chose [B — Sidebar thumbnails](#sidebar-thumbnails). Show the main profile photo in the list to help distinguish same-name orchids at a glance. Use the sprout when no main photo is set. |
| D119 | M2-01 | Automatically use the first profile photo as the main photo. The collector can choose another profile photo at any time. Later uploads leave her choice intact. |
| D120 | M2-04, M1-13 | Make Gallery a photo diary for one orchid. The collector wants to check specific details over time, including between flowerings. |
| D121 | M2-01, M2-02 | Allow removal of a mistaken upload from either album. Keep the underlying orchid, event and the source file on disk intact. |
| D122 | M2-01, M2-02, M2-04 | Keep each division’s photos independent. Preserve the link to the mother without inheriting her main photo, albums or photos of the Division event. |
| D123 | M2-04, M1-13 | Browse the diary one photo at a time. The collector has no current need for comparison. Defer side-by-side viewing beyond M2, superseding the comparison parts of M1 D21 and D114. |
| D124 | M2-00, M2-01, M2-02 | For a mistaken upload, [confirm and permanently remove the app’s copies](#removing-a-photo). Keep the source file untouched. Reversible event removal remains separate (M1.5 D31, D98). |
| D125 | M2-01 | After removing the main picture, automatically use the next available profile photo. If none remain, show the sprout on the profile and in the sidebar. |
| D126 | M2-02, M1-13 | Allow photos both while recording an event and afterwards from History. In a shared session, assign photos individually to each orchid’s event so they stay with the intended plant. |
| D127 | M2-00 | Make including the original photos in a [manual backup](#backup-choices-and-safeguards) optional. The collector can choose a portable backup with photos or a database-only backup. |
| D128 | M2-01 | Clarify D125. When [removing the main photo](#removing-a-photo), take the next profile photo in diary order and wrap to the first at the end. |
| D129 | M2-00 | [Include photos by default](#backup-choices-and-safeguards) on every manual backup. Warn when the collector opts out and before recovering a photo-free backup over a collection with photos. Always include photos in automatic safety copies so undo restores the whole diary. |
| D130 | M2-00 | Identify JPEG, PNG and WebP by content. Accept a readable file even when its extension is wrong. HEIC is outside M2 because the collector does not currently use it. |
| D131 | M2-01, M2-02 | Allow [multiple files per selection](#adding-photos). Flag unreadable files and let the collector continue with valid ones or cancel. |
| D132 | M2-01, M2-02 | Warn about an identical photo in the same orchid’s album, but allow another copy. |
| D133 | M2-00, M2-01, M2-02, M2-04 | Allow a short optional caption per photo, independent of event notes. |
| D134 | M2-04 | Support zoom, pan, fit to window and keyboard navigation in the [viewer](#diary-layout) to inspect details such as roots and pests. |
| D135 | M2-02, M2-04 | The collector approved [All below the note](#history-and-diary-entries) for History. Show every preview and use the same date and note styling in History and the diary. |
| D136 | M2-01, M2-02 | Use a [large square main photo and square previews](../design/README.md#m2-photo-diary). Keep the saved crop independent of the display frame. |
| D137 | M2-04 | Use [arrow navigation and full-screen viewing](#diary-layout). Keep the selected event and photo on return. Use compact zoom controls with a read-only scale and a separate fit action. |
| D138 | M2-00b, M2-01a, M2-02a | Compare the bytes of originals for duplicates in the same album on the same orchid. Keep accepted copies independent. Allow repeated imports from both entry points. |
| D139 | M2-00a, M2-01, M2-02b, M2-03 | The first accepted profile picture in review order becomes main. Replace in either album, keeping position, associations, caption, date and main status. Clear the old framing. Offer **Reset edits** to undo a saved crop and rotation. |
| D140 | M2-00, M2-01, M2-04 | Correct or clear profile dates after import, including partial dates. Follow [diary order](#photo-dates) with stable import order for ties and within events. |
| D141 | M2-01, M2-02, M2-04 | Keep both albums editable in Archive. Distinguish otherwise identical events. Hide removed events’ photos until restoration. Move photos only between events on the same orchid. If the opener disappears, return to another photo action on the same event or profile. |
| D142 | M2-00, M1-13 | Preserve photo-free backup and recovery at upgrade. Keep D129 for working collections. If a live original is missing, allow [separately confirmed recovery](#backup-choices-and-safeguards) only after preserving all remaining data for repair. Never promise undo from an incomplete copy. |
| D143 | M2 storage and background work | Isolate each collection and its files. Back up one consistent state. Complete or roll back interrupted changes together. Protect managed paths and keep the lock until background work finishes. Discard stale results after edits or replacement. |
| D144 | M2-00b, M2-01c, M2-04b, M2-03, M1-13 | Check large and malformed inputs, orientation and photo-heavy collections on both platforms. Measure responsiveness, memory and disk use including previews, temporary files and safety copies. Avoid decoding full previews for every thumbnail. Transparency and animation require no special handling or tests in M2. |
| D145 | M2-00 | **Approved · Tier 3 · 2026-12-29.** [Store photo identities in SQLite and recover one consistent collection](#d145-photo-storage-and-recovery). |
| D146 | M2-00b | **Approved · Tier 3 · 2026-12-30.** [Reject hard-linked files](#d146-hard-linked-files) to keep each database with its own photos. |
| D147 | M2-00c | **Approved · Tier 3 · 2026-12-30.** [Portable backup format](#d147-portable-backup-format) and testing before recovery is ready. |
| D148 | M2-00c | **Accepted limitation · 2026-12-30.** Leave [temporary backup files left by a crash](#m2-00c-implementation-review) for manual cleanup. Keep automatic cleanup for handled failures. |
| D149 | M2-00d | **Approved · Tier 3 · 2026-12-30.** [Recovery and undo](#d149-recovery-and-undo) for portable and older backups. |
| D150 | M2-01a | **Approved · Tier 3 · 2026-12-30.** [Review and edit profile photos](#d150-review-and-edit-profile-photos) with a local picker, safe retry and focus return. |
| D151 | M2-00d, M2-01a | **Approved · Tier 3 · 2026-12-30.** [Confirm a disappearing rollback journal](#d151-disappearing-rollback-journal) before replacing a working collection. |
| D152 | M2-01a | **Reviewed · Tier 3 · 2026-12-30.** [Extend D150](#d152-profile-photo-failures-and-late-previews) for picker failures, late previews and changed file sizes. |
| D154 | M2-01a, M2-01b | The collector chose [A for both layouts](#m2-01a-photo-layout-review). Keep one review row per file and triple the preview side length. Keep D136’s large main square and use **View photos** for the album. Omit the extra profile thumbnail strip. |
| D155 | M2-01b | **Approved · Tier 3 · 2026-12-31.** [Choose, replace and remove a profile photo](#d155-profile-photo-changes) while protecting the original through commit and restart. |
| D156 | M2-01b | Double the side of each saved **Profile photos** preview from 96 to 192 DIPs. Keep the profile heading and import review sizes unchanged. |
| D157 | M2-01b, M2-04a, M2-04b, M2-04c | The collector approved the sketch for [selected photo actions](#diary-layout) in the diary and full screen. Reconfirmed D113 on 2026-12-31. Only Profile photos can be main. The management list is an interim view. |
| D158 | All desktop workflows | The collector confirmed [one interaction for the same task](../design/README.md#one-interaction-for-the-same-task). Reuse the same gallery across entry points, the same calendar for editable dates and the same scrolling behavior across views. |
| D159 | M2-01b | **Tier 3 · 2026-12-31.** The collector approved building the [profile diary](#d159-profile-diary) now and testing the shared actions on every selected photo in place of requiring buttons on every row. |
| D160 | M2-01b, M2-04 | **Tier 3.** The collector requested the [complete viewing controls](#d160-profile-viewer) from scene 3 now for profile photos. Repeat the checks with both albums and History in M2-04. |
| D161 | M2-01c | **Tier 3.** [Load sidebar thumbnails](#d161-sidebar-thumbnails) as rows come into view. Preserve selection, scroll and keyboard focus. |
| D162 | M2-02a | **Approved · Tier 3.** [Save one event and its photos together](#d162-event-photos) and add more from History. |
| D163 | M2-02b | **Approved · Tier 3.** [Correct one event photo](#d163-correct-one-event-photo) from History, then return to the source event. |
| D164 | M2-02c | **Approved · Tier 3.** [Save photos by recipient](#d164-session-photos) in one shared event session. |
| D165 | M2-04a | **Approved · Tier 3.** [Browse both albums](#d165-browse-both-albums) in one diary and return to the opening profile or History event. |
| D166 | M2-04b | **Approved · Tier 3.** [Inspect previews and originals](#d166-inspect-previews-and-originals) within the selected album and event. |
| D167 | M2-04c | **Approved · Tier 3.** [View one event full screen](#d167-view-one-event-full-screen) and return to the opening History action. |
| D168 | M2-03 | **Approved · Tier 3.** [Crop and rotate one photo](#d168-crop-and-rotate-one-photo) in either album. |
| D169 | M1-13 | **Reviewed · Tier 3.** [Verify Bloom photos through recovery](#d169-verify-bloom-photos-through-recovery) and handle failed backup and recovery pickers. |

### D145 Photo storage and recovery

**M2-00a · Upgrade.** Keep [D103](01.5-desktop-experience.md#d103-pest-control-migration-and-recovery) through v12. Validate the existing tables and links, add an empty `photos` table and indexes, and commit all pending steps with `user_version = 13` in one transaction. Roll back on any failure. Earlier releases need a pre-upgrade backup. Keep D107’s separate guidance for unsupported versions and invalid data.

- Use the increasing integer photo `id` for identity and import order. Preserve it through replacement and recovery. Each row references an `orchid_id`. A null `event_id` means Profile. Otherwise enforce the pair against a unique `events(id, orchid_id)` key and use the event’s current date. Only profiles can have a `profile_date` under the [date rules](#photo-dates) or a `main_for` equal to their owner. Create the unique `photo_main` index on `main_for` last. Unset values are null.
- Store `caption` (empty if absent), a unique random 16-byte `file_key` and the original’s 32-byte `sha256` digest. After EXIF orientation, apply an optional whole-pixel crop (nonnegative x and y, positive width and height), then rotate clockwise by `quarter_turns` (0–3). Replacement gets a fresh key and clears edits.
- Keep photo-free SQLite `.db` backups and verified safety copies working. Migrate only the private snapshot. Check the version-specific table list, shape, values and links before importing named columns. Reject bare databases with photo rows and block replacement of a diary with photos until full safety copies work. Never publish an incomplete backup.

**M2-00b · Files.** Give each database its own `<database filename>.files/` root for the [photo folders](#originals-and-optimized-copies). Use generated names only. Isolate staging, safety and repair copies. Reject aliases, links, traversal and destinations inside managed files. Hold the D27 lock through background work, drain writers before replacement and discard stale previews after changes.

**M2-00c · Portable backup.** Extend D25 with a ZIP containing a versioned manifest and SQLite online snapshot. Use it for new manual and safety copies once recovery supports it. Continue to accept legacy photo-free `.db` files. Full mode requires exactly one original per photo row including archived plants and removed events. Explicit omission builds a clean database without photo rows or remnants and includes no images. Exclude previews. Reject mode, inventory or database mismatches. Serialize mutations through snapshot and file capture. Verify entries, sizes, digests and decoded formats within resource limits before publishing beside the destination by atomic rename. Keep confirmation and D106 Close protection.

**M2-00d · Recovery.** Validate the whole input before replacement. Reject missing, extra, duplicate or unsafe entries. Keep D26 confirmation and verified full undo, including when restoring a photo-free backup. For damaged startup retain link and journal safeguards. Preserve the database and all surviving files separately for repair first. Stage under the target collection’s root and atomically replace the damaged database last. [D142’s missing live original exception](#backup-choices-and-safeguards) requires the same preservation and separate confirmation of loss and unavailable undo. Stop on preservation, access or space failure.

For imports and recovery, durably record the operation’s old and fresh keys, then stage and flush originals under fresh keys before committing their rows together. Keep previous files until commit. After a valid reopen reconcile the operation with the committed collection. Reclaim only proven abandoned or superseded app files. Missing, empty or damaged databases alone never authorize deletion. Rebuild previews and never match old files by photo ID.

See the [M2-00a spec review](#m2-00a-spec-review) for the approved updates to passing tests. Later stories will review changes to the backup format and picker separately.

### D146 Hard-linked files

**Approved · Tier 3 · 2026-12-30.** A hard link gives one file two names. Opening the same database under both names can split its photo folders and bypass the collection lock. Apply D145 to existing regular files at database open, photo import, preview and original access, backup and recovery. Require exactly one link and recheck when using a file after review. If the count is unknown or greater than one, stop before mutation and explain how to retry with an independent file. Leave both names and their contents intact. Keep independent copies eligible for duplicate review.

Use a small Native AOT compatible check for Linux `statx` and Windows `GetFileInformationByHandle`. Keep OS details inside the file boundary. Avoid opening and closing a live SQLite database separately on Linux because that can release process locks. Directory link counts have different semantics. A path check alone cannot prevent a concurrent file swap. Verify on both hosts and inspect the implementation line by line.

### D147 Portable backup format

**Approved · Tier 3 · 2026-12-30.** Write a ZIP with `manifest.json`, `collection.db` and, when requested, one `originals/<file key>` per photo. Use 32 lowercase hexadecimal digits for each key. The UTF-8 manifest has `version` 1, `includePhotos` and an `entries` array. List every payload exactly once by `name`, uncompressed byte `size` and lowercase hexadecimal `sha256` of those bytes. Exclude the manifest itself and all previews. Verify the closed ZIP against the requested mode, database and originals before publication.

Limit the uncompressed manifest to 16 MiB. Keep the existing limits per original of 128 MiB, 64 million pixels and 32,768 pixels per side. Explicit omission keeps plants and history in a clean database with empty albums, no photo sequence value above zero, no free pages and no residual photo data. Full backup must fail if an original is missing or damaged.

Exercise **More → Back up** through an internal opt-in until M2-00d supports recovery. Keep the normal picker and automatic safety copies on the existing path under D145. Retain D106 Close protection and D146 link checks.

### D149 Recovery and undo

**Approved · Tier 3 · 2026-12-30.** Use D147’s dated ZIP in **More → Back up** by default. Keep accepting older photo-free databases in **More → Recover**. Before replacement, identify whether the chosen backup includes photos and warn when the current albums will be emptied. If the reviewed backup changes, stop and ask the collector to review it again. Keep Cancel focused.

Before replacing a working collection with plants, verify a full ZIP safety copy even if it has no photos. Show the path and explain how to undo with **More → Recover**. If SQLite reports damage at startup or the collector separately confirms loss of a missing live original under D142, preserve the database and surviving files together for repair, keeping their relative paths. Show the repair location and explain that verified undo is unavailable. An access error, damaged original or full disk cannot authorize this exception.

Keep D147’s manifest and image limits. Stream the database and check the declared length and digest. There is no separate database size cap. Check disk exhaustion and memory use with external archives before sign-off. Keep [D148’s manual cleanup after a crash](#m2-00c-implementation-review).

### D150 Review and edit profile photos

**Approved · Tier 3 · 2026-12-30.** On active and archived profiles, use **Edit profile → Add photos → Archive orchid** (or **Restore orchid**) in visual and Tab order. Keep **Add photos** available after import. Bind the local file picker and review to the opening orchid’s ID. Inspect files off the UI thread. Show the name and ID in one modal review with scrolling rows in selection order and reachable actions at both widths.

Name unreadable files and offer a retry when none are readable. Leave **Add anyway** unchecked for each repeat. Suggest the capture date and accept a year, month, day or blank. Allow an optional caption without a new length limit. Save accepted originals together once. If a reviewed source changes, identify it and require a fresh selection before saving. Keep the first accepted picture main in an empty album. Show dates and captions in [diary order](#photo-dates). **Edit photo** changes a saved date or caption by photo ID without changing the main choice, framing or files.

Keep the collection lock and block conflicting actions and repeated Close while busy. Cancel or Escape discards the draft. Preserve failed drafts for retry. After a successful save with a display failure, offer **Reload photos** without another write. Return to the same profile and reading position. Focus the opener, or another photo action there if it disappeared.

### D151 Disappearing rollback journal

**Approved · Tier 3 · 2026-12-30.** SQLite can remove the optional live `-journal` as a competing write commits or rolls back. Limit this exception to the checks before replacing a working collection. If the native lookup reports file not found or an open regular Windows file reports zero links, close any handle and check the path once more. Continue only on a confirmed file-not-found result. Stop if the file reappears, access fails or the link count is unknown.

Keep [D146](#d146-hard-linked-files) and [D149](#d149-recovery-and-undo) in full, including ancestor and link checks, the writer reservation and verified undo of the resolved records and originals. Leave required files, WAL, shared memory, backup inputs and damaged startup checks unchanged.

### D152 Profile photo failures and late previews

**Reviewed · Tier 3 · 2026-12-30.** Extend [D150](#d150-review-and-edit-profile-photos). On native picker failure, return focus to **Add photos** and explain how to retry. Cancel quietly. Neither path changes the collection.

Run one thumbnail load at a time per window. Skip queued loads for superseded selections and discard stale results. Keep browsing and **Edit photo** available while previews load. Show the matching picture when it arrives without changing the open draft or focus. Keep the collection lock through pending reads.

If a reviewed source becomes empty or exceeds 128 MiB, roll back the whole selection, name the changed file and require a fresh selection. Keep the same draft available for retry after a temporary access failure.

### D155 Profile photo changes

On active and archived profiles, show the current optimized picture in the [accepted square](#m2-01a-photo-layout-review) or a compact sprout for an empty album. Keep **Add photos**. With pictures, place **View photos** below the profile actions. Open **Profile photos** in the same pane. Return to the same orchid, search, reading position and focus. Keep [D152](#d152-profile-photo-failures-and-late-previews) and discard late images after a change, even if the photo ID stays the same.

Mark **Main photo** on the chosen picture. Offer **Set as main photo** on the others. Keep **Edit photo**. Review one file for **Replace photo**. Keep the date, caption, position and main choice and reset framing. For [Remove photo](#removing-a-photo), focus **Cancel** first. Change the main choice or delete and choose the successor in one transaction. Check the orchid ID, profile album, photo ID and expected file key before acting.

Extend [D145](#d145-photo-storage-and-recovery) to the affected picture only. Stop removal or replacement if the stored original is missing, changed or unsafe. Record the operation before staging a replacement under a fresh key. Keep old files until commit. On rollback discard only verified new files. On commit reclaim only the verified superseded original and preview. If cleanup fails, explain that the change was saved and private files may remain. Retry safe cleanup on reopening without repeating the change. Preserve uncertain files, downloads, other photos and earlier backups.

### D159 Profile diary

**Implemented · 2026-12-31.** On active and archived profiles, open [scene 3](#diary-layout) in the same pane with **Back to profile** focused and **Add photos** available. Select the first picture in diary order independently of the main choice. Put the dates beside the viewer at regular width and below it at narrow width. Show the fitted preview, ID, date, caption when present and position. Stop the arrows at each end. In the 192 DIP grid, activate a picture to return to the viewer.

Keep the selected ID through resize, date correction and replacement. Use one [action row](#diary-layout) for the selected photo. Capture the target before opening a dialog and preserve [D155](#d155-profile-photo-changes) and [D152](#d152-profile-photo-failures-and-late-previews). Clear old pixels on replacement and ignore stale results. A failed operation keeps the saved state. A failed refresh offers reload. No storage change. The [follow-up](#d160-profile-viewer) brings the viewing controls forward for profile pictures. Event photos remain separate.

### D160 Profile viewer

**Implemented · Tier 3.** Extend [D159](#d159-profile-diary) on active and archived profiles. Follow [scene 3 and F](../design/sketches/m2-photo-diary.html). Group **−**, the read-only scale, **+** and **Fit to window** beside the gallery button. Place **Open original** and **Full screen** at the other end. Zoom from Fit to 400% in 25% steps. Bound dragging and Shift with the arrow keys to the picture edges. Fit or 0 recenters the whole picture.

Read the selected, verified original on demand at full resolution with orientation only. Preserve the edited preview for return or retry. Apply [D152](#d152-profile-photo-failures-and-late-previews) to late reads and close. A change of picture returns to a fitted preview. Keep the same viewer and selected actions in dark full screen. F toggles the mode. Escape leaves full screen before leaving original inspection or the diary. Restore window state, picture, reading position and focus on **Full screen**. No schema or saved framing changes.

### D161 Sidebar thumbnails

Keep the [approved square](#sidebar-thumbnails) in place while the main picture loads. Show the sprout for an orchid without a main profile photo. Keep one accessible selection target per row. Preserve the existing list for screen readers.

The collector chose thumbnails in **My orchids**, **Archive** and **Select orchids**. In the checkbox list, keep the picture inside the checkbox and preserve the distinguishing note. Keep the review and its actions unchanged.

Prioritize the selected profile. Read visible thumbnails one at a time off the UI thread, decode at small sizes and release pictures that leave view. Apply saved edits. A missing or unreadable preview must leave other rows usable. Allow a retry on refresh. Sidebar reads leave the collection and its files unchanged.

After a committed photo change, clear the affected thumbnail and reject earlier results. Check the collection, orchid, main picture and saved edits before displaying a result. Drop queued work on recovery or close. Finish active reads before swapping files or releasing the collection lock. No migration or additional disk cache.

### D162 Event photos

The collector approved the following editor and History actions for a single orchid. Review the running app with the collector after implementation.

- In **Add event**, place **Add photos** after Note. Review multiple files, duplicates and optional captions before adding them to the draft. Show each selected picture with **Remove from draft**. Keep **Save changes** and **Cancel** available as the draft grows.
- In **History**, keep **Edit** first. Wrap all square previews below the note or, when empty, below the heading. Offer **Add photos** on every manual event, including events with pictures. Show the count and **Edit captions** when pictures exist. Show and announce the event number when type, date and note match. Return focus to the same event after review.
- Update the exact action lists and keyboard sequences when adding these controls. Preserve the existing edit, save and focus checks. Scope profile photo lookups to the profile album so History actions cannot match them.

Keep the selected photos and captions in the event draft until **Save changes**. Review files against pending selections and the orchid’s Event photos, including pictures on other events. Use the event date. Removing a draft picture or cancelling the editor leaves the collection and source files alone.

Use the existing import journal and transaction. Record the original collection state before inserting the event. Check the reviewed files again, save the event once and attach every accepted photo to its returned ID. Roll back together on failure. Preserve the draft for retry and require a fresh selection for changed files. No schema or backup format change.

In History, check the exact orchid and event before adding files or editing captions, including on an archived plant. Distinguish matching type, date and note by event ID. A failed refresh after commit offers a reload without another save. Keep automatic entries read-only. Continue with event corrections in M2-02b, individual session recipients in M2-02c and diary navigation in M2-04.

### D163 Correct one event photo

For an active or archived orchid, recheck the orchid ID, live source event, photo ID and expected file key in the write transaction. Reject a stale selection without changing either event.

- **Move photo** changes only the event link. Choose a different live manual event on this orchid. Keep the picture’s import order, caption, edits and files. Use the destination’s current date, even if partial or unknown. Neither event changes.
- **Replace photo** checks the selected file again and gives the replacement a fresh file key. Clear the old crop and rotation. Keep the photo ID, event, caption and position.
- **Remove photo** permanently removes the confirmed picture and its edits. Keep the event even when its last photo goes. Removing the event in Activity hides its remaining pictures until restoration, including after recovery from a backup with photos.

Reuse the [profile photo safeguards](#d155-profile-photo-changes) for replacement and removal. Keep the previous original through commit. If cleanup is blocked, report that the change was saved and retry cleanup on reopen only when the files can be identified safely. Leave source files, other copies and existing backups alone. Keep the v13 schema and backup format.

The collector approved **Manage photos** after **Edit captions** on a populated History row. Leave batch caption edits separate. Show the orchid name and ID, the source event and a list of its photos. Use the arrow keys or pointer to choose one. Offer **Move photo**, **Replace photo** and a separate **Remove photo**. Keep the commands reachable when the list scrolls. A move requires an explicit destination. Show event numbers and dates, including partial and unknown dates. Focus **Cancel** for removal and require a matching preview.

After one correction, return to **Manage photos** on the source event or **Add photos** if the last picture left. Name the destination after a move. Cancel backs up one step without saving. If the save succeeds but the display fails, offer **Reload History** without repeating the change. Keep the shared diary and viewer work in M2-04.

### D164 Session photos

Keep the shared event fields and fixed save and cancel actions. Beside each recipient’s name and ID, offer **Add photos** and show that orchid’s count, previews and **Remove from draft** actions. Reuse the [event review](#d162-event-photos) for that ID, including duplicate checks and captions. Removing a recipient drops only their draft. Cancelling returns to the original selection.

Use one import journal and one transaction for the whole [session](01.5-desktop-experience.md#d95-session-identity-and-recovery). Check all originals before inserting events. Pair each orchid ID with its returned event ID, even when other recipients have no photos. On failure roll back all recipients, reconcile files and keep the draft for retry. A changed file needs a fresh selection. After commit, retry only the display refresh. Keep the existing schema, backup format and independent child albums.

### D165 Browse both albums

Open the [same diary](#diary-layout) from **View photos**, the photo count on a History event or an individual preview. The count opens the event’s first photo. A preview opens that exact picture. Keep the compact profile when only event photos exist. Those pictures remain accessible from History. Show live events with pictures in History order, preserving partial dates, notes and [event identity](#photo-dates). Only profile pictures can be main.

Keep the opening orchid, event, photo and file key separate from the current selection. On return, restore the search, reading position and focus. If a move, replacement or removal invalidated the opener, focus another photo action on the source event. Keep **Add photos** available even after its last picture leaves.

Reuse the existing photo queue, [correction safeguards](#d163-correct-one-event-photo) and [late read checks](#d152-profile-photo-failures-and-late-previews). Check the collection, orchid, album, event and picture before displaying a result. Drain pending reads before recovery or lock release, even when the next collection uses the same IDs. Preserve the saved state on failure and offer reload after a failed refresh. No schema or backup change.

### D166 Inspect previews and originals

Extend the [profile viewer](#d160-profile-viewer) to [Event photos](#d165-browse-both-albums). Keep the selected event and show only its pictures in the grid, in import order. Moving focus through tiles leaves the selection unchanged until activation. Choosing a picture fits its saved preview. **Open original** shows the stored image at full resolution with camera orientation only. **Back to preview** or Escape restores the edited picture. Zoom and pan never change the saved framing.

Edit only the selected caption. Preserve the event date and note. Keep [replacement and removal safeguards](#d163-correct-one-event-photo). Only profile photos can be main. Leave event full screen to M2-04c.

Reuse the History thumbnails and the existing photo queue. Check the live orchid, event, photo and file key before and after each read. Discard results from superseded requests. Keep the preview on an original read failure and allow retry. Drain reads before recovery or lock release. No change to storage or backup formats.

### D167 View one event full screen

Extend the [dark profile viewer](#d160-profile-viewer) in the same window. Use **Full screen**, F or a double-click on the picture. Keep the orchid, event, picture and inspection state. In the grid, focus the selected picture. Show the event’s own date and note and distinguish matching Blooms by event number. Keep arrows and tiles within that event. Update the caption and position with the picture.

Reuse the [selected photo actions](#d166-inspect-previews-and-originals). Cancel returns focus to the action on the same picture. Show save feedback in the viewer while the sidebar is hidden. After removal, keep a remaining picture of that event in view with focus away from **Remove photo**. If the event loses its last picture, leave full screen without showing a different event. A failed refresh offers **Reload History** without repeating a saved change.

Escape leaves full screen before closing an original or the diary. Restore the previous theme and window state, the current picture and focus on **Full screen**, including after a reversed window transition. Closing the diary restores the [opening action and reading position](#d165-browse-both-albums). If the attachment changed, use the source event’s photo count or **Add photos** when empty. Keep the existing read and write safeguards, schema and backup format.

### D168 Crop and rotate one photo

**Approved flow.** In both albums, including Archive and full screen, open **Edit photo** on the selected picture. Start on **Details** with the usual field focused. Keep one draft across both tabs. **Save changes** applies the framing and any caption or profile date changes together. Return focus to **Edit photo** on save or cancel. Leave imports and batch caption editing alone.

```text
Vanda Blue #124 · Bloom · Event #3 · Photo #9
 Details   [Crop and rotate]

 ┌────────────────────────┐   Trim in pixels
 │    ┌──────────────┐    │   Left   [ 80]   Top    [ 40]
 │    │  Saved area  │    │   Right  [100]   Bottom [ 60]
 │    └──────────────┘    │
 └────────────────────────┘
 [Rotate left 90°]  [Rotate right 90°]  [Reset edits]
                                [Save changes] [Cancel]
```

Drag the rectangle to move it or its corners to resize it freely. Use the four edge fields by keyboard. At narrow widths, put these controls below the photo and keep the save and cancel actions visible.

Show the whole photo with its camera orientation, saved rotation and adjustable crop. Keep the area outside the crop visible so the collector can include more of the picture. Turning the photo keeps the same subject selected. **Reset edits** restores the whole picture in its camera orientation in the draft. Cancel leaves the saved picture and inspection position intact. After saving, fit the new preview and keep the same picture selected.

Use the [existing framing fields](#d145-photo-storage-and-recovery). Map the selection back to whole pixels before rotation. Check the original and the opening frame, including the exact orchid, album, live event where applicable, photo and file key, before committing in one transaction. Leave the original, schema and backup format unchanged. A failed save keeps the draft for retry.

Refresh affected previews, including the sidebar or History. Reject late reads even when the file key stays the same. Check interrupted saves, removal before preview rebuilding, and recovery without the downloads. If only the display failed after commit, offer reload without saving again.

### D169 Verify Bloom photos through recovery

**M1-13 · Tier 3 · 2027-01-02.** Follow a saved Bloom through the finished albums, offline recovery, replacement and undo. Check the visible photos and sprouts as well as the saved files and records. Keep [D149](#d149-recovery-and-undo) for safety copies and repair. Exercise the collection scale workloads with both albums and record browsing, memory and storage costs.

During the walkthrough, a Linux portal without a Save dialog closed the app before it could write a backup. Apply [D152](#d152-profile-photo-failures-and-late-previews) to choosing a path in **Back up** and **Recover**. A cancelled request behaves like an empty selection. A D-Bus, COM or Win32 provider failure returns focus to **More** with the existing retry guidance. Keep the current diary and selection. Limit handling to the picker so validation, replacement and rollback retain their existing behavior.

## Session log

- 2026-12-29 · Carried forward M1-13 at the M1.5 handoff. Planning and implementation remain paused.
- 2026-12-29 · Started M2 planning. Confirmed the download and local selection workflow (D111).
- 2026-12-29 · Expanded the scope to profile and event photos (D112). Added M2-01 and retained M1-13 for blooms.
- 2026-12-29 · Confirmed two albums per orchid, a selectable main profile photo and coverage of all six recorded event types (D113–D114). Proposed M2-02 for the shared event workflow.
- 2026-12-29 · Confirmed photo management, crop and rotate, and the date rules (D115–D116). Proposed M2-03 for image editing.
- 2026-12-29 · Recorded the two-folder approach and **Open original** (D117). Proposed M2-00 to cover photo storage and recovery before the album workflows.
- 2026-12-29 · Compared [sidebar thumbnails and profile only](../design/sketches/m2-sidebar.html) for M2-01. Checked both views, selection, filtering, missing photos, narrow and dark modes in Linux Chromium. The collector’s choice is pending.
- 2026-12-29 · The collector approved [B — Sidebar thumbnails](#sidebar-thumbnails) for M2-01 (D118).
- 2026-12-29 · Confirmed automatic first main photo, the diary workflow, removal of mistakes and independent albums for divisions (D119–D122). Proposed M2-04 and recorded the [PDF passport idea](README.md#later-ideas) for later.
- 2026-12-29 · Settled single-photo browsing, confirmed removal of the app’s copies and automatic main photo replacement (D123–D125).
- 2026-12-29 · Confirmed both attachment paths for [M2-02](#m2-02-manage-event-photos) (D126).
- 2026-12-29 · Recorded [sidebar B in the desktop guide](../design/README.md#m2-sidebar-thumbnails), sketched the [diary layout](#diary-layout) and expanded the [recovery checks](#m2-00-keep-and-recover-original-photos). Planning only.
- 2026-12-29 · Confirmed optional photos in manual backups (D127) and diary order for main photo replacement (D128). Proposed default inclusion, warnings and complete automatic safety copies.
- 2026-12-29 · Agreed on the [backup safeguards](#backup-choices-and-safeguards) for M2-00 (D129).
- 2026-12-29 · Agreed on formats, batch selection, duplicate warnings, optional captions and viewer controls (D130–D134). HEIC remains conditional on collector use.
- 2026-12-29 · The collector approved the [History previews and diary typography](#history-and-diary-entries) (D135). Checked the offline sketch in Chromium at 720×600 and 1280×800 with six photos and two same-date Blooms.
- 2026-12-29 · The collector confirmed that JPEG, PNG and WebP cover current needs. Left HEIC out of M2 (D130).
- 2026-12-29 · Approved the [scope](#scope) and [collector walkthrough](#collector-walkthrough). Recorded the square photo design and full-screen controls (D136–D137). Preserved the [reviewed sketch](../design/sketches/m2-photo-diary.html) and [browser checks](../design/README.md#m2-photo-diary). Native verification remains due during delivery.
- 2026-12-29 · Split the [backlog](#backlog) into 15 stories under the approved scope. Preserved the original IDs and decisions. M2-04b supplies the viewer for M2-03. M1-13 repeats recovery with the finished albums.
- 2026-12-29 · Approved and delivered [selective story briefs](#story-context-retrieval-review) for all 15 stories. The shared checks retain their wording and now have stable IDs.
- 2026-12-29 · Approved scope refinements D138–D144 across the same 15 stories. Defer cross-orchid correction and export. Keep the approved sketch as design evidence. Began the M2-00a proposal and spec phase only.
- 2026-12-29 · Recorded [M2-00a Red](#m2-00a-spec-review). Await approval of D145, the specs and the listed version updates before implementation.
- 2026-12-29 · The collector approved [D145](#d145-photo-storage-and-recovery), [all 35 M2-00a cases and the listed version updates](#m2-00a-spec-review). The collector requested documentation and commit only. Implementation remains paused.
- 2026-12-29 · The collector started implementation. M2-00a passed Linux and Windows 11 verification. Tier 3 human inspection remains open.
- 2026-12-30 · The collector approved the [M2-00a implementation](#m2-00a-implementation-review) at `d6987c5`. Marked M2-00a done and M2-00b ready for specs.
- 2026-12-30 · Started M2-00b under D145. The collector confirmed format detection by content (D130). Reached Red and paused for Tier 3 spec approval.
- 2026-12-30 · The collector approved the 55 M2-00b cases and implementation began.
- 2026-12-30 · All 55 passed on both hosts. A native probe exposed a hard-link defect. Paused at Red on 10 additional cases for approval of D146 and the regression specs.
- 2026-12-30 · The collector approved D146 and the 10 hard-link regression cases. Started the fix with all 65 cases frozen.
- 2026-12-30 · M2-00b passed all 65 cases and the full suite on Linux and Windows 11. Retained 2,048 pixels after the resize and dispatcher trials. Awaiting Tier 3 human inspection.
- 2026-12-30 · The collector completed line-by-line inspection and approved the [M2-00b implementation](#m2-00b-implementation-review) at `73deba1`. Marked M2-00b done and M2-00c ready for specs.
- 2026-12-30 · Started M2-00c under D145 and D146. Proposed D147 and paused at Red for human review of 85 cases.
- 2026-12-30 · The collector approved D147 and all 85 M2-00c cases for implementation.
- 2026-12-30 · All 85 passed unchanged on both hosts. A Linux process exit left a staged ZIP after retry. Paused for a cleanup decision and Tier 3 implementation inspection.
- 2026-12-30 · The collector chose option A, manual cleanup after a crash (D148). Tier 3 implementation inspection remains pending.
- 2026-12-30 · The collector approved the [M2-00c implementation](#m2-00c-implementation-review). Marked M2-00c done and M2-00d ready for specs.
- 2026-12-30 · Started M2-00d. Proposed D149 and [76 recovery cases](#m2-00d-spec-review). Awaiting human approval at Red.
- 2026-12-30 · The collector approved D149, all 76 cases and the specified updates to existing tests. Started M2-00d implementation.
- 2026-12-30 · All 76 cases and the full suite passed on both hosts after correcting dialog timing and the Windows repair path. Paused for [M2-00d implementation review](#m2-00d-implementation-review).
- 2026-12-30 · The collector approved the [M2-00d implementation](#m2-00d-implementation-review). Marked M2-00d done and M2-01a ready for specs.
- 2026-12-30 · Started M2-01a. Proposed D150 and 35 workflows. Paused at Red for human spec approval.
- 2026-12-30 · The collector approved D150, all 35 workflows and the four keyboard test updates. Stop after committing and syncing the specs.
- 2026-12-30 · Implemented D150. The collector approved checking the spacing of each adjacent action pair. All 35 workflows passed on both hosts. [Windows verification and Tier 3 inspection](#m2-01a-implementation-review) remain open.
- 2026-12-30 · The collector approved the M2-01a changes for commit and sync, including the backup driver wait. Full Linux verification passed again. Stop after syncing main.
- 2026-12-30 · Adopted [project review rules](../../AGENTS.md#decisions-and-commits) for open and future work. The coordinator reviews specs and an independent agent reviews Tier 3 changes. Earlier approval records stand.
- 2026-12-30 · [Independent review and verification](#m2-01a-review-follow-up) cleared four D150 findings under D152. Reproduced the separate [recovery failure](#d151-recovery-regression) on both hosts. The collector approved a single confirmation of journal disappearance under D151. Keep the current single-user design.
- 2026-12-30 · The collector approved controlling the timing of the eight recovery cases. [Final verification](#d151-recovery-regression) passed on both hosts. Commit, sync main and stop.
- 2026-12-31 · [Native file selection](#m2-01a-native-file-selection) passed on Linux and Windows 11. Updated the desktop guide’s Tab order to match D150.
- 2026-12-31 · The collector accepted M2-01a functionality and requested a [visual review](#m2-01a-photo-layout-review) of Add photos and the saved profile. Keep the agreed main picture.
- 2026-12-31 · Chose A for both views (D154). Tried larger previews and long Notes at both sizes in the sketch.
- 2026-12-31 · The collector found long Notes hard to read in the small scrolling area. Compared two ways to read the text below the photo. The D154 photo choices stand.
- 2026-12-31 · The collector accepted the [profile sketch](../design/sketches/m2-profile.html) for now and deferred further work on long Notes. Commit, sync main and stop.
- 2026-12-31 · Applied D154 to [Add photos on Linux and Windows](#m2-01a-native-add-photos-review). Native layout shown for acceptance.
- 2026-12-31 · The collector accepted the native Add photos layout at `bd78ec2`. Marked M2-01a done and M2-01b ready for specs. Commit, sync main and stop.
- 2026-12-31 · Started M2-01b. Proposed [D155](#d155-profile-photo-changes) for the album and safe changes to a saved picture.
- 2026-12-31 · Reached [M2-01b focused Red](#m2-01b-spec-review). The collector approved D155 and requested commit, sync and stop before implementation.
- 2026-12-31 · Implemented D155 and the approved restart assertion correction. [Verification and desktop review](#m2-01b-implementation-review) passed with the recorded gaps. Await collector acceptance.
- 2026-12-31 · Committed the verified implementation as `b91aad8`. The collector requested a status update, commit, main sync and stop.
- 2026-12-31 · Requested twice the preview size and a [review of the album and diary](#m2-01b-album-layout-review). Reconfirmed D113 and requested consistent interactions throughout the app.
- 2026-12-31 · The collector approved the updated [diary sketch](../design/sketches/m2-photo-diary.html), including the matching action rows in the workspace and full screen. Native album acceptance remains open.
- 2026-12-31 · Committed the preview change, approved sketch and consistency guidance as `b23cb5e`. The collector requested documentation of the feedback, commit, main sync and stop.
- 2026-12-31 · The collector brought the [profile diary](#d159-profile-diary) into M2-01b and approved testing all shared actions by selected photo ID. [Implementation and desktop review](#m2-01b-profile-diary-review) await collector acceptance.
- 2026-12-31 · The collector requested the remaining viewing controls from scene 3 in M2-01b. [D160 implementation and verification](#m2-01b-viewer-review) cover profile pictures. Commit, sync main and stop before M2-01c.
- 2026-12-31 · The collector authorized M2-01c while deferring UI adjustments to the profile viewer. Viewer acceptance remains open. Revisit the concerns before extending the viewer to both albums in M2-04.
- 2026-12-31 · The collector approved updating the [duplicate row test](../../tests/Orchideskit.Tests/CollectionWindowStylesTests.cs#L1097) for option B. The square starts at the old name position, 22 DIPs from the left. The name follows the square by 8 DIPs. Keep the ID, focus, selection and contrast checks.
- 2026-12-31 · [Sidebar review](#m2-01c-sidebar-review). The collector chose pictures in both browsing and checkbox rows and approved the Skia renderer for four layout cases with unchanged assertions.
- 2026-12-31 · The collector accepted the running sidebar and authorized M2-02a. The profile viewer UI review remains open.
- 2026-12-31 · Started M2-02a with [event photo storage](#m2-02a-storage-review). The event editor and History workflow remain open.
- 2026-12-31 · The collector approved [D162](#d162-event-photos), the related test updates and the Windows outage setup change. Stop after documenting, committing and synchronizing the storage work.
- 2027-01-01 · Resumed M2-02a only. The [editor and History](#m2-02a-editor-and-history-review) are ready for collector review.
- 2027-01-01 · The collector accepted M2-02a and approved Manage photos with a return to History after each correction. Implemented M2-02b through [storage](#m2-02b-storage-review) and [History](#m2-02b-history-review).
- 2027-01-01 · The collector accepted M2-02b at `f62950c`.
- 2027-01-01 · The collector accepted M2-02c at `5cba74f` after the [session photo review](#m2-02c-session-photo-review).
- 2027-01-01 · The collector approved reusing the [profile viewer](#m2-01b-viewer-review) as shown for M2-04a only. See [D165](#d165-browse-both-albums).
- 2027-01-01 · The collector accepted M2-04a at `7ef0d8e` after the [diary review](#m2-04a-diary-review).
- 2027-01-01 · The collector accepted M2-04b at `01229f7` after the [viewer review](#m2-04b-viewer-review).
- 2027-01-01 · The collector authorized M2-04c only and approved updating the conflicting viewer assertions. See the [full-screen review](#m2-04c-full-screen-review).
- 2027-01-01 · The collector accepted M2-04c at `2a279e1`.
- 2027-01-01 · The collector authorized M2-03 only and approved two tabs with one save in [D168](#d168-crop-and-rotate-one-photo).
- 2027-01-02 · Implemented M2-03 and verified both albums on Linux and Windows 11.
- 2027-01-02 · The collector accepted M2-03 at `919b046`.
- 2027-01-02 · The collector accepted [M1-13](#m1-13-bloom-photo-review) at `9a1e3f2`, including both albums and the backup and recovery picker fix.
- 2027-01-02 · Started the [M2 milestone review](#milestone-review) at `5e8420e`. Checked the native diary, upgrade, backup choices and interrupted recovery. Awaiting collector review.

### M1-13 Bloom photo review

**Baseline and Red.** At `d06e1cc` the 28 files in the [M2-03 verification](#m2-03-crop-and-rotation-review), SDK 10.0.405 and locked dependencies matched. Reused 1,547 .NET and 49 Python passes. After correcting S6966 in the new test harness, all five [Bloom workflows](../../tests/Orchideskit.Tests/Specs/Workflows/BloomRecoverySpecs.cs) and three [scale cases](../../tests/Orchideskit.Tests/Specs/Performance/PhotoCollectionScaleSpecs.cs) passed on the unchanged app. All eight [picker cases](../../tests/Orchideskit.Tests/Specs/Workflows/BackupPickerSpecs.cs) failed when provider errors and cancellation escaped both commands. See `artifacts/m113/red2-*.log` and `portal-abort.log`.

**Fix and review.** [PickPath](../../src/Orchideskit/MainWindow.BackupRecovery.cs#L38) handles provider errors and cancellation before any backup or replacement. All 16 focused cases passed. Pi cleared the six files in `artifacts/m113/build1.sha` (SHA-256 prefix `d7fb057a2e7e`). The second Bloom and profile share one synthetic crop pattern, so pixels alone cannot distinguish that pair. The workflow also checks the event ID, caption and original digest. The two Blooms have opposite rotations. The incomplete-diary case checks distinct incoming and outgoing pictures across reused IDs.

**Linux Green.** On `d06e1cc` plus those six files, `bash scripts/scratch.sh verify` passed locked restore, whitespace, 49 Python tests, code health, formatting, Debug build and security. All 1,563 .NET cases passed with zero failures and skips. Line coverage was 94.1% overall, 100% in Orchid and 95.4% in OrchidStore. The separate Release build passed with zero warnings and errors. See `verify-build1.log` and `release-build1.log`.

**Photo scale.** Each workload used 96 managed JPEGs from three generated images, including two large copies. Browsing used 130 plants and 2,500 events plus a shared session. The store run used 500 plants and 5,000 events. Timings include driver waits and peak memory covers the test process. Temporary storage was sampled at staging and before commit. These observations exclude the private SQLite snapshot and can miss transient peaks.

**Linux Debug.** At 720×600 and 1280×800 respectively, selection through eight thumbnails took 1,010 and 850 ms, opening a Bloom took 298 and 332 ms and advancing one photo took 144 and 147 ms. Peak working set was 346 MiB. Full backup took 213 ms and replacement with safety copy took 443 ms. Originals used 269,810 bytes and rebuilt previews used 417,044. Staged and published ZIP sizes matched at 464,045 bytes for backup and 464,068 for the safety copy. Before commit the incoming originals added 269,810 bytes alongside 12,356 bytes in staging and a 673,568-byte journal. See `build1-PhotoCollectionScaleSpecs.log`.

**Windows 11 Pro build 26300.** The Release build had no warnings or errors. All 16 focused cases passed. At 720×600 and 1280×800 respectively, selection took 1,271 and 781 ms, opening a Bloom took 266 and 492 ms and advancing took 122 and 181 ms. Peak working set was 292 MiB. Full backup took 419 ms and replacement with safety copy took 1,781 ms. The staged and published ZIPs were 464,035 and 464,061 bytes for backup and safety respectively. Original, preview, precommit staging and journal sizes matched Linux. See `artifacts/m113/windows.txt`.

**Desktop recovery.** On the starting revision, Linux under Mutter and Xwayland showed three same-date Blooms in a fictional collection. Crop and rotation survived reopening the editor in both themes. At 1280×800, a private file portal supplied the paths. Cancelling preserved the diary. Replacing with the photo-free ZIP cleared warm thumbnails to sprouts, and recovering the safety copy brought the pictures back. Missing-original recovery preserved the 11 photo records and 13 surviving files for repair. On Windows, native controls in light at 1264×704 and dark at 720×600 with 150% app text showed distinct pictures on same-date Blooms, two same-name plants, offline recovery, photo-free cancellation and replacement, safety undo, legacy reused IDs and repair preservation. Archived and restored events were checked through the app driver.

**Native regression.** With the fix, Linux repeated the missing Save and Open methods. Both returned focus to **More** with the selection, records and files unchanged. Both retries succeeded and the recovered diary matched all 11 referenced original digests. Recovery can assign new internal file keys, so the final comparison used the photo associations and contents. In a native Windows window, simulated COM failures and cancellation kept the profile and event images, returned focus and allowed retry. See `artifacts/m113/index.html`, `desktop/picker.txt` and the Windows reports `%TEMP%\m113-native-continuation-report.txt` and `%TEMP%\m113-patch-windows-report.txt`.

**Limits.** The desktop checks used automation and controlled file paths. Physical input, OS text scaling, speech, the full collector walkthrough and sustained camera-file loads remain open. Keep the [earlier desktop gaps](#m2-03-crop-and-rotation-review), D148 and long Notes open.

**Orca.** Run `run_df4af88fa283` used the requested fresh worker models and efforts. Fresh Codex launches showed YOLO. Some follow-ups lacked fresh settings or permission evidence. Orca removed the two Linux and one Windows verification worktrees and kept both named branches.

### M2-03 crop and rotation review

**Scope.** The collector approved [D168](#d168-crop-and-rotate-one-photo) for one saved photo in either album. The two tabs share one save. The viewer’s commands, import review and batch caption editor keep their existing behavior.

**Baseline and Red.** At `1b3e281`, the 16 files checked for [M2-04c](#m2-04c-full-screen-review), SDK 10.0.405 and locked dependencies matched. Reused 1,507 .NET and 49 Python passes. After two test helper extractions for S3776, all 30 new [workflow](../../tests/Orchideskit.Tests/Specs/Workflows/PhotoFramingSpecs.cs), [input](../../tests/Orchideskit.Tests/Specs/Workflows/PhotoFramingInputSpecs.cs) and [failure](../../tests/Orchideskit.Tests/Specs/Workflows/PhotoFramingFailureSpecs.cs) cases failed on the missing **Crop and rotate** tab. See `artifacts/m203/red2.log`. All 30 passed after implementation.

**Saving and recovery.** [PhotoSelection](../../src/Orchideskit/PhotoSelection.cs) keeps the crop in original pixels while the [editor](../../src/Orchideskit/PhotoFramingEditor.axaml) displays a bounded copy. The [writer](../../src/Orchideskit/OrchidStore.PhotoEdits.cs) checks the full opening frame and the stored original. It retires the verified old preview before committing, so immediate removal cannot leave that copy behind. If the commit fails, the previous saved crop rebuilds from the original.

**Independent review.** Pi found an unbounded file read if the original grew after opening. Of five [review cases](../../tests/Orchideskit.Tests/Specs/Workflows/PhotoFramingReviewSpecs.cs), the missing size warning failed. Two unsafe preview cases, cancellation during loading and a failed commit passed. Save now checks the 128 MiB limit before reading, bounds the read to the opening length and checks again. The security scan flagged two SQL assignments. Both now use explicit constant queries with bound values. No rules or existing tests changed.

**Desktop corrections.** Linux review found moving profile tabs and missing full-screen save feedback. All three [regressions](../../tests/Orchideskit.Tests/Specs/Workflows/PhotoFramingFeedbackSpecs.cs) failed. Moving the date hint below the tabs fixed the first shift. A long name still moved the tabs by 25 pixels in both [heading cases](../../tests/Orchideskit.Tests/Specs/Workflows/PhotoFramingHeadingSpecs.cs). Both pages now keep the same album and photo ID heading. Full-screen profile edits confirm the saved photo until the selection changes. Pi cleared the final changes. All 161 focused Linux cases passed, including 40 framing cases. See `red3.log`, `red4.log`, `red5.log` and `build6.log`.

**Linux Green.** On `1b3e281` plus the 28 files in `artifacts/m203/build6.sha` (SHA-256 prefix `63bad3957cd6`), `bash scripts/scratch.sh verify` passed locked restore, whitespace, 49 Python tests, code health, formatting, Debug build and security. All 1,547 .NET cases passed with zero failures and skips. Line coverage was 94.1% overall, 100% in Orchid and 95.4% in OrchidStore. See `verify-build6.log`.

**Linux desktop.** The designer reviewed the running app on CachyOS under Mutter and Xwayland. At 720×600 in both themes the profile tabs now stay at y=115. Keyboard editing, a corner drag and moving the cropped area worked. The profile and sidebar refreshed. The full-screen confirmation cleared on stepping to the next picture by keyboard. Reset, Escape and reopening preserved the saved crop. At 1280×800 a missing Bloom original left the draft open. Restoring it allowed retry with the original digest unchanged. See `artifacts/m203/index.html`, `desktop/report.txt` and `extra/report.txt`. The two hash logs for the first desktop run contain 24 matching files despite the report counting 23.

**Windows 11 Pro 26H2.** On build 26300.10251, Release built without warnings. All 156 initial focused tests passed. The final run passed all 40 framing cases. UI Automation exercised both albums, save and reopen, reset and cancellation. The final profile check confirmed stable tabs and the full-screen save notice, focus return and clearing on navigation. See `%TEMP%\m203-windows-report.txt`, `m203b-windows-report.txt` and `m203c-windows-report.txt`.

**Large images and limits.** On Linux with 91 photos, opening the editor through to the crop image took 3.73 seconds for a synthetic 3600×2400 EXIF image. Peak resident memory was 368 MiB and the collection used 11.3 MiB after retry. On Windows a synthetic 6000×4000 photo opened upright at 4000×6000 in 5.95 seconds with a peak working set of 246 MiB. Both times include automation waits. These runs used generated images. Real phone files, overlapping decodes, peak temporary storage, malformed input on the desktop, physical Windows input, OS text scaling and spoken feedback remain unverified. Linux 150% display scaling used a 720×600 physical window. The [desktop gaps](#m2-04c-full-screen-review) remain open.

**Orca.** Run `run_0773ec7471b9` used the requested models and effort levels. Fresh launches showed YOLO. Reopened Linux sessions lacked permission-mode confirmation. The Windows worker reversed the exact patch. Orca removed the clean disposable checkout and retained its branch.

### M2-04c full-screen review

**Scope.** The collector approved updating the [M2-04b command check](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.EventViewer.cs#L88) for [D167](#d167-view-one-event-full-screen). **Full screen** follows **Open original** in the layout and Tab order. F enters and leaves the viewer. Event photos still offer neither a main choice nor a move. The [same window](../../src/Orchideskit/MainWindow.Album.cs) serves both albums.

**Baseline and Red.** At `1bd0054`, all 20 files from M2-04b matched `artifacts/m204b/build4.sha` with SDK 10.0.405 and unchanged locked dependencies. Reused the passing 1,488 .NET and 49 Python tests. All 13 new [navigation](../../tests/Orchideskit.Tests/Specs/Workflows/EventFullScreenSpecs.cs) and [action](../../tests/Orchideskit.Tests/Specs/Workflows/EventFullScreenActionSpecs.cs) cases failed at entry. Nine stayed normal or maximized, three lacked **Full screen** and one detected no request on F. Both updated reflow cases failed on the missing control. All 133 focused cases then passed. No skips. Local evidence is under `artifacts/m204c/` in `red1.log`, `red2.log` and `build1.log`.

**Removal feedback.** Independent review found a late preview failure could hide a successful removal and its cleanup warning. Both [regressions](../../tests/Orchideskit.Tests/Specs/Workflows/EventFullScreenRegressionSpecs.cs) reproduced the missing result. The [save handler](../../src/Orchideskit/MainWindow.EventDiary.cs) now announces the result separately from reload guidance. Extracting the refresh step resolved S1541. Linux passed 1,503 .NET and 49 Python tests. See `red3.log` and `verify-build3.log`.

**Desktop findings.** On Linux, exit from the full-screen gallery to 1280×800 left the selected sixth tile below the viewport. AT-SPI also reported **ContentControl** for both event headings. Of four [return cases](../../tests/Orchideskit.Tests/Specs/Workflows/EventFullScreenReturnSpecs.cs), both heading checks failed on an empty name and the 720×600 tile sat 227 DIPs above its viewport. The wide headless case passed. See `red4.log` and `desktop/light-gallery-escape.png` for the native failure.

**Correction.** Both [event headings](../../src/Orchideskit/ProfileAlbum.Events.cs) now reuse the selected row’s accessible name. On exit, the [inner gallery](../../src/Orchideskit/ProfileAlbum.Gallery.cs) reveals the selected picture as the window changes size. Keyboard focus remains on **Full screen**. All four return cases and both removal regressions passed. Pi cleared the final 16 files in `build4.sha` (`8c8040eac254`). See `build4.log`.

**Linux desktop.** The designer compared scene 3 and F with the running viewer on CachyOS, Mutter 51.2 and Xwayland. The 1280×800 diary opened full screen at 1600×1000. Navigation from photo six to five and back updated the caption and position while keeping the date and note for Bloom #3. Edit and removal opened for photo #9. Escape dismissed each dialog and restored action focus. From the original, Escape first left full screen, then restored the preview. Closing the diary restored the Vanda search, orchid #124 and focus on preview six at (796, 573). Removing the opener returned focus to the five-photo count. Removing the sole picture on Bloom #2 returned to **Add photos** on that event. Profile removal cancellation retained photo #14. See `desktop/report.txt` and the local walkthrough at `artifacts/m204c/index.html`.

**Final Linux desktop.** Both themes exposed the event number, type, date and note as the heading in each mode. On exit, the sixth tile spanned y=524–747 within the gallery at y=285–747. Focus returned to **Full screen**. The designer cleared both findings. From the search field, Tab reached the sixth preview. Enter, F, Left, Right, two Tab cycles and two Escapes returned to that preview. Double-click restored the maximized 1600×961 client. Cancelling a profile caption edit preserved the database value and restored **Edit photo** focus.

At 150% app scale on a 1080×900 monitor, both themes kept all full-screen controls within 720×600 logical pixels. The windowed client extended 39 physical pixels below the virtual monitor. Its viewer controls remained visible. Separate OS text scaling, measured contrast and spoken feedback remain unchecked. See `extra/report.txt` and `extra/narrow/`.

**Linux Green.** On `1bd0054` plus the 16 files in `build4.sha`, `bash scripts/scratch.sh verify` passed locked restore, whitespace, 49 Python tests, code health, formatting, Debug build and security. All 1,507 .NET tests passed with no failures or skips. Line coverage was 94.0% overall, 100% for Orchid and 95.5% for OrchidStore. See `verify-build4.log`.

**Windows 11 Pro, build 26300.** The disposable checkout matched all 16 files after patch `c34af9e6c287`. Release built with zero warnings and errors. The 139 focused cases passed, including all 19 new cases. Native UI Automation exercised sixth-preview actions, the event fallback after removal and profile return. The 1264×704 window at (8, 35) returned to the same bounds after 1280×800 full screen. Tile six was visible at (877, 463) with a 192×222 frame and **Full screen** focused. See `%TEMP%\m204c-build4-windows-report.txt`.

The Windows UI Automation raw tree exposed a level-three heading with the full name of event #40 in both modes. Search and original inspection survived their round trips and the maximized window returned to its prior bounds. Like scene 3 and F, the captures showed event type, date, note, position, caption, navigation and selected actions. The app also displayed the event ID, put the note on a second line and labeled the return **Back to History**. See `%TEMP%\m204c-raw-followup-report.txt`.

**History return on Windows.** The first measurement started with the opener off screen. On repeat, the sixth preview on event #40 was fully visible before opening. It occupied the same 64×64 square at (799, 663) before and after, with History at 80%. Focus returned to that preview with the Vanda search and orchid #5 selected. The full-screen commands were within bounds. Scrolling exposed the windowed action row. See `%TEMP%\m204c-scroll-uia.txt`. The Windows checks used programmatic UI Automation. Physical keyboard and pointer input, OS text scaling and spoken feedback remain unverified there.

**Orca.** Run `run_a513f9932d13` used Linux Pi for independent review and Windows 11 Codex CLI for native checks. Fresh Codex launches showed the requested models, efforts and YOLO flags. Reopened Linux sessions showed the requested models and efforts without confirmation of their permission mode. The Windows worker reversed the patch. Orca removed the clean child checkout and retained its branch.

### M2-04b viewer review

**Scope.** The collector approved reusing the windowed layout in [scene 3](../design/sketches/m2-photo-diary.html). The [gallery](../../src/Orchideskit/ProfileAlbum.Gallery.cs) borrows the selected event’s thumbnails. [Event actions](../../src/Orchideskit/MainWindow.EventDiary.cs) reuse the caption editor and confirmation dialogs. The [original](../../src/Orchideskit/OrchidStore.PhotoPreviews.cs) is checked against the saved digest before decoding. See [D166](#d166-inspect-previews-and-originals).

**Baseline and Red.** At `f695577`, the 26 files from [M2-04a](#m2-04a-diary-review), SDK 10.0.405 and locked dependencies matched the previous 1,453 .NET and 49 Python passes. All 19 [original cases](../../tests/Orchideskit.Tests/Specs/Workflows/EventViewerOriginalSpecs.cs) failed on missing **Open original**. The first read changes passed 221 existing cases. All eight [gallery](../../tests/Orchideskit.Tests/Specs/Workflows/EventViewerGallerySpecs.cs) and six [action](../../tests/Orchideskit.Tests/Specs/Workflows/EventViewerActionSpecs.cs) cases then failed on the missing controls. No skips. Linux logs are under `artifacts/m204b/` in `red1.log`, `read-package.log` and `red2.log`.

**Layout and review.** The first integration passed 117 of 118. At 720×600 a long note on another event pushed the selected row to y=601. Measuring the selected row and sizing the picture in the same layout pass restored visibility. Moving gallery methods out of the 448-line control cleared code health. All 118 passed (`build2.log`). Independent review found a late thumbnail could appear under its old Bloom after a move. Both [regressions](../../tests/Orchideskit.Tests/Specs/Workflows/EventViewerThumbnailRegressionSpecs.cs) showed the wrong 64×96 image. [History](../../src/Orchideskit/MainWindow.EventPhotos.cs) now checks the owner and request, and the store checks the live event and file key around thumbnail generation. Both passed including reload (`red3.log`, `build3.log`). Pi cleared all 20 files in `build3.sha` (`34c665fe524c`).

**Linux desktop.** The [approved controls](../design/README.md#m2-photo-diary) matched the running diary on CachyOS under Xvfb. Both themes covered the grid, selection by pointer and keyboard, zoom, drag, Fit, original and return, single-caption save, cancelling removal, resizing and focus on the opening count. The designer reviewed 1280×800 and 720×600 at 1× and the light grid and narrow view at 1.5×. See `desktop/report.txt` for these checks and `artifacts/m204b/index.html` for the walkthrough, including the later corrections.

**Final Linux desktop.** The corrected grid showed the current thumbnails in both themes. At 720×600, Right and Enter opened picture 2 of 6 and widening preserved it. With **Vanda** in search, returning to the scrolled preview restored its focus and 64×64 bounds at (436, 558). Dark 1.5× app scaling covered the grid, caption editor and profile main choice.

**Linux performance.** The isolated fixture had 91 photos, including 86 on one event and four 3600×2400 JPEGs with camera orientation. One keyboard selection took 157 ms through AT-SPI. Fifteen rapid steps ended at 18 of 86. A damaged original left the preview visible. Restoring it allowed retry. Peak resident memory was about 403 MiB. The last sample measured 7,909,520 bytes of originals, 4,219,885 of optimized images and 65,536 of other collection files. These synthetic samples set no general bound. See `desktop-final/report.txt`.

**Profile and pointer checks.** In both themes the second profile photo kept its caption and main status after original inspection and removal cancellation. Portrait and landscape fixtures kept their framing in the square profile and sidebar through wide, narrow and wide again. See `desktop-repeat/report.txt`.

The Linux desktop exposed a native popup problem. After selecting event picture 2, open the original, return to its preview, hover over **Gallery** until the tooltip appears and move directly to the center of **Edit photo**. In both themes the tooltip covered the target and the first click missed. A gradual approach worked. Placing the [tooltip](../../src/Orchideskit/ProfileAlbum.axaml) above Gallery left 24 pixels between it and the action row on the 1280×800 display. All six native replays opened the correct editor on the first click and Escape restored focus. Compare `click/report.txt` and `click-final/report.txt`. Pi cleared the final 20 files in `build4.sha` (`30431a9e6599`).

**Linux Green.** On `f695577` plus those 20 files, `bash scripts/scratch.sh verify` passed locked restore, whitespace, code health, formatting, Debug build and security. All 1,488 .NET tests passed with no failures or skips. All 49 Python tests passed. Line coverage was 94.0% overall, 100% for Orchid and 95.5% for OrchidStore. See `verify-final.log`.

**Windows 11 Pro, build 26300.** Before the tooltip correction, the disposable checkout matched all 20 files. Locked restore and Release build passed with zero warnings or errors. All 273 focused tests passed with no skips, including all 35 new cases. Programmatic UI Automation checked event selection, grid switching, History return, removal cancellation and caption cancellation and save. An earlier run checked zoom, Fit and return from the original on the unchanged viewer. After an overlapping probe interrupted scratch cleanup, the worker inspected and removed the two generated files. The final probes ran sequentially.

The 46-picture event exposed all tiles in 2.303 seconds including a fixed two-second wait. Peak working set at observation was 183,984,128 bytes. The sample included 52 originals (397,948 bytes), 52 previews (49,703 bytes) and no visible temporary files at that point. See `%TEMP%\m204b-final-report.txt`. The worker reversed the patch. The clean checkout was removed and its branch kept.

After the tooltip correction, the final Windows Release build had zero warnings and errors. All 120 focused cases passed without skips. UI Automation verified the event gallery, editing picture 2, cancelling and retaining the selection. It could not measure the native tooltip position. See `%TEMP%\m204b-tooltip-report.txt`. The patch was reversed and the clean checkout removed with its branch retained.

**Still open.** Windows visual checks, exact window sizes, theme and scaling coverage, focus return, pan and rapid original changes. Both platforms still need physical input, spoken screen reader output, independent OS text scaling, representative camera workloads and peak temporary and safety-copy storage measurements. The [earlier gaps](#m2-04a-diary-review) remain open.

### M2-04a diary review

**Scope.** [D165](#d165-browse-both-albums) joins [History](../../src/Orchideskit/TimelineRow.axaml) and [both albums](../../src/Orchideskit/ProfileAlbum.Events.cs) in one viewer. [Event previews](../../src/Orchideskit/MainWindow.EventDiary.cs) use the existing read queue and verify the live event and file key. Removal reuses the existing confirmation and transaction. The schema and backup format are unchanged. The event grid, editing and original inspection remain in M2-04b and full screen in M2-04c.

**Baseline and Red.** At `dab46d9`, the 16 checked files, SDK 10.0.405 and locked dependencies matched the [previous verification](#m2-02c-session-photo-review) of 1,427 .NET and 49 Python tests. Linux evidence is in `artifacts/m204a/`. The initial build found S3358 in the new driver. Two new recovery tests now check fresh file keys and compare all other fields under D145. All 20 cases in [PhotoDiaryBrowsingSpecs](../../tests/Orchideskit.Tests/Specs/Workflows/PhotoDiaryBrowsingSpecs.cs), [PhotoDiaryRemovalSpecs](../../tests/Orchideskit.Tests/Specs/Workflows/PhotoDiaryRemovalSpecs.cs) and [PhotoDiaryReadSpecs](../../tests/Orchideskit.Tests/Specs/Workflows/PhotoDiaryReadSpecs.cs) failed on missing preview actions (15), counts (2) or album switches (3). No skips. See `red3.log`.

**Review and fixes.** The app build caught S3358 in the list width calculation. [PhotoDiaryRegressionSpecs](../../tests/Orchideskit.Tests/Specs/Workflows/PhotoDiaryRegressionSpecs.cs) reproduced both preliminary Pi findings. Escape during reload now restores the opening preview when the rows return, provided focus has stayed put. Stepping to a healthy photo clears its predecessor’s warning. Six clipped profile layouts prompted tighter spacing. In two cases the collector approved scrolling to the top after checking focus on a deep History preview, before checking the compact header. All assertions remain. The next run passed all 98 cases (`build3.log`).

**Layout and keyboard.** The Linux desktop exposed a tab jump of 325 pixels at regular width and 104 at minimum width. Pi also flagged a long note obscuring the selected event and Right losing focus when **Reload History** disappeared. [PhotoDiaryInteractionRegressionSpecs](../../tests/Orchideskit.Tests/Specs/Workflows/PhotoDiaryInteractionRegressionSpecs.cs) reproduced all three issues. The narrow tab case initially passed headlessly. After the wide fix it caught an 11 DIP shift. Grouping the tabs, bounding the narrow list and focusing an enabled arrow brought all 35 focused checks to Green (`build7.log`). Pi cleared the final layout (`ctx_9de868a73002`). The 15 source and 11 test files match `build7.sha` (`5950128f061a`).

**Linux Green.** On `dab46d9` plus those 26 files, `bash scripts/scratch.sh verify` passed locked restore, whitespace, code health, format, Debug build with warnings as errors and security. All 1,453 .NET tests passed with zero failures or skips. Python reported 49 tests OK. Line coverage was 93.9% overall, 100% for Orchid and 95.5% for OrchidStore. See `verify-build7.log`.

**Linux desktop.** On CachyOS under Xvfb at 1×, AT-SPI and the designer confirmed stable tabs in both themes at 1280×800 and 720×600. Preview 3 opened picture 3 of 6 and returned focus to that preview. The count opened picture 1. Two matching Blooms remained distinguishable by event number. Pointer and keyboard navigation worked. Cancel preserved all pictures. In light mode, confirming removal left five photos after restart. Removing the last photo on another Bloom restored focus to **Add photos** on that event at the same reading position. See `index.html` for the walkthrough and `final-desktop/results.txt` for the checks. A light-theme run at 1.5× display scaling used a 1080×900 client. From the focused plant, Tab and Enter opened the diary and Event photos, Right and Left changed pictures, and Escape returned focus to **View photos**. See `scaled/results.txt`.

**Windows 11 Pro, build 26300.** The disposable checkout matched all 26 hashes. Release built with zero warnings or errors and passed all 238 focused cases. On the running app with fictional data, UI Automation checked the event count, exact preview, tab positions and selection, focus return, cancellation and same-name isolation. The reported window bounds were 720×600 and 1264×761. See `%TEMP%\orchideskit-m204a-windows-ctx_1cad265ca3a5\report.txt`. The patch was reversed and the clean checkout removed. Its branch remains.

**Still open.** Windows visual checks, both Windows themes and scaling, exact Windows client dimensions and an unconstrained 1280×800 walkthrough. Both platforms still need physical input, spoken screen reader output and independent OS text scaling. Larger app text ran headlessly. The headless suite covered failure and recovery. Native removal confirmation ran in light mode on Linux. The [earlier gaps](#m2-02c-session-photo-review) remain open.

### M2-02c session photo review

**Scope.** [D164](#d164-session-photos) extends the [event editor](../../src/Orchideskit/EventWindow.axaml) and [session save](../../src/Orchideskit/OrchidStore.cs) to keep pictures with their recipient IDs. The [import journal](../../src/Orchideskit/OrchidStore.PhotoImports.cs) protects the whole save. The schema and backup format are unchanged. Evidence is under `artifacts/m202c/` on Linux unless noted.

**Baseline and Red.** On `721cc64`, the prior Linux run at `f62950c` still matched all 24 checked files, the SDK and locked dependencies. It passed 1,409 .NET and 49 Python tests. The initial focused run passed 139 of 151 with 12 failures on missing **Add photos** actions (`red.sha`, `red.log`). [EventSessionPhotoWorkflowSpecs](../../tests/Orchideskit.Tests/Specs/Workflows/EventSessionPhotoWorkflowSpecs.cs) covers namesakes, duplicate checks, cancellation, recipient removal and History. [EventSessionPhotoFailureSpecs](../../tests/Orchideskit.Tests/Specs/Workflows/EventSessionPhotoFailureSpecs.cs) covers retry, file changes, display failure and both restart outcomes. [EventSessionPhotoContinuitySpecs](../../tests/Orchideskit.Tests/Specs/Workflows/EventSessionPhotoContinuitySpecs.cs) covers family links, backup with photos, Activity corrections, restoration and removal protection.

**Review.** The first build stopped on S3267. The loop now selects the recipient IDs. Pi (`ctx_c60a5bcb1e10`) identified a clipped recipient row and stranded originals if a failed import couldn’t clean up before retry. [EventSessionPhotoRegressionSpecs](../../tests/Orchideskit.Tests/Specs/Workflows/EventSessionPhotoRegressionSpecs.cs) reproduced both failures. The other 250 cases passed (`build2.log`). Tab now exposes the whole row when it fits. The session writer reconciles pending imports before saving, even if the draft no longer contains pictures. The test replays a captured journal and originals after rollback to simulate temporarily blocked cleanup. Pi cleared the fixes (`ctx_a78eab3f66d7`). All 252 focused checks passed, including the 18 new cases (`build3.log`, `build3.sha` at `969d93a7ebcf`).

**Linux.** `bash scripts/scratch.sh verify` passed locked restore, whitespace, code health, format, the Debug build with warnings as errors, and security checks. All 1,427 .NET tests passed with zero failures or skips. Python reported 49 tests OK. Line coverage was 93.8% overall, 100% for Orchid and 95.4% for OrchidStore. See `verify-build3.log`.

**Linux desktop.** On CachyOS under Xvfb at 1×, the GTK picker assigned different photos to Vanda #3 and #2. After restart, their event IDs and original bytes matched. Vanda #1 had an event without a photo. AT-SPI exposed the recipient names and IDs. The designer reviewed light and dark captures at 720×600 and 1280×800. The photo controls wrap at minimum width and the save and cancel actions stay visible. See `desktop/results.txt` and `desktop/*-populated.png`. In a second light 720×600 run, Tab revealed the last row. Removing that recipient and pressing Escape restored the three checks without abandoned attachments. A changed original blocked saving until reselection. Retry saved one event per plant and the photo on the intended ID (`focus/results.txt`).

**Windows 11 Pro, build 26300.** All 16 source and test files matched. Release built with zero warnings or errors and passed all 252 focused tests. UI Automation distinguished two same-name recipients, opened and cancelled the picker, and confirmed the remaining recipient could still add photos after removal. Saving without a type asked for an event type. See `%TEMP%/m202c-win-tests-corrected.log`, `m202c-win-uia-event.log` and `m202c-win-uia-cancel.log`. The patch was reversed and the clean verification worktree removed. Its branch remains.

**Still open.** A complete native keyboard-only pass, spoken output, physical input, enlarged desktop text, and native failure partway through multiple imports. The Windows desktop check did not cover attaching, saving and reopening pictures or the size and theme comparison. The coordinator used managed permissions. Fresh Codex launches confirmed YOLO. Reopened Linux sessions lacked fresh confirmation. No host settings changed.

### M2-02b History review

**Scope.** The [History row](../../src/Orchideskit/TimelineRow.axaml) opens [Manage photos](../../src/Orchideskit/EventPhotoWindow.axaml) for one event. The [manager](../../src/Orchideskit/EventPhotoWindow.axaml.cs) lists other live events on the orchid and uses the [shared photo confirmation](../../src/Orchideskit/PhotoChangeWindow.axaml.cs) for replacement and removal. [History](../../src/Orchideskit/MainWindow.EventPhotos.cs) reloads the pictures and returns focus to the source. Evidence is under `artifacts/m202b/`.

**Red.** On the [verified storage changes](#m2-02b-storage-review), all 25 new cases failed on missing **Manage photos** at [the History action lookup](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.EventPhotoManager.cs#L29). These include 12 [workflow](../../tests/Orchideskit.Tests/Specs/Workflows/EventPhotoCorrectionWorkflowSpecs.cs), five [review](../../tests/Orchideskit.Tests/Specs/Workflows/EventPhotoCorrectionReviewSpecs.cs) and eight [failure](../../tests/Orchideskit.Tests/Specs/Workflows/EventPhotoCorrectionFailureSpecs.cs) cases. See `red-ui.log` and `red-ui.sha` (`6b0d56a97035`).

**Modal return.** The first focused run passed 108/125. Nine cases released Escape on a disposed dialog and eight timed out during cleanup. The new [driver](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.EventPhotoCorrections.cs) releases the key on a live window and dismisses each remaining dialog in turn. No assertion or timeout changed. The next run passed 16/25, exposing nine timeouts returning from a successful replacement or removal. Keep the manager disabled for one UI turn while its child closes, then dismiss the manager. All 25 passed. Pi cleared the initial implementation and rechecked the three changed files (`ctx_bac968416d55`, `ctx_a546ceda25c0`). See `ui1.log`, `ui2.log` and `ui3.log`.

**Native review.** On CachyOS, Xvfb at 1× showed the controls in both themes at 720×600 and 1280×800. The first dark run rendered light. Repeating with an isolated D-Bus theme portal produced distinct dark captures. With keyboard input, moving photo #5 from event #3 to lookalike #1 kept the caption and returned focus to the source. Cancelling removal preserved all six records. Removing #4 kept the other five. Both changes survived restart. The GTK picker opened the replacement review with **Cancel** focused. An initial selection gave a read error. Selecting a fresh copy worked. See `desktop/results.txt`.

**Accessibility.** The designer found the layout consistent with D163 but noticed that the Linux AT-SPI names of all three actions omitted the initial picture number, including after cancellation. Changing selection added the number. The new [accessibility regression](../../tests/Orchideskit.Tests/Specs/Workflows/EventPhotoCorrectionAccessibilitySpecs.cs) failed on all three names (`names-red.log`). Initialize the names after focusing the first photo and update them on each selection. Pi cleared the final change (`ctx_2b35140defd9`).

**Final inputs.** `integrated.sha` covers 24 source and test files on `16e7949`. Its SHA-256 is `d8eebb2f06ea58341534393c2776578cdb1efd8387ccebd89a59f4b3ed615f5d`. Windows verified each file and patch `a1dd8b2f7a5ad3f3bc4ed4a1073b8ed7bbf3b0594e4b078d7944cd9240506c6c`.

**Linux follow-up.** AT-SPI now reported #4 for all three commands on opening and after Move and Escape, then #5 and #4 after Down and Up. The stored replacement matched the selected file and database digest. The source stayed intact, the old app original disappeared and the event and caption were unchanged. See `names/results.txt`.

**Windows 11 Pro.** On the 22 files in `ui3.sha`, all 178 focused tests passed. In the running app, cancelling removal kept the selection. Confirming removal closed both dialogs and left the event and source intact (`%TEMP%\m202b-desktop-observations.txt`). After the accessibility fix, locked restore and Release build passed with zero warnings or errors. All 179 focused tests passed, including 53 storage and 26 workflow cases. Windows UI Automation confirmed #1 on all three commands at opening and after cancelling removal. The initial automation hit a stale element. Retrying in the isolated app succeeded. See `%TEMP%\m202b-access-check.log` and `%TEMP%\m202b-access-native-evidence.log`. Removed the clean Windows verification checkout and retained its branch.

**Linux Debug.** Full verification passed with locked restore, health checks, formatting, build with zero warnings or errors, 49 Python tests and 1,409 .NET tests with zero failures or skips. Line coverage was 93.8% overall, 100% Orchid and 95.4% OrchidStore. Semgrep reported zero findings on 249 targets. Gitleaks scanned zero commits. See `integrated-verify.log`.

**Still open.** Spoken screen reader output, physical input, a complete keyboard-only native run, enlarged text on the desktop, native Archive and failure scenarios, and Windows move, replacement, restart and visual comparisons. The automated workflows cover enlarged app text, Archive and retry. The coordinator used managed permissions. Fresh Codex launches showed YOLO. Reopened Linux sessions lacked the launch flag. Windows follow-ups used the original session. No host settings changed.

### M2-02b storage review

**Scope.** On `16e7949`, [MoveEventPhoto](../../src/Orchideskit/OrchidStore.EventPhotos.cs#L28) checks both live events in one update. [ChangePicture](../../src/Orchideskit/OrchidStore.PictureChanges.cs) shares the original verification and cleanup journal across albums. [Main photo succession](../../src/Orchideskit/OrchidStore.ProfilePhotos.cs) remains profile-only. No schema or backup change. Evidence below is under `artifacts/m202b/`.

**Red.** The 37 files in `artifacts/m202a/ui/changes.sha` matched the SDK 10.0.405 Green of 1,330 .NET and 49 Python tests. The first run stopped at CA1508. Pairing owner and destination in the fixture kept the same cases. All 53 then failed at [operation lookup](../../tests/Orchideskit.Tests/Harness/EventPhotoDriver.cs#L128), 15 for move and 38 for replacement or removal. See `red-store2.log` and `red-store2.sha` (`dcf3e2d9059f`).

**Checks.** All 397 focused Linux tests passed, including 12 [corrections and full recovery](../../tests/Orchideskit.Tests/Specs/Persistence/EventPhotoCorrectionSpecs.cs), 31 [failure and retry](../../tests/Orchideskit.Tests/Specs/Persistence/EventPhotoCorrectionFailureSpecs.cs) and ten [interruption and cleanup](../../tests/Orchideskit.Tests/Specs/Persistence/EventPhotoCorrectionInterruptionSpecs.cs) cases. A SQLite reader holds commit for capture. The tests replay the pending files against both possible database states. Pi cleared the eight files in `store.sha` (`737b03ff1a6f`, dispatch `ctx_5b27f7772da8`). An intervening write can still prevent safe cleanup of a pending change under D155.

**Linux Debug.** Locked restore, formatting, health, build, 49 Python tests and 1,383 .NET tests passed with no warnings, errors, failures or skips. Line coverage was 93.8% overall, 100% Orchid and 95.4% OrchidStore. Semgrep reported zero findings on 239 targets. Gitleaks scanned zero commits. See `store-verify.log`.

**Windows 11 Pro.** The disposable checkout matched all eight hashes after applying patch `7affb8b4071f`. Setup, locked restore and Release build passed with zero warnings or errors. All 400 focused tests passed including the 53 new cases (`%TEMP%\m202b-windows-check.log`, `ctx_42c5d2a0f5e7`).

### M2-02a editor and History review

**Scope.** On top of [storage](#m2-02a-storage-review) at `efd6b7f`, the [editor](../../src/Orchideskit/EventWindow.Photos.cs) keeps selected photos until save. [History](../../src/Orchideskit/MainWindow.EventPhotos.cs) loads each live event’s pictures, keeps the event readable if a preview fails and returns focus to the same event. The [photo review](../../src/Orchideskit/ProfilePhotoWindow.axaml.cs) shares the profile picker and checks. No schema or backup change. Local evidence below is under `artifacts/m202a/ui/`.

**Red.** Reused the verified SDK 10.0.405 baseline of 1,300 .NET and 49 Python tests. After correcting CA1861 and S8969, 35 cases failed on missing actions or event numbers. The archived caption fixture needed to run before startup. Its isolated rerun failed on the missing **Edit captions**. Together, [workflow](../../tests/Orchideskit.Tests/Specs/Workflows/EventPhotoWorkflowSpecs.cs), [editing](../../tests/Orchideskit.Tests/Specs/Workflows/EventPhotoEditingSpecs.cs) and [interaction](../../tests/Orchideskit.Tests/Specs/Workflows/EventPhotoInteractionSpecs.cs) supplied 28 new cases alongside eight updated action and keyboard cases. See `red-4fdf*` and `red-isolated-e9cf*`.

**Focus.** After fixing S4136, 317 of 318 focused cases passed. Narrowing History moved the focused **Add photos** below the viewport. The [row](../../src/Orchideskit/TimelineRow.axaml.cs) now follows the focused action when layout changes and leaves ordinary scrolling alone. All ten resize and focus cases passed (`iter-29547ea0d544/`).

**Independent review.** Pi found two more problems. The [regressions](../../tests/Orchideskit.Tests/Specs/Workflows/EventPhotoReviewRegressionSpecs.cs) exposed a missing event number for notes differing by a trailing space and, after fixing test dialog cleanup, zero space for a 36 DIP removal button when the filename contained 40 line breaks. History trims only the comparison key. The editor uses a photo number for long names in the warning. Both cases and the existing changed-file retry passed. See `iter-99a5603482b1/`, `iter-9e8643a1b2fd/` and `iter-0f5173e5653a/`. The final review cleared both findings (`ctx_1043c8d6bce5`).

**Closing the editor.** The first full run passed 1,328 of 1,330 .NET tests. The 371-case follow-up reproduced two timeouts at [collection close](../../tests/Orchideskit.Tests/Harness/HeadlessCollectionHarness.cs#L80). `WindowsCalendarReportsFocusInTheActiveWindow` and `OverflowingNotesKeepTheSlimScrollbarBesideTheText` both left an idle Add event dialog open. [OpenEvent](../../src/Orchideskit/MainWindow.Timeline.cs#L277) now relies on the modal editor to guard the picker, review and save instead of blocking close for the whole dialog session. Both cases and the lease checks passed in a 40/40 rerun. Pi cleared the final change (`ctx_52f41e6d5c03`). See `diagnose-close/` and `iter-9903d8c6d377/`.

**Final inputs.** The 37 files in `changes.sha` on `efd6b7f` have C-ordered SHA-256 list digest `9903d8c6d37768aa85f92a633b4153cdb2db06e8bee3a1433cc4d845c1f94787`. Windows verified each file and patch `ef5d3cdd0469d5e55037f1b62888f1274f5146f23930e3743710e1fbba06655e`.

**Linux Debug.** Full verification passed with locked restore, health checks, formatting, build (zero warnings or errors), 49 Python tests and 1,330 .NET tests (zero failed or skipped). Line coverage was 93.8% overall, 100% Orchid and 95.4% OrchidStore. Semgrep reported zero findings on 235 targets. Gitleaks reported no leaks with zero commits scanned. See `verify-9903d8c6d377.log`.

**Windows 11 Pro.** Locked Release build passed with zero warnings or errors. All 279 focused tests passed with no skips, including 30 workflow cases and the two earlier close failures. Native checks covered draft cancellation, saving a photographed event, editing and cancelling captions, adding a second photo from History and viewing History at 720×600. See `%TEMP%\orchideskit-m202a-ctx_9aed63534b80` and `%TEMP%\orchideskit-m202a-ctx_0957d62f110e`. On the final build both Cancel and Close left History unchanged (`%TEMP%\orchideskit-m202a-ctx_4896f8de8dda`). Removed the clean disposable checkout and retained its branch.

**Linux desktop.** On CachyOS at 1× in Xvfb, the six previews wrapped from one row to five plus one under the correct note in both themes at 1280×800 and 720×600. A caption edit persisted on reopening (`after/results.txt`, before the review fixes). The light GTK run at 1280×800 covered multiple selection, picker and draft cancellation, saved Bloom #11, a second picture from History, focus return and both pictures after restart. A changed file left the draft open without partial records. Matching Blooms retained separate numbers. See `gtk/results.txt`. On the final build, close requests during review kept both owners open. Escape returned focus to **Add photos** and then **Add event**. The app closed normally afterward (`close-native/results.txt`). UI review compared the captures with [D162](#d162-event-photos) and found no material mismatch (`ctx_d2a6d521772d`).

**Still open.** Collector acceptance, a complete native keyboard-only pass, spoken output, physical input, larger text, archived matching targets and native retry after a changed file. Windows background input and display limits left keyboard focus, dark mode and 1280×800 unverified there. Fresh Codex workers confirmed YOLO. Reopened Linux sessions lacked the launch flag. The final Windows follow-up showed no permission banner. The coordinator ran with managed permissions. No host settings changed.

### M2-02a storage review

**Scope.** [D162](#d162-event-photos) uses the existing import journal and schema. [Draft review](../../src/Orchideskit/OrchidStore.Photos.cs) checks the Event album and pending files without creating a placeholder event. [Saving](../../src/Orchideskit/OrchidStore.EventPhotos.cs) ties all photos to the returned event ID. A caption update checks the orchid, live event, photo and file key for each picture before committing the batch.

**Red.** The 1,277-test Linux Green at `35cfd3e` with SDK 10.0.405 supplied the baseline. After fixing CS8602 in a failure assertion, 23 cases failed on missing store operations, none skipped. These included ten [save and review](../../tests/Orchideskit.Tests/Specs/Persistence/EventPhotoSaveSpecs.cs), seven [caption](../../tests/Orchideskit.Tests/Specs/Persistence/EventPhotoCaptionSpecs.cs), four [rollback and retry](../../tests/Orchideskit.Tests/Specs/Persistence/EventPhotoFailureSpecs.cs) and two [interruption](../../tests/Orchideskit.Tests/Specs/Persistence/EventPhotoInterruptionSpecs.cs) cases. The restart tests capture the actual staged files while a SQLite reader delays commit and replay both possible database outcomes. See `artifacts/m202a/rerun-e992a213/`.

**Linux.** All 324 focused tests passed. Independent review cleared the storage changes. Locked restore, whitespace, health, formatting, Debug build, 49 Python tests, 1,300 .NET tests and security passed with zero failures or skips. Line coverage was 93.8% overall, 100% Orchid and 95.4% OrchidStore. See `artifacts/m202a/storage-verify.log`. On `35cfd3e` the three production files and five test files had SHA-256 sums of their respective lists `de9aefed39054d1880276115489add26aff5973f42f72b87728a8acbafd9f0f6` and `e992a213555bb5299f0a3d7fcafc9ee4d42713b4521275e30d2f479abbc9202b` in C path order.

**Windows 11.** Release built with no warnings or errors. The worker verified all 32 target hashes from `6ef9d0b` including the sidebar. Patch SHA-256 `d744c020fa26130cdf76bc7bf83ec4393ed92bb42c84b1043fcc35eb98908af3`. Both runs passed 326 of 327, including all 23 event photo cases. [History outage setup](../../tests/Orchideskit.Tests/Specs/Workflows/HistoryAndDivisionWorkflowSpecs.cs#L375) could not rename the disposable database because a file was in use. The holder was unknown. Five isolated reruns passed. With the verified sidebar alone all 304 existing cases passed. See Orca run `run_4718fce3bcb6`, Windows dispatches `ctx_ea8c40636d23`, `ctx_829a5c23ba09`, `ctx_870e09dc8d67` and `ctx_892ed8a1e926`.

**Windows comparison.** With storage code and the original tests, `ctx_d87bafd080b3` passed 303/304 then 304/304. The same [setup call](../../tests/Orchideskit.Tests/Specs/Workflows/HistoryAndDivisionWorkflowSpecs.cs#L220) failed before the outage assertions. Three more runs on the sidebar revision alone passed 304/304 each (`ctx_5a58fa4ef4a4`). This rules out the 23 additional cases as a necessary trigger. The cause remains open. See Windows `%TEMP%\orchideskit-m202a-prod-control-066e1e8b647244b5bd42300eaa73a419` and `%TEMP%\orchideskit-m202a-baseline-cbad920d33da491db98118f4bae91578`. Removed the clean disposable Windows checkout and retained its branch.

**Approved setup fix.** The two [synchronous saves](../../src/Orchideskit/OrchidStore.EventPhotos.cs#L7) dispose the command, transaction and unpooled connection before returning. [Waiting for History](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.cs#L435) still allows [background thumbnail reads](../../src/Orchideskit/MainWindow.Sidebar.cs#L87). The [pre-selection setup](../../tests/Orchideskit.Tests/Specs/Workflows/HistoryAndDivisionWorkflowSpecs.cs#L237) retries only the initial rename on Windows sharing violation `0x80070020`, within the existing five-second budget. The outage, reload assertions and synchronous interruptions after commit are unchanged.

**Final storage verification.** Independent review cleared the storage changes and the approved test setup (`ctx_789a98be937a`, `ctx_ebfab39a4977`). On `35cfd3e` the production files were unchanged from the first Linux run. The six test files had SHA-256 `b59425fc65ef356e8958788f14079e1c4352d97cbf2ce1ca89a6c334c075363c` for their list of SHA-256 sums in C path order.

| Platform | Result |
| --- | --- |
| Linux Debug | Full verification passed, including build, security, 49 Python and 1,300 .NET tests with no skips. Line coverage was 93.8% overall, 100% Orchid and 95.3% OrchidStore. See `artifacts/m202a/storage-final-verify.log` (`ctx_eac1a567e10f`). |
| Windows 11 Pro Release | All 33 files matched patch `338a8128c5541339dc23d79ec4a86b29c0516700a789ade9529f593cfd8554e5`. Build had zero warnings or errors. All 327 focused tests passed, including the 23 event photo cases. The outage test also passed separately. See `%TEMP%\orchideskit-m202a-windows-ctx_9fd3da808bf5\report.txt`. |

Removed the clean Windows verification checkout and kept its branch. Fresh verification workers confirmed YOLO. Reopened Linux Specs lacked the launch flag and the coordinator ran with managed permissions. No host settings changed.

**Editor and History.** The collector approved the sketch in `artifacts/m202a/flow.html`. The [workflow review](#m2-02a-editor-and-history-review) supersedes the twelve proposed cases in `artifacts/m202a/workflow-proposal/`. The original Linux captures are in `artifacts/m202a/before/`.

### M2-01c sidebar review

**Specification.** The previous 1,259-test Green at `b0a4732` matched `6ef9d0b` and SDK 10.0.405. The [workflow](../../tests/Orchideskit.Tests/Specs/Workflows/SidebarThumbnailSpecs.cs), [reads](../../tests/Orchideskit.Tests/Specs/Workflows/SidebarThumbnailReadSpecs.cs), [layout](../../tests/Orchideskit.Tests/Specs/Workflows/SidebarThumbnailLayoutSpecs.cs) and [checkbox](../../tests/Orchideskit.Tests/Specs/Workflows/SidebarThumbnailChoiceSpecs.cs) specs add 18 cases. The two existing contrast cases now check the square at 22 DIPs and the name 8 DIPs beyond it.

**Red.** The first build failed S1244. Two runs then crashed in Avalonia glyph finalization after repeated renderer unloads. The new pixel cases now share one isolated Skia renderer and retain a fresh window and data directory per case. After correcting CA1711 and S2699, all 20 cases failed twice on the missing 32 DIP slot. Three existing photo checks passed in the second run. No skips. Under `artifacts/m201c/`, see `focused-red-bd312b59/`. The ten test files had SHA-256 `bd312b59f819a17a0f25dbea89107fde41025be645bcad022ff7a66403318e20` for their list of SHA-256 sums in C path order.

**Layout investigation.** Independent review and the compiler identified two unavailable visibility events (CS1061). The [window](../../src/Orchideskit/MainWindow.Sidebar.cs) now listens for visibility changes on both lists and their ancestors. Independent production review cleared the change. Linux passed 193 of 196 focused cases and Windows 178 of 181. At 720 × 600 with 125% text, the headless renderer measured a 315 DIP row inside a 274 DIP viewport. Full Linux verification passed 1,273 of 1,277 with the same three layout failures and a fourth in [Add](../../tests/Orchideskit.Tests/CollectionWindowTests.cs#L1293). In the running Linux app at the same window size and 20 DIP control fonts, the new row occupied 90 DIPs of a 282 DIP list. See `linux-verify.log` and `add/report.txt`.

**Linux desktop.** The local comparison at `artifacts/m201c/index.html` includes 32 captures with fictional plants under Xvfb at 1×. Both themes, 720 × 600, 1280 × 800 and a 240 DIP sidebar matched option B. A long word can break midword in a narrow checkbox row. At 125% application text and 240 DIPs, keyboard navigation reached #124, #123 and the wrapped #122. Filtering to two Vanda Blue Cascade plants, Space checked each independently. Cancel returned focus to **Select orchids**. Clicking a photo selected its row and double-clicking focused its heading. Changing the main photo, cancelling removal, confirming fallback, reopening an archived profile and restarting with matching pixels passed. See `interactions/report.txt` and `add/report.txt`.

**Resource observations.** On Linux, startup opened only the ten visible originals among 240 small photos. After 25 rapid Down and Up pairs and one Down, the heading and both pictures matched #239. Peak process RSS was 321,864 KiB. Disk use rose 61,576 bytes including generated profile previews. See `performance/report.txt`. On Windows 11 a private desktop host checked focus and selection at 240 DIPs in both themes with 125% app text. With 207 plants and 209 small pictures, restart took 1,426 ms. Fifty programmatic selections and scrolls took 1,497 ms after restart, with a working set of 230,887,424 bytes including the host. See `%TEMP%\m201c-followup-evidence\report.txt`. These samples used repeated images. Sustained large-camera workloads, physical Windows input, Windows visual review, spoken feedback and OS text scaling remain unverified.

**Final verification.** The collector approved Skia text measurement for the three affected 720 × 600 cases and the existing Add feedback test. Assertions, fonts, data and dimensions stayed the same. All 21 focused cases passed. Independent review cleared the integrated change. On `6ef9d0b` the 13 production and 11 test files had SHA-256 sums of their respective lists `6a0741098a18d6433619c6171e29705ceb8022a44a523091a82086e8031dd21e` and `42a4ad48136b220b19d96cbf831730a83b8c0b6499b73ff9bf6797e70934a04a` in C path order. Windows verified all 24 files against patch `e7eca0c6e534d84d642bd248fe0680e2574737aea72df31ab853fa65d44bd8bd`.

| Platform | Checks | Result |
| --- | --- | --- |
| Linux Debug | Locked restore, whitespace, health, format, build, 49 Python tests, 1,277 .NET tests, coverage and security | All passed, no skips. Line coverage 93.8% overall, 100% Orchid, 95.3% OrchidStore. See `artifacts/m201c/green.log`. |
| Windows 11 Release | Locked restore, build and 182 focused tests | Zero warnings, errors, failures or skips. See `%TEMP%\m201c-skia-windows-evidence\report.txt`. |

**Orca** `run_4718fce3bcb6` on Linux main. Final Specs `ctx_4b2dcdacbc56`, implementation `ctx_7f53b0e51d59`, review `ctx_ab2b55d70ffe`, Linux verification `ctx_e9e99626bf6e`, desktop `ctx_aae9187ab043`, `ctx_8e81f1645f6b`, `ctx_0cf8e90f78ed`, `ctx_261c11ed4f4d`, Windows `ctx_7f9d748db2f0`, `ctx_64fa0d863ff2`, `ctx_ee900021f37a`. Fresh workers confirmed YOLO. Reopened Linux workers lacked fresh confirmation and the coordinator ran with managed permissions. No settings changed. Removed the clean Windows child `m201c-sidebar-check` and kept its branch.

### M2-01b viewer review

**Scope and Red.** [D160](#d160-profile-viewer) brings the scene 3 controls and dark full screen forward for profile pictures. `170bb07` matched the [1,231-test Green](#m2-01b-profile-diary-review) and SDK 10.0.405. After correcting a duplicate name and analyzer errors in the new driver, all 21 cases in [ProfileViewerSpecs](../../tests/Orchideskit.Tests/Specs/Workflows/ProfileViewerSpecs.cs) and [ProfileViewerOriginalSpecs](../../tests/Orchideskit.Tests/Specs/Workflows/ProfileViewerOriginalSpecs.cs) failed on missing viewer controls or full-screen state. No skips. The seven new files had SHA-256 `35685534d64db8901fb3a71fe381ea03f29b31add4d565ea05d08a22eda0140c` for their list of SHA-256 sums in C path order.

**Corrections.** The first implementation passed all 21 new cases and 27 of 31 diary cases. The compact toolbar brought the wider run to 219 of 222 with three date visibility failures. In the 420 × 461 headless viewport, the controls needed 420 DIPs across with only 412 available. Reducing the gaps and padding kept the date in view. Independent review identified two more problems. Both gallery Escape paths and the rotated WebP in [ProfileViewerRegressionSpecs](../../tests/Orchideskit.Tests/Specs/Workflows/ProfileViewerRegressionSpecs.cs) failed before correction. Escape now acts on the visible layer. Original rendering preserves translucent pixels during camera rotation. JPEG previews still use white. All 24 viewer and 31 diary cases passed together, none skipped. Independent review cleared both findings.

**Native corrections.** Private Mutter 51.2 with Xwayland showed a light full screen and lost navigation after Escape. The [transition tests](../../tests/Orchideskit.Tests/Specs/Workflows/ProfileViewerTransitionSpecs.cs) passed the ordinary color cycle and reproduced the hidden orchid list on a synchronous reversal. After a CA1508 build failure, the [window](../../src/Orchideskit/MainWindow.Album.cs) now prepares the viewer before requesting full screen and distinguishes repeated state notifications from exits. Reapplying client dimensions before the native frame returned shrank the window by 39 pixels twice, from 1308 × 868 to 1308 × 790. The window manager now restores the frame. Headless windows lack these decorations. On the same native replay the window stayed 1308 × 868 at (146, 88) before and after both cycles. Maximized bounds also held at 1600 × 1000. Independent technical review cleared the final change.

**Linux desktop.** The [approved controls](../design/README.md#m2-photo-diary) matched the running diary at 1280 × 800 and 720 × 600. UI review confirmed photo #2, its visible date, caption, gallery focus, the original at 175%, dark full screen and focus on **Full screen** after returning to the light diary. Cancelling removal restored focus to **Remove photo**. Local screenshots and the two-cycle replay are in `artifacts/m201b-viewer/index.html` and `artifacts/m201b-viewer/replay-cycles-fixed.sh`.

**Mixed input.** After a drag, **0** left the original at 175%. Both [mixed input cases](../../tests/Orchideskit.Tests/Specs/Workflows/ProfileViewerMixedInputSpecs.cs) failed on pan or fit. The [picture area](../../src/Orchideskit/ProfileAlbum.Viewer.cs) now takes focus on drag without adding a Tab stop. All four mixed input and transition cases passed together. In private Mutter, dragging then pressing **0** restored Fit. Full screen retained the same original, and cancelling removal kept the same photo and returned focus to **Remove photo**. An Xlib probe showed the Mutter automation sent Right without Shift. In Xvfb, Shift+Right panned the same original at 175%. See `native/mixed-report.txt` under the same evidence directory.

**Verification.** On `170bb07` the 22 source and test files including new files have SHA-256 `ec7d9e9863021a3cebf62dbab09b5a14e8255c2ecaa2a603915460f5a15f05b6` by the same method. The Windows patch from the shared `9b90de6` has SHA-256 `8044c15c6fb088ad0d69cccc458a04ecd855069181c359db7f8c53f85d6b54f1`.

**Linux Green.** Locked restore, whitespace, health, formatting, Debug build and security passed. All 49 Python and 1,259 .NET tests passed, including 28 viewer and 31 diary cases. No .NET skips. Line coverage was 93.6% overall, 100% for Orchid and 95.2% for OrchidStore. See `artifacts/m201b-viewer/verify.log`.

**Windows 11.** All 41 target files matched the patch manifest. Locked restore, Release build and all 229 focused tests across 15 groups passed. A temporary STA host on a private desktop exercised drag followed by Shift+Right and 0, selection, actions, dark full screen, cancellation, restart and maximized restoration twice. Two full-screen cycles preserved the 720 × 600 client and 736 × 639 native rectangles. The previous run also covered layered Escape and return to preview. The exact patch was reversed on the disposable child. See `%TEMP%\m201b-viewer-check-evidence\mixed-report.txt` and `geometry-report.txt` on Windows.

**Remaining checks.** The collector approved reusing this layout for M2-04a. Windows checks used programmatic input. Windows visual comparison, hardware input and a full 1280 × 800 walkthrough remain open. Neither platform covered spoken screen reader output, OS text scaling or keyboard zoom immediately after dragging. Retain the [earlier gaps](#m2-01b-profile-diary-review).

**Orca.** Run `run_4d6df9914f86` continued on Linux main `wt2:local:9476f807-36da-44a9-8bcd-7999b88d43ea`. Dispatch IDs below omit `ctx_`. Linux Specs `157d56c2d362`, `68583c389d62`, `f72ed8f9b6b5`, `ff12500d0a75`, `a4d3f6ac2c0a`, `ddd21822d4bd`, `52beb3d32868`. Architecture `cdff55da4fb3`. Design `ef175071150a`, `32f5429a8f82`, `6e2b9f6cfbab`. Implementation `6fe668154498`, `297b357cf6c4`, `1108b3370377`, `dc02e39c2ab6`, `ced4632c5fa6`, `66731ff78aa0`, `a2f3502585ec`, `038334ffae91`. Focused checks `dec5d5ad571c`, `ebbe306067f1`, `de35477a05e8`, `62f7477e0fbc`, `e089ab3ed34a`, `3ae52e678e1a`, `5280520a968a`, `6aefc2e5f52c`, `64ff69307511`, `9fc3ab519c42`. Pi `abfc77c3df97`, `caa65206529f`, `e4532d859de4`, `8d782ae4e9b9`, `c1d4c5802aaa`, `de863e6885f1`. Desktop `831111ebafc1`, `3596220edbb8`, `a84375ef04e2`, `7cf333eb5a21`, `86b01182a0c8`. Linux verification `1e7f44726a39`. Windows `145727d50166`, `6224d3b82ba1`, `44df2dc72963`, `88e5a4ba052e`, `5356786af243`, `485198fa978b` on `m201b-viewer-check` (`wt2:local:ecd033ac-71e2-4489-bc21-ca1f398b0088`). Fresh Linux launches and the Windows terminal confirmed YOLO. Reopened Linux sessions lacked fresh confirmation. No settings changed. Verification terminals released. Initial Windows checkout removal was blocked by the Roslyn directory being in use. No forced cleanup.

### M2-01b profile diary review

**Baseline and Red.** Linux `9b90de6` matched the [1,200-test baseline](#m2-01b-album-layout-review) at `b23cb5e` with SDK 10.0.405. The first 12 changed and new test files had SHA-256 `59f32a39e5d22b183515fca1c9ce95fabccfe61f722b7b39b2e5dffe44e3a4ce` for their `sha256sum` list in C path order. Of 168 cases, 37 passed and 131 failed with no skips. All 17 [ProfileDiarySpecs](../../tests/Orchideskit.Tests/Specs/Workflows/ProfileDiarySpecs.cs) failed. Across the run, 116 cases needed a selectable dated list, ten needed diary buttons and five needed the position. The updated driver selects each ID and checks its commands, image and main status. [ProfileAlbumPreviewSpecs](../../tests/Orchideskit.Tests/Specs/Workflows/ProfileAlbumPreviewSpecs.cs) checks the same squares and pixels in the grid.

**Desktop corrections.** After fixing S3358, 161 of 168 passed. Seven keyboard backup cases lost initial focus after **Back to profile** moved under the menu. A first fix passed all 180 cases including 12 menu checks. Linux X11 still reported movement as the popup appeared under a stationary pointer. The narrow viewer also clipped the selected date and four glyphs were off center. All 14 new [regression cases](../../tests/Orchideskit.Tests/Specs/Workflows/ProfileDiaryRegressionSpecs.cs) failed as expected, eight on centering, four on visibility and two on menu focus. The menu now compares screen positions before transferring focus. The diary centers the icons locally. After fixing S1541, 190 of 194 passed. Measuring the tallest dated row and revealing the selection on resize fixed the four remaining cases. Independent technical review found no outstanding material issue.

**Verified changes.** On `9b90de6` the 25 source and test files including new files have SHA-256 `f4be8f3206966d2fa3c987055cc56d9f67b36374d147d2e221120f37694f81cb` by the same method. The Windows patch has SHA-256 `4276695e1e1cb338d85cf5e85e24d0cb7ed65ec8d577d4d0768df6fba6caabb7`. All 194 focused cases passed on both hosts with zero skips.

**Linux Green.** Full verification passed locked restore, whitespace, code health, formatting, Debug build and security. All 49 Python and 1,231 .NET tests passed with zero .NET skips. Line coverage was 93.5% overall, 100% Orchid and 95.2% OrchidStore. See `artifacts/m201b-diary/verify.log`.

**Windows 11 Pro build 26300.** The first Release run passed 178 of 180. Two file comparisons raced preview reads that held `collection.db` open. The driver now waits for the preview before taking snapshots and retains every file and hash check. The final patch matched all 25 files. Release built with zero warnings and errors. Private desktop checks passed at 720×600 light and 1280×781 dark. They covered viewer and grid, keyboard navigation, selection on resize, main choice, cancel, replacement, reopening, removal, fallback, **More** focus and startup persistence. Input was programmatic. Physical pointer handoff, Windows visual contrast, OS scaling and exact 1280×800 remain open.

**Linux desktop.** CachyOS under private Xvfb at 1280×800 and 720×600, light and dark, plus 150% Avalonia display scaling. The UI review confirmed the selected date, centered icons and distinct grid selection and focus. Photo #2 survived wide → narrow → wide. Cancel returned to **Remove photo**. Enter needed explicit dialog focus without a window manager. Confirming removal selected the next main picture and restart kept it. After **Back to profile**, the tester opened **More** by keyboard with the pointer over **Recover**. **Back up** kept focus until the pointer moved. Hover, Up and Escape then worked. Local captures and the walkthrough are in `artifacts/m201b-diary/final/index.html`. Offline Chromium with JavaScript disabled passed all 15 screen choices by keyboard and pointer and opened all 14 image links.

**Replacement and restart.** The isolated dark portal lacked a file chooser. Retried under private Xvfb with GTK. Picker Escape and confirmation Cancel kept photo #2 and returned focus to **Replace photo**. A confirmed retry kept the ID, caption, date and main choice. Reopening the diary showed the new image. **Open** required a pointer click. In an empty collection blank Enter saved nothing, then two identical names survived restart as #2 and #1 at 720×600. See `artifacts/m201b-diary/extra/report.txt`. A full keyboard-only Linux run, spoken output, OS text scaling and an actual mid-replacement completion for the same ID remain unverified.

**Orca** `run_4d6df9914f86` · Main Linux checkout `9b90de6`. Specs `ctx_3561a9b8b405`, `ctx_88161c7009e3`, `ctx_84dd1163ca37`. Architect `ctx_087d451baf90`. UI `ctx_8ce7f5776619`, `ctx_ba919b892831`, `ctx_9053ef639af5`. Red `ctx_d458324fd5bf`, `ctx_38b3085e2990`. Implementation `ctx_5d295f47e958`, `ctx_130aae55f7ea`, `ctx_5ad3e54d6cd0`, `ctx_8fa7bdd58e5b`, `ctx_669447e28985`, `ctx_a6ac89568771`. Iterations `ctx_b57f1a9c4c9b`, `ctx_72aac03dce41`, `ctx_1670c0b86f1a`, `ctx_c662222690b2`, `ctx_b09131b9568f`, `ctx_69026153c3fd`. Pi `ctx_6be17abf5e28`, `ctx_a0490abae74f`, `ctx_9035bb589ace`. Linux verification `ctx_a7647507b74f`, `ctx_cfb83004f872`. Linux desktop `ctx_b632d319998e`, `ctx_ecd7d1a5cad6`, `ctx_c0275eb397fb`. Windows `ctx_1ed1925cbd6d`, `ctx_34eceebf2733`, `ctx_0170f356bb8e`, `ctx_83d972746f2a`. Fresh Codex launches confirmed YOLO. Reopened Linux sessions matched the requested models and effort but lacked fresh permission evidence.

### M2-01b album layout review

**Walkthrough feedback.** The collector could not switch screens in the local capture viewer. Replaced fragment links with a keyboard and pointer selector and **Show all** in `artifacts/m201b-4d6df991/native/index.html`. With JavaScript disabled, all 15 choices worked by pointer and keyboard without changing the URL. All 14 image links opened. The pictures are static. Use the tracked [diary sketch](../design/sketches/m2-photo-diary.html) to try the controls.

The collector found **View photos** opened an inventory. The [profile sketch](../design/sketches/m2-profile.html) shows a grid. The [diary sketch](../design/sketches/m2-photo-diary.html) opens a viewer with a dated list. D155 covers profile photo changes. The implementation at `b91aad8` kept the management rows and the plan put browsing in M2-04.

**Action placement.** The collector found the buttons detached from the pictures in the rows and the bold action links inconsistent with the viewer in both modes. Keep one set of actions for the selected picture. Reuse the viewing toolbar’s label weight, icons, spacing and focus treatment. The collector asked for the same consistency across the app, including date pickers and scrolling. The [desktop guide](../design/README.md#one-interaction-for-the-same-task) and [UI review checklist](../../.agents/skills/orchideskit-ui/SKILL.md#verify-and-report) carry that decision across stories.

**One gallery.** The collector identified scene 3 of the [diary sketch](../design/sketches/m2-photo-diary.html) and its full-screen view as the reference. The approved sketch supersedes the earlier local comparison and the gallery in the profile sketch. Open the diary, switch albums, select another photo and press F. In the sketch, actions explain their effect without changing records. Only profile pictures offer the main choice. Under D159 the collector approved selecting each picture and [checking the shared commands](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.ProfileDiary.cs) for every ID.

**Sketch verification.** Offline Chromium passed 115 of 115 checks at both window sizes, including album switching, 192 DIP grid squares, action labels and icons, full screen, keyboard return and the static main star. The approved local copy and tracked sketch matched. Captures are in `artifacts/m201b-4d6df991/diary-review/`.

**D156 · Tier 2.** Linux `8bdd57c` matched the verified code and tests at `b91aad8` with SDK 10.0.405. All six [album preview cases](../../tests/Orchideskit.Tests/Specs/Workflows/ProfileAlbumPreviewSpecs.cs) failed as expected, two on 96 DIP squares and four on 80-pixel short edges. None skipped. The [grid square](../../src/Orchideskit/ProfilePhotoRow.axaml.cs#L37) retains 192 DIPs. The [thumbnail limit](../../src/Orchideskit/OrchidStore.PhotoPreviews.cs#L71) is 384 pixels on the long edge. A small source or a picture wider or taller than 2:1 can still need enlargement. No stored pictures change.

**Verification.** SHA-256 `742814994481ab8660787ec104719c00d621fa3fc0530648d10544449317c14b` covers the `sha256sum` list in C path order of the two source files, the specs and their [driver](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.ProfileAlbumPreview.cs). Linux full verification passed locked restore, whitespace, 49 Python tests, code health, formatting, Debug build and security. All 1,200 .NET tests passed with no skips. Line coverage was 93.1% overall, 100% Orchid and 95.2% OrchidStore.

**Native Linux.** Private Xvfb at 1280×800 and 720×600 showed 192 DIP squares in light and dark. Keyboard and pointer opened the album. Changing main updated the profile. After explicit dialog focus, Enter on Cancel kept all three pictures and returned focus to Remove photo. At 150% app text the last action on the first picture needs scrolling at 720×600. Tab revealed it fully. OS scaling was untested. Captures are in `artifacts/m201b-4d6df991/preview-native/`. Windows was not rerun for this layout change.

**Orca** `run_4d6df9914f86` · Specs `ctx_41715ff68010`, `ctx_17ef8f11e5bf`, UI `ctx_bde89973af49`, Red `ctx_d60ff5c4e649`, implementation `ctx_1f8823d11bc5`, Linux verification `ctx_7f3dae850d32`, desktop `ctx_26ca520e7fb9`, `ctx_29524efa2e33`. The reopened Specs and desktop sessions matched model and effort but lacked fresh YOLO confirmation. Diary review and toolbar advice used `ctx_12c065991486`, `ctx_b3a9d9709f4e` and `ctx_524b3488e9ca`.

### M2-01b implementation review

**Resumed on Linux at `2f5ff86` · SDK 10.0.405.** The full baseline passed all 1,139 earlier tests. The 30 committed MainPhoto cases still stopped at **View photos**. No skips. Adapted the existing profile workflows to open the album and return, retaining checks for dates, captions, identity, keyboard and pointer access, focus, pending reads and Close.

Added [20 safeguards](../../tests/Orchideskit.Tests/Specs/Workflows/MainPhotoSafeguardSpecs.cs) and [one rollback case](../../tests/Orchideskit.Tests/Specs/Workflows/MainPhotoInterruptionSpecs.cs#L99). They cover empty active and archived profiles, missing, changed and hard-linked originals, unrelated damage, cleanup warnings and retry, changes to old files and ownership, and changed bytes under a fresh key after interruption.

**Focused Red.** The combined MainPhoto and ProfilePhoto filters ran 100 cases. Of the 86 failures, 84 reached the missing **View photos** action and two reached the absent accessible sprout. All 51 MainPhoto cases failed. Of the 49 ProfilePhoto cases, 14 passed and 35 failed at the new navigation step. None skipped. The later assertions still needed to run. The SHA-256 of the `sha256sum` list for the 12 changed and new test files in C path order was `c921a6eb8a3c7be71a58402bf7543413ae189353636377cc484a56aa64999558`.

**Implementation.** [The profile](../../src/Orchideskit/ProfileIdentity.cs) places the main picture beside the name. [The album](../../src/Orchideskit/MainWindow.Album.cs) opens in the same pane. [Loading](../../src/Orchideskit/MainWindow.Photos.cs) checks the selected request and picture before displaying a result. [Photo changes](../../src/Orchideskit/OrchidStore.ProfilePhotos.cs) check the owner, album, ID and file key under the writer reservation. Removal and successor selection commit together. [Reconciliation](../../src/Orchideskit/OrchidStore.PictureChanges.cs) checks the collection state, file ownership and digests before deleting superseded copies. An uncertain file stays in place. A later collection change can prevent automatic cleanup.

**Review corrections.** The first build stopped at S3776 in [ProfileFacts](../../src/Orchideskit/ProfileFacts.axaml.cs). Simplified the row mapping. Linux then passed 105 of 107 focused tests. Linux and Windows both failed the two replacement restart cases. The collector approved correcting the [crop assertion](../../tests/Orchideskit.Tests/Specs/Workflows/MainPhotoInterruptionSpecs.cs#L156). The SQLite scalar for a cleared field is `DBNull`. C# `null` would indicate a missing row. Require exactly one row with all four crop fields SQL NULL and check zero rotation separately.

UI review found that removal could proceed without a visible picture. All [four new cases](../../tests/Orchideskit.Tests/Specs/Workflows/MainPhotoRemovalPreviewSpecs.cs) failed, two on an enabled Remove action and two on missing guidance. [The confirmation](../../src/Orchideskit/PhotoChangeWindow.axaml.cs#L62) keeps Cancel focused and waits for the selected preview. On failure it explains how to cancel and reload. All four passed in the full run. Of 1,194 tests, 1,181 passed and 13 failed with no skips. Alongside the two restart cases, 11 backup and recovery cases tried to scroll the album. [Return to the profile](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.PortableBackup.cs#L28) before checking the reading position. Replaced five concatenated SQL expressions flagged by Semgrep with complete statements using the same parameters.

**Final verification.** The 34 source and test files on `2f5ff86` have SHA-256 `e2f2cc49e5f804c75191f515022e1636e94246a2dc5904e1c29fe6506ad7bbf6` for the `sha256sum` list in C path order, including new files. The transferred patch has SHA-256 `287002425ec11d158030b346634146cf60f7868a9da1aea28813e59201f40fd3`.

Linux full verification passed locked restore, whitespace, 49 Python tests, code health, formatting, Debug build and security. All 1,194 .NET tests passed with no skips. Line coverage was 93.1% overall, 100% Orchid and 95.2% OrchidStore. Windows 11 Pro build 26300 matched all 34 files. Release built with zero warnings and errors. All 145 selected photo, profile width, backup and recovery workflows passed with no skips. Independent technical and UI reviews found no outstanding material issue.

**Native Linux.** On CachyOS under private Xvfb, the light walkthrough at 1264×752 and 720×600 covered main choice, removal and cancellation, next picture and wrap, replacement, restart and the empty sprout. At 1280×800 and 720×600, dark and enlarged text checks covered the profile and album. Keyboard checks reached removal, returned to the opener and cancelled replacement. With a missing preview, Remove stayed disabled until the picture was reloaded. At 720×600 with 150% app text, keeping **View photos** focused on return scrolled the heading out of view. The harness explicitly focused dialogs without a window manager. Local captures and the walkthrough are in `artifacts/m201b-4d6df991/native/index.html`.

**Native Windows.** Four programmatic private desktop scenarios passed with the same UI before the final SQL and test corrections. Light and dark at 720×600 and 1280×781 covered import, selection, removal preview, Cancel and return focus, confirmed removal, replacement, reopening and empty fallback.

**Gaps.** Keep [earlier desktop gaps](#m2-01a-native-file-selection) and [D148](#m2-00c-implementation-review). Physical input, screen reader speech, OS scaling, Windows visual comparison and exact 1280×800 remain open. The tests exercise deferred preview publication and verify replacement pixels after saving. They do not force a same-ID UI completion to arrive mid-replacement.

**Orca** `run_4d6df9914f86` continued on Linux main. Specs `344d7df9f4a8`, `3845deb5832e`, `b58bd15e44eb`, `d240704f2512`, `5d70d3c05520`. Baseline and focused checks `22c9b1a3a3cc`, `48eddc3df24b`, `28e2b9b852a9`, `9ed530c367d2`, `bf644e64a0cf`. Implementation `546d972fb8d1`, `fab8072cddef`, `2e264f116055`, `3e85b6d69d38`. Linux verification `82fb14a1dbd6`, `541a470aab01`, desktop `7620bf961539`, `f490f7b1acd4`, UI review `0bcb313b0115`, `e1a8868b3c73`, Pi `15813f6c88f9`, `ceee77e253b1`, `45847cb9efce`. Windows `d52746867631`, `be49618fb645`, `59bc242f1b1e`. Dispatch IDs omit the `ctx_` prefix. Fresh Codex launches matched the requested models, effort and YOLO. Reopened Linux sessions lacked fresh YOLO confirmation.

The Windows worker reversed the verified patch and confirmed the disposable checkout was clean at `2f5ff86`. Documentation checks `ctx_8396784fcc0c` verified 18 links, four line targets, the story brief and all 14 walkthrough screens in Chromium.

**Integration.** Git worker `ctx_ae944fb02bda` matched all 37 reviewed files before committing `b91aad8`. Staged Gitleaks passed. Windows diagnosis `ctx_be182738ae8b` found an idle MSBuild node using the temporary SDK. After it exited, Orca removed the clean `m201b-profile-a` worktree. Its branch remains. No manual cleanup is needed for this check.

### M2-01b spec review

**D155 · Approved · Tier 3.** The [accepted sketch](../design/sketches/m2-profile.html) puts **View photos** below the existing three profile actions. The separate album follows D154 and keeps a large album from pushing Notes and History down the profile.

**Approved decisions**

- With photos, open the album in the profile pane and return with **Back to profile**. Keep the sprout and **Add photos** when empty. Update the [album steps](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.ProfilePhotos.cs#L238) and [late preview steps](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.ProfilePhotoReview.cs#L111) to enter the album. Preserve the existing checks for dates, captions, identity, keyboard access, focus, pending reads and Close.
- Apply [D155](#d155-profile-photo-changes) to missing, changed or unsafe originals and incomplete cleanup. A later edit can invalidate the saved collection fingerprint. Recheck ownership before cleanup and preserve anything uncertain. Add failure cases for these decisions and the empty profile before implementation.

| New workflows | Checks |
| --- | --- |
| [14 profile cases](../../tests/Orchideskit.Tests/Specs/Workflows/MainPhotoWorkflowSpecs.cs) | First accepted picture, same-name plants, late images, both sizes and themes, reading position, cancellation, fallback, tied and unknown dates, duplicates, earlier backups and offline archive recovery. |
| [11 changes](../../tests/Orchideskit.Tests/Specs/Workflows/MainPhotoChangeSpecs.cs) | Replace main and other pictures with prepared edits, duplicate warning, changed source, rollback, retry and stale commands after changes to owner, album or file key. |
| [5 interruptions](../../tests/Orchideskit.Tests/Specs/Workflows/MainPhotoInterruptionSpecs.cs) | Reload a blocked preview after save. [Hold a SQLite reader](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.MainPhotoChanges.cs#L160) to capture the app files and reopen on each side of commit for replacement and removal. |

**Linux Red · `99fae28` · SDK 10.0.405.** The source and test diff from `441773b` matched the [D154 baseline](#m2-01a-native-add-photos-review) with 1,139 .NET and 49 Python passing. SHA-256 of the `sha256sum` list for the two new `Harness/CollectionAppDriver.MainPhoto*.cs` files then the three `Specs/Workflows/MainPhoto*.cs` files from the repository root under `tests/Orchideskit.Tests/` was `d8d8b1c097487b8cd292b6a5c9034a81f0683d2a05b0e74273ae450ba3ffa265`. Production and existing tests are unchanged.

The first build stopped on CS0618 and S1244. After correcting bitmap encoding and exact square comparison, five cases reached the missing action and 25 failed during setup. Avalonia reused the Skia renderer with a headless typeface. [Isolate the five pixel checks](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.MainPhoto.cs#L13) in collectible load contexts. Both subsequent scratch builds passed. The combined `Specs.Workflows.MainPhoto` and `Specs.Workflows.ProfilePhoto` filters passed all 49 existing cases and failed all 30 new ones. The isolated MainPhoto run passed 0 and failed 30. Both skipped 0. Every new case stopped at [View photos](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.MainPhoto.cs#L71). Later assertions remain unexercised. Green, coverage, full verification, independent review and both native desktops are pending.

**Orca** `run_4d6df9914f86` on Linux main used Specs `ctx_24267e8434da`, `ctx_fb00256656c9`, `ctx_7a1dfd3fb3a0`, `ctx_5594c8d44466`, Architect `ctx_ba0ec4466426`, UI/UX `ctx_07585bea156e` and focused checks `ctx_e7bb636efc01`, `ctx_23426272b365`, `ctx_e92944211648`. Models and efforts matched. Fresh launches confirmed YOLO. The four reopened terminals lacked fresh YOLO confirmation. All workers closed. No child checkout. Local logs are in `artifacts/m201b-4d6df991/`.

### M2-01a native Add photos review

**D154 · Tier 2.** [Add photos](../../src/Orchideskit/ProfilePhotoWindow.axaml.cs#L64) fits the owner and work area. Each [review row](../../src/Orchideskit/PhotoDraftRow.axaml.cs#L62) keeps its fields beside a 282-DIP square at regular width or 252 at narrow width. Narrow rows stack the fields. Smaller dialogs reserve room for the date and Calendar. The [review image](../../src/Orchideskit/OrchidStore.Photos.cs#L108) keeps its proportions with a 424-pixel long edge at most. [Saved thumbnails](../../src/Orchideskit/OrchidStore.PhotoPreviews.cs#L70) still use 160. No storage, dependency or lifecycle changes.

**Verification.** Based on `441773b`, patch SHA-256 `a123111d5918bbe11dc410d0d66791a6f8bd55cf384e6b70324cd85f50a87446` covers eight source and three test files. Linux baseline passed 1,133 .NET and 49 Python. All six [layout cases](../../tests/Orchideskit.Tests/Specs/Workflows/ProfilePhotoLayoutSpecs.cs) failed as expected, four on the old 80-DIP frame and two on the 160-pixel bitmap. The first combined run passed 43/49. A synthetic click left no orchid selected in the six new Skia cases. Their [driver](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.ProfilePhotoLayout.cs) opens by keyboard and verifies the orchid before review. Existing pointer cases and all layout assertions stayed intact. The combined 49 and isolated six passed. Linux full verification passed 1,139 .NET and 49 Python with zero failures or skips. Line coverage was 92.9% overall, 100% Orchid and 95.0% OrchidStore. Debug build, health, formatting and security passed.

**Linux desktop.** The GTK picker on private Xvfb opened ten fictional pictures. At 1280×800 the dialog grew from 760×540 to 928×760 and showed two complete rows. At 720×600 it changed from 720×540 to 704×568. Scrolling kept Add and Cancel visible. A future date returned focus to the field and preserved the caption. Saving, reopening, cancellation and focus return passed. UI/UX review found no issues against D154. Local captures are in `artifacts/m201a-30c1b64f/d154/`. The baseline picker returned the same files in reverse order. AT-SPI activation produced X errors.

A second Linux host opened the production review in dark with 1.5× app text. At both sizes Tab moved visibly from Date to Calendar to Caption. Actions stayed fixed while scrolling. Resizing from 928×760 to 704×568 and back reflowed the rows. Escape closed both reviews. This check supplied the paths directly.

**Windows 11 build 26300.** After a second patch delivery, all 11 hashes matched. Release built with zero warnings and errors and all 49 photo tests passed. Eight private desktop scenarios passed with one and ten photos, light and dark, at 720×600 and 1280×781. Programmatic checks covered decoded previews, resizing, scrolling, fixed actions, cancel and saved dates and captions. The host entered the review directly. Windows visual contrast, exact 1280×800, physical input, speech and OS scaling remain open. Retain the [earlier desktop gaps](#m2-01a-native-file-selection).

**Orca** `run_30c1b64f20fd` used Specs `ctx_6231f3c0f8eb` and `ctx_3e16ba389091`, baseline and focused checks `ctx_60d890b257e2`, `ctx_9eccec3d3b1c`, `ctx_977a06c573bc` and `ctx_8cfc77802188`, implementation `ctx_f96c237c58f8`, Linux verification `ctx_813729ceedf5`, desktop `ctx_706141e98dd0` and `ctx_6eeba4fd678b`, Windows `ctx_c3d73427d6b3` and `ctx_9e6cd2705717`, UI/UX `ctx_9e74a7dedd07`. Fresh launches matched model, effort and YOLO. Reopened Linux sessions lacked fresh YOLO confirmation. Reversed the verified patch and removed the clean Windows child after the compiler released the SDK. Kept its branch.

### M2-01a photo layout review

**D154 · Add photos.** In A, triple the sketch square from 94 to 282 DIPs at 1280×800 and from 84 to 252 at 720×600. Keep the filename, date, Calendar and caption beside each picture. Stack the fields at narrow width. Keep the counted Add button and Cancel visible as the rows scroll. Use a sharper review preview than the 160-pixel album thumbnail.

**Saved profile.** Keep the [approved square beside the name and ID](../design/README.md#m2-photo-diary) under D136. Align the name and ID with the top of the main picture. Keep the details and actions directly below the name, in the same position for short and long Notes. The [planning sketch](../design/sketches/m2-photo-diary.html) uses 384 DIPs at regular width and 228 at narrow width. Keep **Add photos** and **View photos** available. The [current album rows](../../src/Orchideskit/ProfilePhotoRow.axaml#L5) precede Notes and History. The main picture is pending in M2-01b.

**Notes · accepted for now.** The collector likes short Notes beside the photo and would prefer long Notes to follow that layout too. Revisit this later. The five-line and three-line independently scrolling areas were hard to read. The current sketch places long Notes below the picture and details, preserves paragraphs and uses the [current shared scrolling](../../src/Orchideskit/MainWindow.axaml.cs#L140) at 1280×800 and 720×600. Keep [keyboard access through the last event](../../tests/Orchideskit.Tests/CollectionWindowTimelineTests.cs#L705).

Open the [offline profile sketch](../design/sketches/m2-profile.html) and switch between **Short notes** and **Long notes**. **A · Full note** shows every paragraph immediately. **B · Expandable note** keeps History closer and adds a Tab stop. **Read full note** brings the heading to the top. **Show less** restores focus and reading position. Both sizes passed 110 Chromium checks in total, including overflow, expansion, return and access to the last event. UI/UX Designer `ctx_fd08de5136ad` recommended A. The resumed Astra session lacked fresh YOLO confirmation.

**Local sketches.** In the Linux checkout, `artifacts/m201a-30c1b64f/compare.html` retains the initial options (100 Chromium checks). The revised `layout-a.html` beside it passed 120 browser checks for one and ten photos, both sizes and short and long Notes. Two complete rows fit at regular size. The sketch simulates the album and later features. UI/UX Designer follow-up `ctx_e3a73148441b` ran on Astra at Extra High without fresh YOLO confirmation.

**Native comparison.** At `89a26a9`, Ctrl+A in the GTK picker selected ten fictional PNGs. One save stored ten distinct pictures for #1. [Edit photo](../../src/Orchideskit/ProfilePhotoWindow.axaml.cs#L162) saved June 2025 and “Summer bloom” without changing the main choice. The Linux screenshots are beside the comparison. Run `run_30c1b64f20fd` used Git `ctx_cca7f4eb7c78`, Linux desktop `ctx_6c26260bdd5f` and UI/UX Designer `ctx_9efbf96a4bd0`. The reopened desktop worker lacked YOLO confirmation. Removed the clean Windows child after the compiler released the SDK and kept its branch.

The collector requested top alignment in both Notes layouts. The revised sketch passed 142 Chromium checks, including matching the top edges of the heading and photo at both window sizes with short and long Notes.

### M2-01a native file selection

At `eba5d56`, both private desktops used the [production file picker](../../src/Orchideskit/MainWindow.Photos.cs#L19) and fictional PNGs. Locked restores and desktop builds passed. Application and .NET test files were unchanged since `d6a9cfe`. Reused the [integrated results](#d151-recovery-regression).

**Linux.** On CachyOS under Xvfb, a private bus without portal services used GTK. In light at 1280×800, orchid #2 saved the picture, 17 May 2024 and “Fictional spring bloom”. The same-name #1 stayed empty. After moving the source and reopening at 720×600, #2 still showed the picture and details. Escape from the picker preserved a nonzero scroll position and returned visible focus to **Add photos**.

A temporary host selected dark and 1.5× app text. Synthetic keyboard and pointer input reached the real picker and review at both sizes. Saving at 720×600 and cancelling review at 1280×800 returned visible focus to **Add photos**. Local screenshots are in `artifacts/m201a-30c1b64f/`.

**Windows 11 build 26300.** The first probe could not locate .NET. After correcting the launcher, UI Automation and targeted dialog messages selected a file. Orchid #1 retained 15 June 2024 and “Fictional bloom” after moving the source and reopening. The source and stored original had identical SHA-256 hashes. Light captures at 96 DPI showed the review thumbnail and focused date field, then the saved picture, metadata and **Add photos** focus outline at 720×600 and 1280×781. Cancelling the picker preserved a scrolled position and returned focus.

**Gaps.** The Linux portal path, Windows dark rendering and exact 1280×800 client area remain open. Neither host tested physical input, OS scaling, speech or network disconnection here. See [earlier desktop evidence](#m2-01a-review-follow-up) for complementary checks.

**Orca** `run_30c1b64f20fd` used Linux `ctx_e2c8c2ec911c` and `ctx_f3db59e2d08d`, Windows `ctx_1f453914df52`, `ctx_bfafc9e207c4` and `ctx_5b3edf2db992`. Both Terra launches matched High and YOLO. The last Windows follow-up reused the terminal without fresh permission evidence.

### M2-01a review follow-up

**D152.** Linux Pi reviewed all 27 files in `6891187..18dc798` and rechecked the fixes at `6db15df` plus the working changes. All four findings cleared. [Picker and thumbnail loading](../../src/Orchideskit/MainWindow.Photos.cs) handle native provider failures and serialize work per window. [The editor](../../src/Orchideskit/PhotoDraftRow.axaml.cs) follows the borrowed preview until dismissal. [Saving](../../src/Orchideskit/OrchidStore.Photos.cs#L236) distinguishes changed lengths from temporary access errors. No new dependencies, test retirements or relaxed assertions.

**Linux.** Baseline 1,122 .NET and 39 Python passed. After correcting CA2201 in the fixture, [six cases](../../tests/Orchideskit.Tests/Specs/Workflows/ProfilePhotoReviewSpecs.cs) gave five expected failures and one passing access retry. All six then passed three times. Review added two cases. Repeated Close passed and a Linux portal exception escaped the dispatcher. After the picker fix all eight and all 43 profile cases passed. The [driver](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.ProfilePhotoReview.cs) traps only the injected exception and holds a real SQLite writer for delayed previews.

**Isolated verification.** The six D152 files were verified separately from D151 at `6db15df` using patch SHA-256 `b6bc9d0a250f8ce7c6ba61b48ba7fa50bcf0cb746d053c797e05f7f77ca93222`. Linux passed 1,130 .NET and 39 Python tests with zero failures or skips. Line coverage was 93.0% overall, 100% Orchid and 94.9% OrchidStore. Release built with zero warnings and errors. Native AOT publish and isolated startup passed. The child lacked Semgrep. Repeating security with the same six hashes and the repository’s Semgrep 1.189.0 passed Gitleaks and seven rules on 165 files with no findings.

**Windows D152.** The same six hashes matched on Windows 11. Release built without warnings and all 43 photo cases passed, including the eight review cases. Native AOT publish and isolated startup passed. The first full run passed 1,130/1,130. The report command included an extra nested coverage file. Two further runs each passed 1,128/1,130 with the [existing journal failure](#d151-recovery-regression) on committed edit and removal, then import and replacement. No tests were skipped. The final coverage report measured 92.9% overall, 100% Orchid and 94.8% OrchidStore. The CI checker rejected the run on the two test failures.

**Desktop.** Linux Xvfb exercised production windows in light and dark at 720×600 and 1280×800. Pointer cancellation and Enter with an injected picker failure restored focus. Programmatic checks passed empty-source rejection and reselection, editing before the preview arrived, rapid switching and repeated Close. AT-SPI failed to start. The real chooser, portal failure, nonzero scroll, visual focus and speech remain unverified in this run.

On Windows 11 Pro 26300 at `6db15df`, four private desktop runs used programmatic events and supplied paths in both themes at 720×600 and 1280×781. Same-name isolation, cancellation, mixed review, import, editing and restart passed after correcting a timing issue in the temporary host. Closing the real picker with a window message retained orchid #2, focus on **Add photos** and scroll offset 100. Scoped automation could not complete real file selection. Physical keyboard and pointer, exact 1280×800, scaling and visual comparison remain open.

#### D151 recovery regression

**Diagnosis.** The Windows backup driver passed 40/40 at `6db15df`. Five combined runs passed 79/85. The full Release suite passed 1,120 with two journal failures and zero skips. The coverage gate stopped on failures. A private probe reproduced the race and controls in 26/26 trials. SQLite removed the journal between the attribute check and opening it (Windows error 2), or an open regular handle reported zero links and deletion pending. Both paths were absent after close.

The [new cases](../../tests/Orchideskit.Tests/Specs/Persistence/PortableRecoveryJournalSpecs.cs) use [per-call observations](../../tests/Orchideskit.Tests/Harness/RecoveryJournalDriver.cs) during [live preflight](../../src/Orchideskit/OrchidStore.Recovery.cs#L107). Existing validation still throws at [the link check](../../src/Orchideskit/CollectionFiles.cs#L110) on commit and rollback. Linux passed 1/3 and Windows 2/6. All hard-link and exclusive-access controls passed. Existing concurrency passed 9/9 and 8/9 respectively. Windows verified four file hashes and patch SHA-256 `30cfbc87c59287f09d3cd1853e3ff39967fc93e0eb866fe26ec7a32b0fe852c0`. Use the failing summaries despite shell status zero. The SDK reported installing a development certificate during first run. Creation was unconfirmed and no trust action was taken.

**Orca** `run_382bb7a8c9b2` used Linux Pi `ctx_27bcacea98ac`, `ctx_62f7225fdd3d`, `ctx_c1a851981772`, Windows diagnosis `ctx_426a82f59fc3`, recovery specs `ctx_d17995bdf866`, Red `ctx_16d61ce3ce31` and `ctx_39a1b4a25fbf`, Linux full checks `ctx_184a7d7ce9fd` and `ctx_eb17dc3b82a7`, Windows full checks `ctx_4d6b7031ca96` and `ctx_0af584000f50`, desktop `ctx_6e5cb6cd6672`, `ctx_6417400eda77` and `ctx_7bf54bfef3ea`. Fresh Codex launches matched the specified models, efforts and YOLO. Several resumed Linux sessions lacked explicit YOLO confirmation.

Removed the clean Linux verification child and Windows diagnosis, Red, desktop and photo verification children after the SDK handles closed. Kept their branches.

**D151 implementation.** [Replacement preflight](../../src/Orchideskit/OrchidStore.Recovery.cs#L107) permits one [confirmation of absence](../../src/Orchideskit/CollectionFiles.cs#L115) for the live rollback journal. The exception excludes missing-original repair. Required files, backup inputs, WAL, shared memory and damaged startup retain their existing checks. No new locks or retry loop. The first build stopped on CA2000. [Structured disposal](../../src/Orchideskit/CollectionFiles.cs#L155) now closes the Windows handle before confirming a zero-link result. Linux passed 22/22 focused cases and three further runs of 12/12 with no skips, plus formatting and code health. Independent Pi review (`ctx_1875bebc40f0`, `ctx_e10b02c3179f`) cleared the implementation and disposal fix. Reappearance at confirmation was checked by inspection. A later path swap remains possible under D146.

**Integrated checks.** Linux `ctx_4c328e262316` passed 39 Python tests and 1,133 .NET tests with zero failures or skips. Line coverage was 92.8% overall, 100% Orchid and 95.0% OrchidStore. Security, Release build with zero warnings and errors, linux-x64 Native AOT publish and isolated startup passed.

Windows 11 Pro 26300 (`ctx_17849ee9f0d2`) verified all nine hashes for patch SHA-256 `ee070ed7887045fb588a215872dfd26baee8b46d5c8a05b007335cee3d45790d`. Release built without warnings. All 25 focused tests and all 1,136 full-suite tests passed. The CI checker passed with 92.9% line coverage overall, 100% Orchid and 94.8% OrchidStore. Native AOT publish and isolated startup passed.

**Windows stability.** Five additional recovery runs passed 74/75. On repeat three, the [concurrent import case](../../tests/Orchideskit.Tests/Specs/Persistence/PortableRecoveryConcurrencySpecs.cs#L41) hit `UnauthorizedAccessException` while [opening the journal](../../src/Orchideskit/CollectionFiles.cs#L159). No native error code was reported. D151 requires a stop on denied access. The original test expected recovery to succeed regardless of when the competing writer finished.

**Windows access diagnosis.** At the same nine hashes, `ctx_964b7a096664` passed 25 runs of the eight concurrent cases (200/200) and eight diagnostic cases with no skips. A separate probe using real SQLite commits and rollbacks reproduced Windows error 5 when deletion was pending (`STATUS_DELETE_PENDING`). The path was absent immediately afterward. A genuine access denial also returned error 5. This explains a possible cause of the earlier failure, whose native status was unavailable. Keep refusing access errors under D151. Orca removed the clean diagnostic child and retained the branch.

**Windows checkout discrepancy.** Follow-up `ctx_d75518f0024f` confirmed the worker ran verification in an extra clone at `C:/Users/prowler/orca/workspaces/orchideskit/d151-green-ctx17849` outside the assigned child `m201a-green-382b`. Both were clean at `6db15df` after patch reversal. The collector removed the extra clone. Orca removed the assigned child and retained its branch. The shared NuGet HTTP cache may have been updated during restore.

**Review of safeguards.** The collector approved deterministic timing for the eight concurrent recovery cases. The real competing transaction now commits or rolls back exactly once during recovery, after reading the journal attributes and before the native lookup. The tests still verify the incoming collection, actual undo, records and original bytes for import, replacement, editing and removal. Separate cases retain writer exclusion, blocked journals, preservation and retry. This timing change affects tests only.

**Final verification.** Pi cleared the timing change. Both Release builds had zero warnings and errors. The full suites had zero failures and skips. The production files matched the previous Native AOT publishes and isolated startup checks on both systems.

| Host | Recovery repeats | Full .NET suite | Overall / Orchid / OrchidStore |
| --- | --- | --- | --- |
| Linux | 3 × 12/12 | 1,133 passed | 92.8% / 100% / 95.0% |
| Windows 11 Pro 26300 | 5 × 15/15 | 1,136 passed | 92.9% / 100% / 94.8% |

Linux also passed 39 Python tests, code health, formatting and security. Windows passed all 25 focused cases and the CI coverage check. The ten source and test hashes matched patch SHA-256 `f0e428242202123f1cc585f452d349b2974c19b346c70fa46218702db2a21f57`. Reversed the patch and removed the clean Windows child, retaining its branch. Run `run_382bb7a8c9b2` used Specs `ctx_afe25caf0b7d`, review `ctx_571e56fd60fa`, Linux `ctx_56e1b8d186a2` and Windows `ctx_0efc83f183bf`. Both verification launches confirmed YOLO. The resumed Specs session lacked explicit confirmation.

### M2-01a implementation review

**Approved for commit on Linux main based on `61a7867`.** [D150](#d150-review-and-edit-profile-photos) covers active and archived profiles. No schema or dependency changes. The [approved workflows and harness](#m2-01a-spec-review) stayed unchanged. Linux went from 0/35 to 35/35, with no skips. All 35 also passed in the Windows Release suite.

| Area | Independent review focus |
| --- | --- |
| Profile | [Action order and album](../../src/Orchideskit/MainWindow.axaml#L346), [selection](../../src/Orchideskit/MainWindow.Navigation.cs#L238), [picker and focus return](../../src/Orchideskit/MainWindow.Photos.cs#L16), [refresh and retry](../../src/Orchideskit/MainWindow.Photos.cs#L140) and [cleanup](../../src/Orchideskit/MainWindow.axaml.cs#L107). Check rapid switching, stale reads and the lease through Close. |
| Review and edit | [Dialog](../../src/Orchideskit/ProfilePhotoWindow.axaml) and [save and dismissal](../../src/Orchideskit/ProfilePhotoWindow.axaml.cs), [draft fields](../../src/Orchideskit/PhotoDraftRow.axaml) and [duplicate choices](../../src/Orchideskit/PhotoDraftRow.axaml.cs), [saved row](../../src/Orchideskit/ProfilePhotoRow.axaml) and [photo identity](../../src/Orchideskit/ProfilePhotoRow.axaml.cs). |
| Storage | [Read by orchid and update by photo ID](../../src/Orchideskit/OrchidStore.Photos.cs#L40), [compare the reviewed bytes before publication](../../src/Orchideskit/OrchidStore.Photos.cs#L233), [reuse or rebuild previews](../../src/Orchideskit/OrchidStore.PhotoPreviews.cs#L59) and [thumbnail rendering](../../src/Orchideskit/PhotoImage.cs#L19). Check rollback and the distinction between retrying a failed save and reloading after commit. |

**Review of safeguards.** Applied the four approved keyboard changes to [dismissal and navigation](../../tests/Orchideskit.Tests/CollectionWindowTests.cs#L2136), [minimum size](../../tests/Orchideskit.Tests/CollectionWindowStylesTests.cs#L443) and [wrapped actions](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.ProfileWidth.cs#L80). The first regression run passed 72/74. The old Edit-to-Archive measurement included Add photos, giving 224 DIPs horizontally and 52 vertically. With collector approval, [each adjacent pair](../../tests/Orchideskit.Tests/CollectionWindowStylesTests.cs#L361) now has the original spacing, wrap and alignment checks. Corrected fixture formatting. All 74 passed with no skips. No tests retired, tolerances widened or ceilings raised.

**Linux.** `bash scripts/scratch.sh verify` passed locked restore, diff, 39 Python tests, code health, format, Debug build, 1,122 .NET tests with 0 failed and 0 skipped, coverage and security. Line coverage was 92.9% overall, 100% Orchid and 94.9% OrchidStore. Debug and Release built with 0 warnings and 0 errors. An explicit RID restore failed with NU1004. Normal locked restore, linux-x64 Native AOT publish and isolated `--smoke-check` passed.

**Linux desktop.** Private Mutter 51.2 and Xwayland on CachyOS. Two IDs persisted across restart. In light at 1× the actions fit one row at 1280×800. At 720×600 Archive wrapped under Add photos and Notes and History moved down one row. Escape from the native picker returned to Add photos on the same ID. The private portal lacked FUSE and file selection automation timed out. A temporary host then supplied paths to production windows. Mixed valid and unreadable files, invalid dates, cancellation, a changed source and reselection, caption and date edits, restart after deleting the source and an archived import worked. Separate keyboard and pointer runs opted in to a duplicate, saved, edited and returned. Dark at 1.5× app text showed both thumbnails and visible focus. AT-SPI exposed the duplicate and edit controls and focus returned to Edit photo. Sampled heading, hint and save contrast were 14.09∶1, 9.23∶1 and 6.18∶1. Native picker completion, OS text scaling, speech, a full contrast audit and repeated Close on the desktop remain unverified. The workflow tests cover repeated Close.

**Windows 11 Pro 26300.** Locked restore, formatting, code health, 33 script tests, Release build with 0 warnings and 0 errors, win-x64 Native AOT publish and isolated `--smoke-check` passed. Both full Release runs had 1,120 passed, 2 failed and 0 skipped. The first measured 92.9% overall, 100% Orchid and 94.8% OrchidStore. The second measured 92.85% overall. The test failures blocked the coverage gate. The first test harness used system TEMP and left no test collections. Subsequent runs set TEMP, TMP and TMPDIR under the scratch directory. Interactive Windows checks remain open.

- The first run hit a sharing violation in [LiveFiles](../../tests/Orchideskit.Tests/Specs/Persistence/PortableBackupData.cs#L80) during `OmissionWarnsAndTheNextBackupDefaultsToPhotosWithSelectionAndReadingPositionIntact` at 720×600, dark, keyboard. [ReadBeforeBackupAsync](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.PortableBackup.cs#L27) waited only for History while the saved crop could still be rebuilding. The next full run and five isolated runs passed this workflow (40/40 isolated, 0 skipped). With collector approval the driver now checks both seeded previews, dates and the saved caption before measuring scroll and hashing files. Windows results precede this driver change.
- [Recovery during an edit](../../tests/Orchideskit.Tests/Specs/Persistence/PortableRecoveryConcurrencySpecs.cs#L45) failed on a committed removal, then on committed import and replacement. The three combined focused runs passed 23/24, 24/24 and 23/24 with no skips. [Recovery preflight](../../src/Orchideskit/OrchidStore.Recovery.cs#L102) rejected `collection.db-journal` at [the independent-file check](../../src/Orchideskit/CollectionFiles.cs#L105) before replacement. The exception gave no native error code. Reversing only the 16 D150 files reproduced the failure on committed replacement in run 4 of 5 (44/45 passed, 0 skipped). This predates D150. Preserve D146 and investigate the optional journal separately under Tier 3.

**Checkout.** Windows used a private child of `573d3d1`. After a direct transfer failed, Orca delivered the source, tests and code health patch. All 93 normalized hashes matched before and after the checks (manifest SHA-256 `20670ee0917e9e334f1b8dcd279c4eec9c09d2c85d3095350a0a6d0e8882dc1d`). Reversed the patch, verified clean status and removed the disposable Windows checkout. Kept branch `blackprowler/m201a-check-f549`. All workers released.

**Orca.** Run `run_f549c17e842a` used Linux implementation and diagnosis `ctx_880fb5fe0304`, `ctx_638a5b5ac2c1`, `ctx_57003b6de395`, focused checks `ctx_99bdbb2ac569`, `ctx_fb2487f5d56d`, `ctx_ef422147da77`, `ctx_3e32902916b2`, full verification `ctx_c0ef8d276c2c` and desktop `ctx_c4631463f3f1`, `ctx_3a4936c23d55`, `ctx_dde7a8814cb3`. Windows used `ctx_88da5d3695b2`, `ctx_aba91716fa00`, `ctx_cff427d4fae4`, `ctx_e74b76c86917`, `ctx_833d16a071e8`. Fresh launches matched the requested models, efforts and YOLO setting. The two reopened Linux sessions showed the requested models and efforts without YOLO evidence.

**Final Linux verification.** After the driver change, `bash scripts/scratch.sh verify` passed all 39 Python and 1,122 .NET tests including the eight affected backup cases, with 0 failed and 0 skipped. Coverage remained 92.9% overall, 100% Orchid and 94.9% OrchidStore. Restore, diff, health, formatting, build and security passed. Run `run_a7c6b4737ee4` used implementation `ctx_1975621f935a` and verification `ctx_347d557305c2` with the requested models, efforts and YOLO flags.

### M2-01a spec review

**Approved on 2026-12-30.** The collector approved [D150](#d150-review-and-edit-profile-photos), the following cases and the keyboard changes below. Production code and existing test assertions were unchanged at Red.

| Cases | What to inspect |
| --- | --- |
| [7 imports](../../tests/Orchideskit.Tests/Specs/Workflows/ProfilePhotoWorkflowSpecs.cs) | Same-name orchids, offline previews, EXIF and unknown dates, main choice, Bloom isolation, mixed selections, duplicate warnings and independent copies. |
| [10 edits and date checks](../../tests/Orchideskit.Tests/Specs/Workflows/ProfilePhotoEditSpecs.cs) | Append in Archive, correct partial dates, clear captions and dates, reject invalid and future dates, preserve notes, originals and framing. |
| [6 failures](../../tests/Orchideskit.Tests/Specs/Workflows/ProfilePhotoFailureSpecs.cs) | Picker failure, changed bytes with unchanged size and timestamp, interrupted correction, SQLite full on the second insert with and without restart, reload after commit. |
| [12 input and lifecycle cases](../../tests/Orchideskit.Tests/Specs/Workflows/ProfilePhotoInputSpecs.cs) | Keyboard and pointer, both themes, 125% text at 720×600 and 1280×800, focus and scroll, repeated Close and submission during picking, inspection and writes. |

The [profile fixtures](../../tests/Orchideskit.Tests/Specs/Workflows/ProfilePhotoData.cs) reuse the unchanged [photo row query](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoFileData.cs#L44) through a new overload. The [driver](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.ProfilePhotos.cs#L23) proposes `MainWindow.PickPhotoPaths` to substitute native file selection. The [input checks](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.ProfilePhotoInput.cs) use keyboard and pointer events and hold SQLite locks during inspection and saving.

**Approved keyboard updates for implementation.** The [sketch](../design/sketches/m2-photo-diary.html) places **Add photos** between Edit and Archive. Extend the exact action list and Tab checks in [profile dismissal](../../tests/Orchideskit.Tests/CollectionWindowTests.cs#L2141), [forward and reverse navigation](../../tests/Orchideskit.Tests/CollectionWindowTests.cs#L4318), [minimum size](../../tests/Orchideskit.Tests/CollectionWindowStylesTests.cs#L443) and [wrapped actions](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.ProfileWidth.cs#L79) to include this stop. Preserve all existing destinations, visibility checks, line ceilings and [Archive to reading area](../../tests/Orchideskit.Tests/CollectionWindowTimelineTests.cs#L609) navigation. Apply these changes during implementation.

**Linux Red at `6891187`.** The scratch baseline passed 1,087 tests with 0 failed and 0 skipped. The first focused build stopped on CA1861. Moved the caption examples to a static readonly field. Both focused builds then succeeded with 0 reported warnings or errors.

- `FullyQualifiedName~Specs.Workflows.ProfilePhoto` ran 35 cases with 0 passed, 35 failed and 0 skipped. The first failures were 23 missing [Add photos](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.ProfilePhotos.cs#L15) and 12 missing [Profile photos](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.ProfilePhotos.cs#L240). Later assertions have yet to run.
- `FullyQualifiedName~Specs.Persistence.PhotoFile` passed 55 cases with 0 failed and 0 skipped, including existing [interruption](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoFileInterruptionSpecs.cs) and [rollback](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoFileSaveSpecs.cs) coverage.
- Green, full verification, coverage, native Linux and Windows 11 checks and Tier 3 line-by-line human inspection remain pending. Carry forward [D148](#m2-00c-implementation-review) and the [M2-00d gaps](#m2-00d-implementation-review).

**Orca.** Run `run_86389922d3d0` on Linux main at `6891187` used Specs `ctx_158ac2bf5310`, `ctx_680591d8ab8a` and focused checks `ctx_4e935a73c87d`, `ctx_4217baaba591`, `ctx_d7f2e271e9c7`. Model and effort matched. The two fresh launches showed the YOLO flag. The three resumed launches lacked confirmation.

### M2-00d implementation review

**Approved on 2026-12-30.** Reviewed against Linux main `9dad771`. All nine approved spec and harness files retained their checksums. The [collector instructions](../../README.md#back-up-and-recover) cover portable backups, legacy databases, undo and repair.

| Area | Production changes to inspect |
| --- | --- |
| Input and confirmation | [Archive checks](../../src/Orchideskit/BackupArchive.cs#L59) bound central directory metadata to 32 MiB before opening a ZIP and limit inventory allocation. [Portable backup validation](../../src/Orchideskit/OrchidStore.PortableBackup.cs#L139) checks the private database and originals. [Source inspection](../../src/Orchideskit/OrchidStore.Recovery.cs#L12) rechecks the reviewed input and any missing live originals. |
| Undo and replacement | [Recovery transaction](../../src/Orchideskit/OrchidStore.Recovery.cs#L96), [shared row copying](../../src/Orchideskit/OrchidStore.Backup.cs#L254) and [full safety copy](../../src/Orchideskit/OrchidStore.PortableBackup.cs#L13). Check the writer reservation, legacy migration, fresh keys and preservation of IDs. |
| Files and restart | [Recovery journal](../../src/Orchideskit/OrchidStore.RecoveryFiles.cs), [saving originals](../../src/Orchideskit/OrchidStore.Photos.cs#L176) and [reconciliation](../../src/Orchideskit/OrchidStore.PhotoImports.cs#L75). Check state and file digests before cleanup. Keep unrelated files and [D148](#m2-00c-implementation-review). |
| Repair | [Damaged startup and missing originals](../../src/Orchideskit/OrchidStore.Repair.cs). Check that preservation precedes replacement, damaged files and journals are rechecked, and only the staged database replaces the damaged one. Files of uncertain ownership can remain under the live root. |
| Desktop | [More actions and status](../../src/Orchideskit/MainWindow.BackupRecovery.cs), [confirmation and receipt](../../src/Orchideskit/ReplaceBackupWindow.axaml) and [input and warnings](../../src/Orchideskit/ReplaceBackupWindow.axaml.cs). Check the default ZIP choice, Cancel focus, photo-free warning, repair wording and undo path. |

**Review of safeguards.** Applied the [approved test changes](#approved-updates-to-existing-tests). No test retired. The [legacy line ceiling](../../scripts/code_health.py#L16) fell from 4,867 to 4,859. The first build stopped on S3267. After correction all 76 cases and 265 related regressions passed. The first full run passed 1,086 with one failure and no skips. [EventRemovalWorkflowSpecs](../../tests/Orchideskit.Tests/Specs/Workflows/EventRemovalWorkflowSpecs.cs#L291) also failed in isolation. The [driver](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.cs#L410) now waits for dialog loading before moving focus from Cancel and verifies focus before Enter. Five runs passed 6/6 each, then 18/18 related cases passed.

**Linux.** Final `bash scripts/scratch.sh verify` passed locked restore, diff, 39 Python tests, code health, format, Debug build, coverage and security. Debug and Release builds had 0 warnings and 0 errors. Full security reported no findings and four existing zizmor suppressions. The initial RID-specific restore reported NU1004. Normal locked restore, linux-x64 Native AOT publish and isolated `--smoke-check` passed. Only the test driver changed after Release and publish.

**Linux failure and resource checks.** An 8 MiB private filesystem filled during safety capture. Reopen kept the original collection. Retry restored three plants and undo restored the previous collection. A child exited with code 73 after staging originals and recording the operation. Reopen kept previous names and hashes and cleared staging. The safety ZIP restored four plants and matching originals. Retry and undo passed. A 70,848,525-byte external archive with a 67,235,840-byte database recovered at a sampled peak of 78,999,552 bytes resident memory and 67,235,840 bytes of temporary files. Temporary usage returned to zero. This single measurement sets no general bound. The database has no separate size cap.

**Windows 11 Pro.** The first full run with the driver correction passed 1,074 with 13 failures and 0 skips. Both repair paths threw “Choose a regular file path.” The [repair copy](../../src/Orchideskit/OrchidStore.Repair.cs#L139) appended `.` for the root folder. It now uses the destination directly for the root and computes relative paths only for nested folders. The [Windows path guard](../../src/Orchideskit/CollectionFiles.cs#L65) remains unchanged. All 13 approved repair cases passed on both hosts after the fix.

| Final check | Linux | Windows 11 Pro |
| --- | --- | --- |
| Full suite including 76 recovery cases | Debug 1,087 passed, 0 failed, 0 skipped | Release 1,087 passed, 0 failed, 0 skipped |
| Line coverage | 92.8% overall, 100% Orchid, 94.9% OrchidStore | 92.7% overall, 100% Orchid, 94.7% OrchidStore |
| Release build | 0 warnings, 0 errors | 0 warnings, 0 errors |
| Native AOT publish and isolated `--smoke-check` | linux-x64 passed | win-x64 passed |

**Cross-host recovery.** The Linux ZIP (SHA-256 `9dba6e30c37de661a3d45c3c8309f99542b10985322c3e794622de337c347ac8`) held three plants including two named Léa, three JPEG, three PNG and two WebP originals with captions, crop and rotation. Windows store recovery preserved all three plants, eight photo rows and eight byte-identical originals and rebuilt all eight previews. Interactive Windows **More** checks remain unverified. Windows formatting, code health and 33 script tests passed at the older base. Windows security scanning stopped because Gitleaks was unavailable.

**Verification checkout.** Applied only the source, test and code health changes to a Windows child at `573d3d1`. All 76 normalized file hashes matched the final Linux set (list SHA-256 `f252728f7e8c23a185cfacdae139562c040ea3aa18e5845d697c2d228a38c413`). Reversed the three patches and verified clean status. Orca removed the clean child after its compiler server shut down. Kept branch `blackprowler/m200d-check-3152`. Removed the temporary Linux transfer ZIP.

**Linux desktop.** On CachyOS with private Mutter 51.2 and Xwayland, a native host supplied picker paths to production windows. Two identical names survived restart as IDs 2 then 1. **More → Back up** preserved a PNG byte for byte. Older databases and photo-free ZIPs warned with Cancel focused and produced safety copies. Undo restored the main association and original bytes. Missing-original cancellation and retry preserved both records and the surviving file for repair. Damaged startup rejected invalid input, then kept the damaged bytes and a photo while recovering a valid ZIP. Light at 720×600 with 140% app text and dark on a 1280×800 display showed legible sampled dialogs and focus returning to More. Separate pointer-only and keyboard-only runs each cancelled, retried, confirmed, opened the displayed safety copy and restored the original photo and main association. Sampled dark warning text and Cancel outline contrast was about 14.1 to 1. The private portal lacked FUSE. Native picker interaction, OS scaling, spoken feedback, a full rendered contrast audit and a before/after comparison remain unverified. Event photos, JPEG and WebP edits, process exit and disk exhaustion were checked outside this desktop run.

**Orca.** Run `run_3152b719b34a` used Linux main at `9dad771` for implementation `ctx_17ae53dcbf35`, `ctx_74730cad42cf`, `ctx_766e42ef4100`, `ctx_3362b5d3da60`, focused checks `ctx_e8a133f0cdaa`, `ctx_526c28e33203`, `ctx_6cf72b453f8a`, verification `ctx_a27da14d8eb7`, `ctx_b8bf86b25733`, `ctx_11832d108ad3` and desktop smoke `ctx_fe24a65373e8`, `ctx_93f5545a898c`, `ctx_9836f96be771`. Windows used `ctx_bd69def0558e`, `ctx_cbb45985bda6` and `ctx_dd0f5994b717`. Configured models and efforts matched on launch. Verified YOLO on fresh launches and the reused Linux focused terminal. The reopened Linux sessions lacked the launch flag and the Windows cleanup resume lacked banner evidence, so their YOLO mode was unconfirmed. All workers released.

### M2-00d spec review

**Approved on 2026-12-30.** Review [D149](#d149-recovery-and-undo) and the nine new files under `tests/Orchideskit.Tests`. No production code or existing test changed during the spec phase. The [recovery data](../../tests/Orchideskit.Tests/Specs/Persistence/PortableRecoveryData.cs) swaps photo IDs across collections and compares records, file keys and original bytes. The [window driver](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.PortableRecovery.cs) substitutes native file selection. Four cases use [proposed observation points](../../tests/Orchideskit.Tests/Harness/PortableRecoveryDriver.cs) before safety verification and replacement commit.

| Cases | What to inspect |
| --- | --- |
| [8 recovery](../../tests/Orchideskit.Tests/Specs/Persistence/PortableRecoverySpecs.cs) | Offline JPEG, PNG and WebP, edits, matching IDs, fresh file keys, preview rebuilding, legacy databases, full undo and redo. |
| [21 validation](../../tests/Orchideskit.Tests/Specs/Persistence/PortableRecoveryValidationSpecs.cs) | Reject incomplete or altered packages, invalid photo links, malformed images, unsafe paths and aliases. Check the original collection and retry with a valid source. |
| [6 interruption](../../tests/Orchideskit.Tests/Specs/Persistence/PortableRecoveryInterruptionSpecs.cs) | Reopen with captured files on either side of commit, simulate disk full, damage a safety copy and force a SQLite insert failure. Preserve unrelated files, backups and a sibling collection. |
| [9 concurrent writes](../../tests/Orchideskit.Tests/Specs/Persistence/PortableRecoveryConcurrencySpecs.cs) | Check undo after commit or rollback of a competing import, replacement, edit or removal. Probe the writer lock during safety capture and staging. |
| [19 workflows](../../tests/Orchideskit.Tests/Specs/Workflows/PortableRecoveryWorkflowSpecs.cs) | Normal backup choices, archived and removed history, photo-free warning, cancellation and undo, changed input, retry and Close. Exercise both sizes, themes and input methods with larger text. |
| [13 repair](../../tests/Orchideskit.Tests/Specs/Workflows/PortableRecoveryRepairSpecs.cs) | Damaged startup, separate consent for missing originals, preserved records and surviving files, journal and link checks, failed preservation and retry. |

**Linux Red at `9dad771`.** The scratch baseline built cleanly and passed 1,011 .NET tests with 0 failed and 0 skipped. The first focused build stopped on S8969 and S3928. Corrected both without suppressions. The next build had 0 warnings and 0 errors. `FullyQualifiedName~PortableRecovery` ran all 76 cases with 0 passed, 76 failed and 0 skipped.

- Of 44 persistence cases, 36 raised “Cannot read this collection backup.” The SQLite reader rejected the ZIP. Two legacy replacements hit the photo-preservation guard. One hard-link case lacked retry guidance and the insert-failure case saw SQLite 26 instead of 19. Four cases stopped at the missing observation points.
- Of 32 workflows, 13 lacked a photo-mode explanation, 8 had less than one font height for the [source path](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.PortableRecovery.cs#L98), 7 lacked retry guidance, 2 lacked the separate confirmation for missing originals and 2 lacked the normal backup choice.
- These are first failures. Later assertions, including successful retry, full undo, interruption cleanup and repair, still need to run. The restart tests use captured files and simulated disk errors. Verify real process exit and disk exhaustion, cross-host recovery and the [outstanding desktop checks](#m2-00c-implementation-review) on Linux and Windows 11 during implementation review. Tier 3 line-by-line human inspection remains required.

**Full Linux Red.** `bash scripts/scratch.sh verify` passed locked restore, diff, 39 Python tests, code health, formatting and Debug build with 0 warnings and 0 errors. Of 1,087 .NET tests, 1,011 passed, 76 failed and 0 skipped. Only the six new spec classes failed, with the counts above. Raw coverage was 5,342/5,731 lines and 2,202/2,646 branches. The failed suite stopped verification before coverage enforcement and security.

**Orca.** Linux main run `run_e4c1c7b2a1e1` used Specs `ctx_4497bc90f74d`, `ctx_43d8da3d391d`, focused checks `ctx_c5e8832c87e0`, `ctx_50b62db5ceed`, `ctx_cdf332aad7aa` and verification `ctx_8b14aeabff8b`. Launch models and efforts matched. YOLO was verified on fresh launches and the reused Specs terminal. The two reopened Terra terminals lacked the launch flag, so YOLO could not be confirmed. All workers released. No disposable checkout.

#### Approved updates to existing tests

The collector approved only the following adjustments during implementation. Preserve the behavior each test protects and keep independent checks of the stored data.

- Exercise the normal photo choice, dated ZIP picker and mode-specific result in [CollectionWindowTests](../../tests/Orchideskit.Tests/CollectionWindowTests.cs#L63), [BackupCloseSpecs](../../tests/Orchideskit.Tests/Specs/Workflows/BackupCloseSpecs.cs#L24), [BackupAndRecoveryWorkflowSpecs](../../tests/Orchideskit.Tests/Specs/Workflows/BackupAndRecoveryWorkflowSpecs.cs#L16), [EventRemovalWorkflowSpecs](../../tests/Orchideskit.Tests/Specs/Workflows/EventRemovalWorkflowSpecs.cs#L284) and their drivers. Keep cancellation, overwrite, lock, Close and retry assertions.
- Wait for inspection before confirming replacement. For an invalid input, allow rejection before the dialog. Preserve the [error and focus](../../tests/Orchideskit.Tests/CollectionWindowTests.cs#L295), [damaged startup](../../tests/Orchideskit.Tests/CollectionWindowTests.cs#L399) and [dialog styling](../../tests/Orchideskit.Tests/CollectionWindowStylesTests.cs#L552) assertions with valid confirmation fixtures where needed.
- Read the verified ZIP’s database for the current safety-copy assertions in [OrchidStoreTests](../../tests/Orchideskit.Tests/OrchidStoreTests.cs#L153), [CollectionWindowTests](../../tests/Orchideskit.Tests/CollectionWindowTests.cs#L542), [PhotoStorageBackupSpecs](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoStorageBackupSpecs.cs#L42), [PhotoHardLinkSpecs](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoHardLinkSpecs.cs#L181), [EventSessionSaveSpecs](../../tests/Orchideskit.Tests/Specs/Persistence/EventSessionSaveSpecs.cs#L174), [EventRemovalMigrationSpecs](../../tests/Orchideskit.Tests/Specs/Persistence/EventRemovalMigrationSpecs.cs#L126) and [PestControlRecoverySpecs](../../tests/Orchideskit.Tests/Specs/Persistence/PestControlRecoverySpecs.cs#L74). Use the actual archive for undo. Retain legacy database inputs.
- Replace the [temporary refusal after a staged import](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoFileInterruptionSpecs.cs#L95) with proof that replacement waits for the import and restores both committed originals, captions and plants through the verified safety copy. Keep refusal without verified undo or D142 consent.

### M2-00c implementation review

**Accepted limitation · C09 and D148.** A Linux child exited with code 73 after closing the staged ZIP and before verification. The previous ZIP and live diary survived. Reopening and retrying produced a valid backup with one photo. The sibling `.orchideskit-<guid>.part` survived retry and can contain original photos and captions. Earlier termination could also leave a private temporary database. The disposable check removed its files. After a crash, cleanup is manual. The app cannot prove ownership from a filename alone and does not scan for or delete abandoned backup files on restart or retry.

**Approved on 2026-12-30.** Reviewed against `bd3dc2c`. Normal manual backups and automatic safety copies remain on the existing path. The portable flow is internal until recovery supports it.

| Area | Production changes to inspect line by line |
| --- | --- |
| Snapshot and publication | [Portable backup](../../src/Orchideskit/OrchidStore.PortableBackup.cs#L9-L105) holds SQLite’s writer reservation through capture, copies only named non-photo columns for omission and verifies the closed sibling ZIP before moving it. Check [destination and sidecar guards](../../src/Orchideskit/CollectionFiles.cs#L23-L50) and [shared row copying and legacy backup](../../src/Orchideskit/OrchidStore.Backup.cs#L328). |
| Validation | [ZIP and manifest](../../src/Orchideskit/BackupArchive.cs), [database, records and temporary files](../../src/Orchideskit/OrchidStore.PortableBackup.cs#L106), [photo rows and digests](../../src/Orchideskit/OrchidStore.PhotoPreviews.cs#L19-L57) and [decode and oriented crop](../../src/Orchideskit/PhotoImage.cs#L91). Check resource use again before accepting external archives in M2-00d. The database is streamed and has no separate uncompressed size cap. |
| More → Back up | [Choice and warning](../../src/Orchideskit/BackupOptionsWindow.axaml), [keyboard and focus](../../src/Orchideskit/BackupOptionsWindow.axaml.cs) and [picker, confirmation, background work and status](../../src/Orchideskit/MainWindow.BackupRecovery.cs#L10-L117). |

**Green.** Fixed S3267 and CA1862 before discovery. The first run passed 80/85. Four keyboard cases timed out at Close and Escape released a key on a disposed dialog. Completing Enter and Escape on key release fixed all five. Linux passed 85/85 and 26/26 regressions (7 Close, 10 hard links, 9 recovery edge cases). Windows passed 85/85 in Release. No failures or skips in the final runs. All eight approved test and harness files stayed unchanged.

| Check | Linux | Windows 11 Pro 26300 |
| --- | --- | --- |
| Full .NET suite | Debug 1,011 passed, 0 failed, 0 skipped | Release 1,011 passed, 0 failed, 0 skipped |
| Line coverage | 93.2% overall, 100% Orchid, 96.1% OrchidStore | 93.2% overall, 100% Orchid, 96.1% OrchidStore |
| Release build | 0 warnings, 0 errors | 0 warnings, 0 errors |
| Native AOT publish and isolated `--smoke-check` | linux-x64 passed | win-x64 passed |

**Linux checks.** `bash scripts/scratch.sh verify` passed locked restore, diff, 39 Python tests (0 failed, 0 skipped), code health, format, Debug build, coverage and security. A private 1 MiB filesystem produced real ENOSPC. Both that failure and staged truncation preserved the previous backup and live diary. Retry succeeded. A separate probe imported a 127-byte PNG for Phalaenopsis Léa. The full ZIP contained identical bytes and the caption. The photo-free database contained neither photo rows nor the private caption.

**Desktop.** The initial Linux smoke run returned partial results. The 35 workflow and publication cases passed with no skips. On private Mutter/Xwayland, the native host exercised light and dark, 1280×800 and 720×600, duplicate names across restart, the existing `.db` path, both ZIP modes, warning, Escape, confirmation, selection, failure and retry. A follow-up used a real photo and mixed keyboard and pointer input. Close during staging kept the window open with an explanation in both modes. Focus returned to More and a fresh Close exited. The host supplied destination paths. The native picker, separate end-to-end keyboard and pointer runs, OS scaling, spoken feedback and rendered contrast remain unverified. Windows background input was unavailable, so interactive Windows checks remain open.

**Verification checkout.** Windows setup and locked restore passed at `573d3d1`. The source and test patch had SHA-256 `4d2c4e6c8e45d4061f77b3d87d2b3174637c25159b4745285330e27bc53d03ec`. The 53-file aggregate matched `2e1cf1f9bc647b57b92154f9541a5cb367cadc2e0a2547779e794d24fcf26644` before and after checks. Reversed the patch and removed the clean child. Kept branch `blackprowler/m200c-check-b225`.

**Orca.** Run `run_b225f48fb0d1` used Linux main for implementation `ctx_c6271a2ccf03`, `ctx_e8b1279c295b`, `ctx_0d4d1efdee00`, focused checks `ctx_b33753216139`, `ctx_1bd63725078f`, `ctx_3ded6e4be348`, verification `ctx_378aec96ca33` and smoke `ctx_890d988b2551`, `ctx_141c81074bf7`. Windows verification used `ctx_e4933a4281a8`. Models and efforts matched. YOLO was verified on fresh launches and the reused smoke terminal. The four reopened implementation and focused terminals lacked the launch flag and YOLO could not be confirmed. All workers released.

### M2-00c spec review

**Approved on 2026-12-30.** Eight new files under `tests/Orchideskit.Tests`. No production code or existing tests changed during the spec phase. Inspect the [operation bindings](../../tests/Orchideskit.Tests/Harness/PortableBackupDriver.cs), [independent ZIP and SQLite checks](../../tests/Orchideskit.Tests/Specs/Persistence/PortableBackupData.cs) and [window driver](../../tests/Orchideskit.Tests/Harness/CollectionAppDriver.PortableBackup.cs) alongside the cases.

| Cases | What to inspect |
| --- | --- |
| [12 contents](../../tests/Orchideskit.Tests/Specs/Persistence/PortableBackupContentsSpecs.cs) | Both choices, committed WAL changes, archived plants, removed events, exact originals, omission without remnants, damaged originals and retry. |
| [29 validation](../../tests/Orchideskit.Tests/Specs/Persistence/PortableBackupValidationSpecs.cs) | Verify independent packages offline. Reject inconsistent manifests, unsafe or duplicate entries, bad links between records, incorrect digests and invalid images. |
| [20 publication](../../tests/Orchideskit.Tests/Specs/Persistence/PortableBackupPublicationSpecs.cs) | Preserve the previous backup through truncation, simulated disk full, late changes and failed overwrite. Protect managed destinations, aliases and hard links. Reopen and retry. |
| [9 concurrent writes](../../tests/Orchideskit.Tests/Specs/Persistence/PortableBackupConcurrencySpecs.cs) | Simulate commit and rollback of import, replacement, editing and removal. Attempt a second write between the snapshot and original capture. |
| [15 workflows](../../tests/Orchideskit.Tests/Specs/Workflows/PortableBackupWorkflowSpecs.cs) | Defaults, warning, results, retry, cancellation, confirmation, repeated Close and lock lifetime. Check keyboard and pointer access, focus and reading position with larger text in both themes and sizes. |

**Linux at `bd3dc2c`.** Baseline through `bash scripts/scratch.sh` passed 926/926 .NET tests with no skips. Corrected CA1859, S6966 and two WAL setup failures before counting Red. The final `FullyQualifiedName~PortableBackup` run built and ran all 85 cases with 0 passed, 85 failed and 0 skipped. The [missing operation assertion](../../tests/Orchideskit.Tests/Harness/PortableBackupDriver.cs#L32) reported 41 for `OrchidStore.CreatePortableBackup`, 29 for `OrchidStore.ValidatePortableBackup` and 15 for `MainWindow.EnablePortableBackup`. Assertions beyond those calls still need to run.

**Full Red.** `bash scripts/scratch.sh verify` passed locked restore, diff, 39 Python tests, code health, formatting and Debug build with warnings treated as errors. Of 1,011 .NET cases, 926 passed, 85 failed and 0 skipped. Only new cases failed. The full report showed 32 missing operations directly and 53 exception mismatches inside expected I/O failures. The focused run identified all underlying errors. Raw coverage was 4,651/4,956 lines and 1,991/2,386 branches. Verification stopped before coverage enforcement and security.

**Follow-up.** The implementation review records Green and the remaining inspection and native checks. Repeat through recovery in M2-00d.

**Orca.** Linux main run `run_b9dbba300200` used Specs `ctx_1e7ae47fc2b3`, `ctx_123540608ac1`, `ctx_4763b3e8f92c`, focused checks `ctx_1a094b493066`, `ctx_b6a8b9a538d8`, `ctx_c9f0c0614cfe`, `ctx_d92e91006cca` and verification `ctx_c655410772e1`. Models and efforts matched. YOLO was verified on the initial launches and the reused Specs terminal. The three resumed Terra launches lacked the YOLO flag and permission evidence was insufficient to confirm it. All workers released. No disposable checkout.

### M2-00b implementation review

**D146 fix.** The Linux probe originally opened three photos through a second name for the same database but looked in the wrong photo folder. [File checks](../../src/Orchideskit/CollectionFiles.cs#L19-L121) now verify one link on regular files and stop if that cannot be confirmed. Inspect the native layouts, directory handling, [database connections](../../src/Orchideskit/OrchidStore.cs#L11-L32), [publication and deletion](../../src/Orchideskit/CollectionFiles.cs#L144-L179), and [retry guidance](../../src/Orchideskit/MainWindow.axaml.cs#L235-L320) in the main window and editors. A concurrent path swap between checking and use is still possible.

**Green after D146.** All 65 approved cases passed unchanged on both hosts. Linux `bash scripts/scratch.sh verify` passed locked restore, diff, 39 Python tests, code health, formatting, Debug build and security. Windows 11 Pro 26300 ran the full suite in Release. Both Release builds had 0 warnings and 0 errors. Native AOT publish and isolated `--smoke-check` passed on linux-x64 and win-x64.

| Host | .NET passed / failed / skipped | Line coverage | Orchid | OrchidStore |
| --- | --- | --- | --- | --- |
| Linux | 926 / 0 / 0 | 93.8% | 100% | 95.8% |
| Windows 11 | 926 / 0 / 0 | 93.6% | 100% | 95.9% |

**Native checks.** The published Linux app on Xvfb showed independent-file guidance for a hard-linked database. After removing the extra link, it reopened and saved one new orchid. On Windows the published app rejected a hard-linked lock file with exit code 1 and preserved the other file. A private 12 MiB Linux filesystem ran out of space while writing an original. Reopening kept the existing photo, its original and preview, the source and the previous backup unchanged. No extra files remained. Retry added exactly one photo.

**Lookup cost on Linux.** Mean warm times were 0.081 ms for [path and link checks](../../src/Orchideskit/CollectionFiles.cs#L26-L60) over 1,000 calls, 2.66 ms for original access with digest verification and 2.97 ms for cached preview access over 30 calls each. The [recovery fingerprint](../../src/Orchideskit/OrchidStore.PhotoImports.cs#L49-L73) runs once per import. With two photos, ten runs averaged 0.047 ms for one orchid and 8.85 ms for 10,000 orchids. These are local measurements with warm caches.

**Dispatcher timing.** Retain the 2,048-pixel long edge for M2-00b. During a three-image import through `MainWindow.ImportPhotosAsync`, the headless Avalonia dispatcher continued processing timer events on both hosts. Linux took 1,577 ms with 140 ticks, the first at 158 ms and at most 18 ms between subsequent ticks. Windows took 932 ms with 50 ticks and a longest interval of 165 ms including startup. The Windows probe did not identify when that gap occurred. Check perceived responsiveness again in the album screens with real phone photos.

**D146 verification checkout.** Applied and reversed the source and test patch at Windows `573d3d1`. Its SHA-256 was `e0666fe041a0f9d16d1a850d9b1d12351e5b25f4ef8cf38163c9fe8d88dd29ee`. All 41 file hashes matched before and after verification. Removed the clean child and kept branch `blackprowler/m200b-d146-8769`. Windows automatic approval review blocked deletion of `%TEMP%\orchideskit-m200b-d146-verification` by policy. The logs remain outside the checkout.

**D146 Orca run.** `run_8769995b0f4f` used Linux main at `bf89049` for implementation `ctx_1c38c2e9f19d`, `ctx_34e05187c3c8`, focused checks `ctx_1e30fb5480d9`, `ctx_b2c71ad6ccfb`, full verification `ctx_db232940f57d` and smoke `ctx_c2a4c25de5bd`, `ctx_3c824ae6d5a8`. Windows checks used `ctx_d34c94798afb` and `ctx_1fa983d8ad19`. Models and efforts matched. YOLO was verified except on the final Linux smoke resume. All workers released.

#### Evidence before D146

**Review scope against `bf89049`.** Inspect [collection locking](../../src/Orchideskit/App.axaml.cs#L106), [Close during import](../../src/Orchideskit/MainWindow.axaml.cs#L290), [database open](../../src/Orchideskit/OrchidStore.cs#L11), [backup and recovery](../../src/Orchideskit/OrchidStore.Backup.cs), [selection and import](../../src/Orchideskit/OrchidStore.Photos.cs), [interrupted imports](../../src/Orchideskit/OrchidStore.PhotoImports.cs) and [preview publication](../../src/Orchideskit/OrchidStore.PhotoPreviews.cs). [Image processing](../../src/Orchideskit/PhotoImage.cs) currently limits each file to 128 MiB, 64 million pixels and 32,768 pixels per side. [Metadata](../../src/Orchideskit/PhotoMetadata.cs) reads EXIF capture dates. No package or schema changes. The picker and album screens come later.

**Green before the hard-link cases.** The 55 approved cases passed unchanged on both hosts. Linux `bash scripts/scratch.sh verify` passed 39 Python tests, Debug build, health, formatting and security. All 916 .NET tests passed with 0 failed and 0 skipped. Line coverage was 94.1% overall, 100% for Orchid and 96.2% for OrchidStore. Windows 11 Pro 26300 Release passed 916/916 with 0 failures or skips and 93.7% coverage. Both Release builds had 0 warnings and 0 errors. Native AOT publish and isolated `--smoke-check` passed on linux-x64 and win-x64.

**Native probes.** On Linux a subprocess killed after the import journal appeared reopened with zero rows and no staged files or originals. Retry saved three photos. Blocking staging with a regular file also left zero rows and retry succeeded. Linux rejected a symlink input and Windows rejected a junction. The suite exercised SQLite’s `SQLITE_FULL` error.

**Resize trial.** Three generated 4,032 × 3,024 JPEGs produced 2,048 × 1,536 previews per host. Linux import took 1,179 ms with peak process RSS 171,343,872 bytes. Originals used 10,963,950 bytes, previews 1,721,412 bytes and sampled staging peaked at 3,654,931 bytes, then returned to zero. A 10 ms monitor saw a maximum 14 ms gap. Windows import took 1,117 ms with peak working set 326,832,128 bytes including image generation. Originals used 12,222,657 bytes, previews 2,161,732 bytes and sampled staging peaked at 4,073,684 bytes. Samples can miss short spikes. Neither worker thread measured UI responsiveness.

**Additional Red.** [PhotoHardLinkSpecs](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoHardLinkSpecs.cs) adds 10 cases. Linux `FullyQualifiedName~Specs.Persistence.PhotoHardLink` ran 0 passed, 10 failed and 0 skipped. Nine expected an IOException and got none. [Review](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoHardLinkSpecs.cs#L101) returned no problem for a linked input. Combined with PhotoFile the totals were 55 passed, 10 failed and 0 skipped. Full verification passed restore, diff, 39 Python tests, health, formatting and build. Only the new cases failed with 916 passed, 10 failed and 0 skipped. Coverage validation and security did not run after Red. Windows Release reproduced all 10 hard-link failures and passed the original 55 cases with no skips. The fixture created two names for the same file on both platforms.

**Windows checkout.** Applied and reversed two verified source and test patches at `573d3d1`. The initial 30-file patch had SHA-256 `0903899c146177ce52ae5683ddda6df0a414b666e0c09e802ed3967ffa5d18cd`. The 31-file patch adding PhotoHardLinkSpecs had SHA-256 `58681e8a18143f0105be15d0973a7d1623f1916550320f05df557ec3dd1544a4`. File hashes matched before and after each run. The first Windows probe used system TEMP for helpers. The follow-up ran inside scratch. Removed the clean Windows child and kept branch `blackprowler/m200b-check-3005`.

**Desktop.** Linux Release on Xvfb at 1× in light mode showed zero plants and ignored blank Enter at 1280×800. Adding Phalaenopsis 'Léa' via Enter and button preserved IDs 2 then 1 across restart. At 720×600 the controls were visible and Add orchid created and selected Vanda #1. Windows interactive checks remain open.

**Orca.** Run `run_3005dfad554b` on Linux main used implementation `ctx_6796e01260d7`, `ctx_6c2e49bbd0c6`, checks `ctx_be7e00df5695`, `ctx_974257b00d58`, `ctx_b4ba4aba3d43`, full verification `ctx_beb358caab0a`, smoke `ctx_ba6c877d6c72`, `ctx_facf3cdf17eb`, `ctx_675e0faa4da2` and regression specs `ctx_100c455f7943`. Windows checks used `ctx_f18da5333528`, `ctx_a88a20a6d75e` and `ctx_7e781a571305`. Fresh launches matched the requested models, efforts and YOLO. Resumed Linux sessions lacked YOLO confirmation. All workers released.

### M2-00b spec review

**Approved on 2026-12-30.** The 55 cases below use the [photo operations](../../tests/Orchideskit.Tests/Harness/PhotoFileDriver.cs#L11-L54), [prepared collection](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoFileData.cs) and [image fixtures](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoFileImages.cs). No production code or existing tests changed during the spec phase.

| Cases | What to inspect |
| --- | --- |
| [17 import](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoFileImportSpecs.cs) | Reopen offline with original bytes, captions, exact orchid and event IDs and dates. Check same names, repeat imports, wrong extensions, malformed files and a 100-file selection. |
| [17 preview](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoFilePreviewSpecs.cs) | Check all eight EXIF orientations, proportional resizing, crop then rotation, reuse, rebuilding, retry, missing originals and stale work. |
| [4 save](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoFileSaveSpecs.cs) | Cancel, lose a source, abort the second insert or trigger SQLite’s `SQLITE_FULL`. Preserve the previous backup and edits and retry once. |
| [7 interruption](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoFileInterruptionSpecs.cs) | Capture staged files before commit. Reopen with either database state, preserve unrelated files and protect originals if the database is missing, empty or damaged. Check concurrent recovery. |
| [9 filesystem](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoFileBoundarySpecs.cs) | Isolate database roots, reject unsafe backup destinations and prevent redirected writes. |
| [1 lifetime](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoFileLifetimeSpecs.cs) | Keep the collection lock while a background import blocks Close. |

**Linux at `bf89049`.** Baseline `bash scripts/scratch.sh verify` passed 39 Python tests and 861/861 .NET tests with no skips. Line coverage was 94.7% overall, 100% for Orchid and 98.1% for OrchidStore. Security passed.

**Focused Red.** After fixing two analyzer errors, `FullyQualifiedName~Specs.Persistence.PhotoFile` ran 55 cases with 0 passed, 55 failed and 0 skipped. Seven [backup calls](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoFileBoundarySpecs.cs#L17-L61) accepted managed destinations where an IOException was expected. The other 48 reached the [driver assertion](../../tests/Orchideskit.Tests/Harness/PhotoFileDriver.cs#L51) for missing operations. These were 33 for `ImportPhotos`, 12 for `InspectPhotos` and one each for `PhotoOriginal`, `PreparePhotoPreview` and `MainWindow.ImportPhotosAsync`. Inspect the assertions beyond those calls as the operations become available.

**Full Red.** `bash scripts/scratch.sh verify` passed locked restore, diff, 39 Python tests, code health, formatting and Debug build. Of 916 .NET tests, 861 passed, 55 failed and 0 skipped. Only new cases failed. Verification stopped before coverage validation and security.

**Follow-up.** The implementation review records Green and the remaining native checks. Repeat recovery with photos in M2-00d.

**Orca.** Linux main run `run_dc78b87f991b` used Specs `ctx_769a69589153`, `ctx_5c27051c82e9`, `ctx_8aa9742da855` and checks `ctx_d040fd1e54a9`, `ctx_78f2eb4d6fc4`, `ctx_f6d65303c12f`. Initial models, efforts and YOLO launches matched. YOLO could not be confirmed on the resumed Terra terminal. All worker terminals released. No disposable checkout.

### M2-00a implementation review

**Review scope.** Against `00305c0`, inspect the [v13 schema and transactional upgrade](../../src/Orchideskit/OrchidStore.Migrations.cs#L105-L226), [backup validation](../../src/Orchideskit/OrchidStore.Backup.cs#L29-L188), [replacement checks](../../src/Orchideskit/OrchidStore.Backup.cs#L227-L320) and [snapshot before publication](../../src/Orchideskit/OrchidStore.Backup.cs#L369-L379). The six test files changed only as [approved](#m2-00a-spec-review). SQLite checks profile date format and calendar validity. Apply the existing no-future rule at photo entry so a clock change cannot prevent reopening a collection.

**Linux.** All 35 cases that failed at Red passed (6 PhotoStorageMigrationSpecs, 17 PhotoStorageRecordSpecs, 12 PhotoStorageBackupSpecs). The overlapping regression filter passed 175/175. No failures or skips. `bash scripts/scratch.sh verify` passed locked restore, diff, 39 Python tests, code health, formatting, Debug build and security. .NET passed 861/861 with no skips. Line coverage was 94.7% overall, 100% for Orchid and 98.1% for OrchidStore.

**Native checks.** Both Release builds had 0 warnings and 0 errors. Native AOT publish and isolated `--smoke-check` passed on linux-x64 and win-x64. On Linux the SDK desktop opened empty on a virtual 1280×800 dark display, ignored blank Enter and kept duplicate names in ID order 2, 1 across restart. The database reported v13 and zero photos. Minimum size and interactive use of the published builds were untested.

**Windows 11 Pro 26300.** On `573d3d1` the source and test patch matched SHA-256 `3d06f90715618e309ee6bcbfd31b37160babcbcbe15d2eebaddbe190d9f8b6fe`. All 12 file hashes matched before and after the checks. Setup and locked restore passed. Release passed 35/35 focused and 861/861 overall with no skips. Coverage was measured on Linux only.

**Orca.** Run `run_82ff406189de` used Linux main for implementation `ctx_83dbec7c7b0f`, focused checks `ctx_d34c66657100`, verification `ctx_6de8615cbe9c` and smoke `ctx_1acc217ad447`. Windows verification `ctx_203a1a6fa877` reversed the patch. Cleanup `ctx_7805350412b2` and `ctx_12df2cf1caad` identified and shut down the private compiler server. All models and efforts matched. YOLO was verified except on the final cleanup resume. All workers released. Removed the clean Windows child and kept branch `blackprowler/m200a-check-82ff`.

### M2-00a spec review

**Approved on 2026-12-29.** The collector approved [D145](#d145-photo-storage-and-recovery), all 35 cases below and the listed version updates for M2-00a. The remaining M2-00 stories cover managed files, portable backups and recovery with originals. No production code or existing tests changed.

| New cases | What to inspect |
| --- | --- |
| [6 migration cases](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoStorageMigrationSpecs.cs) | Open a [synthetic v12 collection](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoStorageData.cs) with two Vandas, a linked archived child and a removed event. Check reopening, a new write, invalid input and late failure from v11 and v12 with rollback and retry. |
| [17 record cases](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoStorageRecordSpecs.cs) | Reopen fresh and upgraded records, correct dates and verify identity, order, captions, edits and main choice. Reject invalid owners, file identities and framing. |
| [12 backup cases](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoStorageBackupSpecs.cs) | Recover old and current photo-free copies, undo replacement and reject future versions, malformed tables, bare photo references and ordinary replacement without a complete safety copy. |

**Linux at `bdc29a7`.** Baseline `bash scripts/scratch.sh` passed 826/826 with no skips. Focused Red with `FullyQualifiedName~Specs.Persistence.PhotoStorage` ran all 35 cases, 0 passed, 35 failed, 0 skipped. The [table assertion](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoStorageData.cs#L51) found no photos table in 26 cases. Four expected v13 and read v12. Two [index conflicts](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoStorageMigrationSpecs.cs#L68) and three [invalid v12 inputs](../../tests/Orchideskit.Tests/Specs/Persistence/PhotoStorageMigrationSpecs.cs#L96) raised no exception. The table and version failures establish the missing schema. Inspect the remaining assertions as soon as the migration runs, before treating the individual constraints or recovery paths as verified.

**Full Red.** `bash scripts/scratch.sh verify` passed locked restore, formatting, health, Debug build and 39 Python tests. The .NET suite had 826 passed, 35 failed and 0 skipped. Only new cases failed. Verification stopped before coverage validation and security. All 15 story briefs resolved. Green, native checks on Linux and Windows 11 and line-by-line human inspection remain open.

**Approved updates to passing tests.** Apply these during M2-00a implementation. Keep the historical v12 inputs, rollback versions, data checks and rejection behavior intact.

- Advance the expected current version from 12 to 13 in [OrchidStoreTests](../../tests/Orchideskit.Tests/OrchidStoreTests.cs#L12), [EventSessionMigrationSpecs](../../tests/Orchideskit.Tests/Specs/Persistence/EventSessionMigrationSpecs.cs#L29) (29, 108, 127), [EventRemovalMigrationSpecs](../../tests/Orchideskit.Tests/Specs/Persistence/EventRemovalMigrationSpecs.cs#L190), [PestControlMigrationSpecs](../../tests/Orchideskit.Tests/Specs/Persistence/PestControlMigrationSpecs.cs#L182), [PestControlRecoverySpecs](../../tests/Orchideskit.Tests/Specs/Persistence/PestControlRecoverySpecs.cs#L128) and [CollectionOpenSpecs](../../tests/Orchideskit.Tests/Specs/Workflows/CollectionOpenSpecs.cs#L47). Update the matching fresh-collection test name and version helper.
- Advance the unsupported-version examples from 13 to 14 in [session migration](../../tests/Orchideskit.Tests/Specs/Persistence/EventSessionMigrationSpecs.cs#L88), [removal migration](../../tests/Orchideskit.Tests/Specs/Persistence/EventRemovalMigrationSpecs.cs#L98), [Pest control recovery](../../tests/Orchideskit.Tests/Specs/Persistence/PestControlRecoverySpecs.cs#L92) and [collection opening](../../tests/Orchideskit.Tests/Specs/Workflows/CollectionOpenSpecs.cs#L70).

**Orca.** Linux main run `run_56dc2ea82ed4` used Specs `ctx_cb4a1c75249b` and `ctx_54ea41617be9`, checks `ctx_ddb61b35d6e0` and `ctx_b585cc06b6cb`. Models and efforts matched. Initial launches confirmed YOLO. Resumed launches lacked confirmation. All workers released. No disposable checkout.

### Story context retrieval review

Tooling only · `19f8c2b`. The Linux baseline passed 826 .NET and 33 Python tests. The [six approved CLI specs](../../scripts/test_brief.py#L246-L302) cover `brief.py STORY context`, selective checks and decisions, direct file links, a separate active handoff and recovery from broken references. Focused Red (`scripts.test_brief -k test_context`) affected all six methods, with 21 failures including subtests. The old CLI rejected `context`.

Green · All six new cases and all 15 [brief tests](../../scripts/test_brief.py) passed. Every live story returned a shorter brief. Mean length fell from 651 to 508 words compared with the earlier story, full checks and decision excerpts. M2-00a fell from 688 to 466 words. Linked file contents and historical evidence stay outside the brief.

Linux · `bash scripts/scratch.sh verify` passed the Debug build with warnings treated as errors, 39 Python tests and 826 .NET tests with 0 failed and 0 skipped. Line coverage was 94.7% overall, 100% for Orchid and 98.7% for OrchidStore. Formatting, health and security checks passed. The change touches developer tooling and documentation only.

## Handoff

**M2 in review.** Walk through the remaining [collector tasks](#collector-walkthrough) together using the [review evidence](#milestone-review) and `artifacts/m2-review/index.html`. Record any blockers and the collector’s sign-off decision. Keep M2 active, with D148, long Notes and the desktop gaps visible.
