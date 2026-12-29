# Milestone 2 — Orchid photo diary

**Scope and [collector walkthrough](#collector-walkthrough) approved · 2026-12-29.** [Roadmap](README.md) · [M1.5 review](01.5-desktop-experience.md#milestone-review) · [Decision log](#decision-log) · [Handoff](#handoff)

The collector wants to look back through one orchid’s photos to see how it looked at a particular time. What did the roots look like at the last repotting? How many flowers opened last spring? She can choose files from her computer, including downloads from Google Photos (D111).

## Scope

Each orchid has two albums (D112–D116).

- **Profile photos.** Add pictures directly from disk without recording an event. Suggest the capture date from EXIF when available and let the collector specify the date. The first profile photo becomes the main photo automatically. Choose another at any time with **Set as main photo**. The profile and [sidebar thumbnail](#sidebar-thumbnails) show the same choice ([M2-01](#m2-01-add-photos-to-an-orchid-profile)).
- **Event photos.** Attach photos while recording an event or add them later from History. Photos are optional and take their date from the event. Group pictures by the specific event, even when two events have the same date and type ([M2-02](#m2-02-manage-event-photos)).

The collector can [remove a mistaken upload](#removing-a-photo) from either album, replace a picture, move it to the correct event, or [crop and rotate it](#m2-03-crop-and-rotate-photos).

**[Photo diary](#m2-04-browse-an-orchids-photo-diary).** Browse by date and view one photo at a time in the workspace or full screen. Zoom in, pan across the picture and fit it back to the window using the keyboard or pointer (D134, D137). [M1-13](#m1-13-keep-bloom-photos) keeps each flowering’s pictures with its Bloom. A dedicated comparison view is outside M2 (D123).

**Divisions.** A new child orchid starts with two empty albums and the sprout in the sidebar. The mother keeps her photos, including any attached to the Division event. Follow the existing [Mother link](01.5-desktop-experience.md#m15-09-follow-divisions-and-add-children) to see her diary.

**Later idea.** A future [PDF plant passport](README.md#later-ideas) could include photos from the plant’s Profile photos album. Passport design and PDF export are outside M2.

Show an [optimized copy](#originals-and-optimized-copies) first in both albums and on the profile. **Open original** shows the full-resolution image on request. The collector can [include photos in a backup](#backup-choices-and-safeguards) to recover both albums, originals, edits and the main photo choice without access to the downloads.

Keep [B — Workspace](../design/README.md#desktop-direction) as the default. Follow the [M2 photo diary design](../design/README.md#m2-photo-diary) for photos. A plant without photos still has a complete profile and History.

### Adding photos

Choose one or more JPEG, PNG or WebP files from disk (D130). In either album, identify any unreadable files by name. Let the collector continue with the valid selection or cancel. If none are readable, explain how to choose other files. Keep an event draft intact throughout (D131).

Warn before adding an identical picture to the same album on the same orchid. Let the collector skip it or add it anyway. Different pictures can share a filename (D132).

Each picture can have a short caption of its own. For example, two photos of one Repotting might say “Roots before trimming” and “New roots near the crown”. Changing a caption leaves the event note alone (D133).

### Sidebar thumbnails

**Approved · B (D118).** Show the main profile photo beside the orchid’s name so the collector can distinguish plants with the same name. The [desktop row design](../design/README.md#m2-sidebar-thumbnails) reserves a 32 DIP square for the thumbnail or sprout. Keep IDs aligned and the minimum row height at 40 DIPs. Let long names wrap as the sidebar narrows.

[Open the offline comparison](../design/sketches/m2-sidebar.html) or [view both options](../design/sketches/m2-sidebar.png). Choose **B only** and switch between Vanda Blue #124 and #123. Try **Narrow list** with the long Cattleya name. The sketch uses fictional plants.

### Removing a photo

**Remove photo** asks for confirmation in both albums (D124). Identify the picture and orchid, explain that removal cannot be undone in the diary and offer **Cancel** and **Remove**. On confirmation, delete the app’s stored original, optimized copy and edits for that picture. Leave the file the collector selected on disk, other photos and existing backups untouched. There is no photo trash or Undo.

When the main photo is removed, choose the next picture in **Profile photos** in diary order. Wrap to the first picture if the removed one was last. With May, April and March in view, removing April as the main photo selects March. Removing March next selects May. Update the profile and sidebar together. If no profile photos remain, show the sprout in both places, even if the orchid has event photos (D125, D128).

Removing a photo leaves the event intact. Removing a whole event through [Activity](01.5-desktop-experience.md#d98-recoverable-event-removal) remains reversible. Restoring it brings back the pictures still attached when it was removed.

## Photo diary design

[Open the offline sketch](../design/sketches/m2-photo-diary.html) to try the profile, import review, diary and shared event at both window sizes. The [desktop guide](../design/README.md#m2-photo-diary) explains what the sketch simulates. The optional gallery grid remains a design exploration.

On the orchid profile, place **Add photos** near **Edit profile**. Open the file picker directly for Profile photos. Show the main picture in a large square beside the plant name and ID when space permits. Keep the sprout compact on an empty profile (D136). **View photos** opens the two albums. In History, **Add photos** targets that row’s event. Once photos exist, **2 photos** opens that event in Event photos.

### History and diary entries

**Approved · All below the note (D135).** Show every square preview below the History note, wrapping onto more rows as needed. When there’s no note, place the pictures directly under the event type and date. Selecting a preview opens that exact picture in the diary.

Use the [History text styles](../../src/Orchideskit/TimelineRow.axaml#L52-L61) in the diary’s event list and photo heading. Show the date in smaller, muted text beside the event type. Put the note on its own line in regular body text so it distinguishes events with the same type and date.

**New events.** Offer **Add photos** in the event editor. Show the selected pictures with the draft so the collector can check them before saving. For a [multi-orchid session](01.5-desktop-experience.md#m15-11-record-one-session-for-several-orchids), show each plant’s name and ID beside its own photo selection. Never automatically attach one plant’s photos to the whole group.

### Diary layout

Open **2 photos** on a Repotting in History. Show that event in **Event photos** with the orchid’s name and ID still visible. Keep the collection list alongside the diary. Place the dated list beside the viewer at regular width and below it at narrow width. Wrap the controls as needed and keep the selected entry in view.

Use the left and right arrows to step through the selected event’s photos. Show the position, such as **2 of 6**, and the current picture’s caption if present. In full screen, keep navigation within the same event. Exit to the same picture and restore focus to the full-screen control (D137).

Use **−** and **+** to zoom. Pan to inspect details. **Fit to window** resets zoom and pan and centers the whole picture without stretching it. The read-only indicator between the zoom controls shows **Fit** or the current zoom percentage.

**Open original** loads the full-resolution, unedited copy in the same viewer. **Back to preview** restores the edited picture and list position. Closing the diary returns focus to the action that opened it, with the same search, orchid and History position.

**Event corrections.** Correct a Bloom to Repotting ([M1.5 D39](01.5-desktop-experience.md#decision-log)). Its photos follow the event to Repotting. The profile album and main photo stay the same.

### Photo dates

| Album | Date shown | Example |
| --- | --- | --- |
| Profile photos | Suggest the EXIF capture date for each file. Let the collector correct it, enter it manually or leave it unknown. | A downloaded photo taken in May 2025 keeps the chosen date even after a crop or rotation. |
| Event photos | Show the current event date, including its precision. Correct it on the event. | A photo taken on 14 May attached to **Bloom · 12 May** shows 12 May. Move it to a Bloom dated **June 2025** and it shows June 2025. |

For an unknown event date, show **Date unknown** even when the file has a capture date. Importing a photo never changes the event date. Avoid using the download date or file modification time as the capture date.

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

Keep the two versions in separate folders (D117). The proposed layout below uses the [collection data directory](../../src/Orchideskit/App.axaml.cs#L95-L113) for both albums.

| Location | Purpose |
| --- | --- |
| `Photos/Originals/` | Copy the selected file unchanged. Keep it even if the collector deletes the download. Use it for **Open original** and rebuilding previews. |
| `Photos/Optimized/` | Keep a reusable preview with the saved crop and rotation applied. Rebuild a missing or outdated preview from the original and saved edits. |
| `collection.db` | Track photo identity, album, orchid, event when applicable, date rules, caption, main photo choice and edits. Files with the same name must stay distinct. |

**Resize proposal.** Try a maximum long edge of 2,048 pixels, preserve proportions and never enlarge small images. Generate previews in the background on import and after edits. Reuse them when browsing. Measure processing time, peak memory, disk use and responsiveness with representative phone photos on Linux and Windows 11 before settling on a size. If processing a batch is too costly, prioritize visible photos and defer the rest.

### Backup choices and safeguards

**Decided (D127).** In **More → Back up**, let the collector choose whether to include original photos in the portable backup. Today [Back up](../../src/Orchideskit/OrchidStore.Backup.cs#L306-L309) and the [safety copy](../../src/Orchideskit/OrchidStore.Backup.cs#L250-L256) copy SQLite alone.

**Agreed safeguards (D129).** Start each manual backup with **Include photos** checked. If the collector clears it, explain “This backup will save your collection and history. You won’t be able to restore your photos from it.” Identify the choice on completion and again before recovery. Making either backup leaves the live diary unchanged.

| Manual backup | Recovery result |
| --- | --- |
| With photos | Recover the database and all its originals together, including archived plants and photos needed to restore removed events. Rebuild previews from saved edits. If a required original is missing, report the failure and offer a retry. Never silently switch to a backup without photos. |
| Without photos | Recover the plants and history with empty albums and no main photo. Warn before replacing a collection that has photos. Never reuse pictures from the previous collection, even for matching IDs. |

Keep the existing [recovery routes](../../README.md#back-up-and-recover) for older photo-free `.db` backups and damaged collections. Keep automatic safety copies independent of the manual choice. Before replacing a working collection, verify that its safety copy can restore the previous records **and** photos. Stop if that fails. At damaged startup, preserve the damaged database and associated files together for possible repair. Only a verified safety copy offers undo.

**In the Tier 3 proposal that opens [M2-00a](#m2-00a-store-photo-identities-and-upgrade-collections)**, address how to distinguish an intentional omission from a damaged backup, validate originals, upgrade existing collections and complete or roll back an interrupted replacement of both records and files.

## Backlog

**15 stories.** The four group rows preserve the original IDs and links. Work through the individual stories in dependency order. Use the viewer in M2-04b to check crops in M2-03. Finish with M1-13 across both albums.

| Story | State | Needs |
| --- | --- | --- |
| [M2-00 Keep and recover original photos](#m2-00-keep-and-recover-original-photos) | Group | M2-00a–M2-00d |
| [M2-00a Store photo identities and upgrade collections](#m2-00a-store-photo-identities-and-upgrade-collections) | Ready | [M1.5-04](01.5-desktop-experience.md#m15-04-back-up-and-recover-from-more) |
| [M2-00b Import originals and rebuild previews](#m2-00b-import-originals-and-rebuild-previews) | Backlog | M2-00a |
| [M2-00c Create and validate backups](#m2-00c-create-and-validate-backups) | Backlog | M2-00b |
| [M2-00d Recover records and photos together](#m2-00d-recover-records-and-photos-together) | Backlog | M2-00c |
| [M2-01 Add photos to an orchid profile](#m2-01-add-photos-to-an-orchid-profile) | Group | M2-01a–M2-01c |
| [M2-01a Add and date profile photos](#m2-01a-add-and-date-profile-photos) | Backlog | M2-00d, [M1.5-01](01.5-desktop-experience.md#m15-01-browse-without-leaving-the-list) |
| [M2-01b Choose and remove the main photo](#m2-01b-choose-and-remove-the-main-photo) | Backlog | M2-01a |
| [M2-01c Show sidebar thumbnails](#m2-01c-show-sidebar-thumbnails) | Backlog | M2-01b |
| [M2-02 Manage event photos](#m2-02-manage-event-photos) | Group | M2-02a–M2-02c |
| [M2-02a Attach photos in the editor and History](#m2-02a-attach-photos-in-the-editor-and-history) | Backlog | M2-01c, [M1.5-08](01.5-desktop-experience.md#m15-08-correct-one-event) |
| [M2-02b Correct event photos](#m2-02b-correct-event-photos) | Backlog | M2-02a, [M1.5-15](01.5-desktop-experience.md#m15-15-remove-and-restore-one-event) |
| [M2-02c Keep photos separate across sessions and divisions](#m2-02c-keep-photos-separate-across-sessions-and-divisions) | Backlog | M2-02a, [M1.5-11](01.5-desktop-experience.md#m15-11-record-one-session-for-several-orchids), [M1.5-09](01.5-desktop-experience.md#m15-09-follow-divisions-and-add-children) |
| [M2-04 Browse an orchid’s photo diary](#m2-04-browse-an-orchids-photo-diary) | Group | M2-04a–M2-04c |
| [M2-04a Browse both albums by date](#m2-04a-browse-both-albums-by-date) | Backlog | M2-02b, M2-02c |
| [M2-04b Inspect previews and originals](#m2-04b-inspect-previews-and-originals) | Backlog | M2-04a |
| [M2-04c View full screen and return to History](#m2-04c-view-full-screen-and-return-to-history) | Backlog | M2-04b |
| [M2-03 Crop and rotate photos](#m2-03-crop-and-rotate-photos) | Backlog | M2-04b |
| [M1-13 Keep bloom photos](#m1-13-keep-bloom-photos) | Backlog | M2-03, M2-04c, [M1-12](01-collection-management.md#m1-12-record-plant-history) |

## Stories and acceptance checks

Keep the [original photo story](01-collection-management.md#m1-13-keep-bloom-photos) under its existing ID. The following checks apply to both entry points.

- C01 Use a [backup with photos](#backup-choices-and-safeguards) for photo recovery checks unless the check explicitly calls for a backup without photos.
- C02 Identify the orchid by ID. For an event photo, also identify the exact event on that orchid. Follow the [photo date rules](#photo-dates) and keep partial and unknown event dates intact ([M1 D23](01-collection-management.md#decision-log)).
- C03 In both albums, [select several files](#adding-photos) including an unreadable one. Identify the problem file. Cancel once, then continue with the valid files and verify each is saved once. With no valid files, keep the draft and collection unchanged.
- C04 Select the same original under a different name in the same album. Verify the warning, try skipping it and then allow a second copy. Different files sharing a name must not trigger the warning. Check that the other album and a same-name orchid are independent.
- C05 Leave one photo uncaptioned. Add, edit and clear a caption on another. Verify the change after reopening and check that other captions, dates, profile notes and event notes stay unchanged.
- C06 Keep keyboard and pointer access in both themes at [720×600 and 1280×800](../design/README.md#desktop-window-sizing), including larger text. Check focus and reading position on return.
- C07 On cancellation or failed save, leave the collection unchanged. Explain how to retry. If only the display refresh fails after a save, reload without adding a second copy ([M1.5 D40](01.5-desktop-experience.md#decision-log)).
- C08 In each album, try [Remove photo](#removing-a-photo). Cancel once, then confirm. Reopen and check the photo is gone from the album and diary, with no entry in Recently removed. Preserve other pictures, the source file on disk and any underlying event, even when removing its last picture.

### M2-00 Keep and recover original photos

Start with one Tier 3 proposal for storage and recovery. Verify each story separately, using prepared collections for features whose screens come later. Repeat the visible recovery checks with the finished albums in [M1-13](#m1-13-keep-bloom-photos).

#### M2-00a Store photo identities and upgrade collections

Decisions D113, D116, D117, D124, D127, D129, D130, D133. Begin with the [backup safeguards](#backup-choices-and-safeguards) and [storage layout](#originals-and-optimized-copies). Cover migration and rollback here. M2-00b through M2-00d exercise import, backup and recovery.

Checks C02.

References [Migrations](../../src/Orchideskit/OrchidStore.Migrations.cs), [Upgrade specs](../../tests/Orchideskit.Tests/Specs/Persistence/PestControlMigrationSpecs.cs).

- [ ] Upgrade a collection without photos. Check active and archived orchids, History and Recently removed. Start with empty albums and keep older backup files unchanged.
- [ ] In a fresh collection and an upgraded one, reopen prepared photo records for two same-name orchids and two same-date events. Verify each photo’s identity, album, orchid ID and applicable event ID. Check dates, captions, main picture and saved edits.
- [ ] Interrupt the upgrade. Reopen the previous collection intact, then retry and verify the same records without duplicates.

#### M2-00b Import originals and rebuild previews

Decisions D117, D130, D133. Use local files and prepared records. Check the [resize proposal](#originals-and-optimized-copies) on both platforms before choosing a preview size.

Checks C02, C07.

References [Data directory](../../src/Orchideskit/App.axaml.cs), [File boundary specs](../../tests/Orchideskit.Tests/Specs/Persistence/FilesystemAndPlacementBoundarySpecs.cs).

- [ ] Import JPEG, PNG and WebP on Linux and Windows 11. Reopen offline and check each original, preview and caption. Repeat after recovery in M2-00d.
- [ ] Import two different files with the same name. Remove the downloads and reopen offline. Each photo has its own unchanged original and a separate optimized copy.
- [ ] Reuse an existing preview. Lose a preview and rebuild it without reimporting. If resizing fails, keep the original available and offer a retry. If the original is missing, report that clearly and never present the preview as the original.
- [ ] Interrupt import, including a full disk. Reopen with a consistent collection and a usable previous backup. Retry without duplicates.

#### M2-00c Create and validate backups

Decisions D117, D124, D127, D129. Use [More → Back up](#backup-choices-and-safeguards) with prepared records for both albums, an archived plant and a removed event.

Checks C01, C02, C06, C07.

References [Backup store](../../src/Orchideskit/OrchidStore.Backup.cs), [Backup specs](../../tests/Orchideskit.Tests/Specs/Persistence/BackupRecoveryEdgeCaseSpecs.cs).

- [ ] Include photos by default. Verify the backup contains all required originals byte for byte, including those for the archived plant and removed event. Check the completion message and unchanged live diary.
- [ ] Make a backup without photos. Check the warning, completion message and unchanged live diary. Start another backup and check that **Include photos** is selected again.
- [ ] Distinguish a deliberate omission from damage. A missing required original must never produce a successful full backup. Report the failure and offer a retry.
- [ ] Interrupt backup, including a full disk. Reopen with a consistent collection and a usable previous backup. Retry without duplicates.

#### M2-00d Recover records and photos together

Decisions D117, D127, D129, D130, D133. Use [More → Recover](#backup-choices-and-safeguards) on prepared collections with both albums, main choices, edits and matching IDs. Verify stored state and files here. M1-13 repeats the checks on screen, including sprouts and stale thumbnails.

Checks C01, C02, C06, C07.

References [Recovery UI](../../src/Orchideskit/MainWindow.BackupRecovery.cs), [Backup store](../../src/Orchideskit/OrchidStore.Backup.cs), [Recovery specs](../../tests/Orchideskit.Tests/Specs/Workflows/BackupAndRecoveryWorkflowSpecs.cs).

- [ ] Recover JPEG, PNG and WebP on a second computer without downloads or previews. Verify each original byte for byte, rebuild previews and check associations, edits and captions offline.
- [ ] Open the intentional photo-free backup over a collection with photos. Check the warning and cancel once. Confirm on retry. Verify plants and history, empty albums and no main picture. Recover the automatic safety copy and verify both albums, edits and main pictures return.
- [ ] Back up from **More** with an archived orchid and a removed event. Recover offline, restore the event and verify its original pictures. Check the archived orchid’s main photo.
- [ ] Recover an older photo-free backup over a collection with matching IDs. Verify empty albums and no references to previous pictures. Use **More → Recover** on the displayed safety copy to bring the previous records, originals, edits and main photos back together.
- [ ] Cancel replacement, then try an incomplete backup and a failed safety copy. Keep the current collection intact. Interrupt replacement, including a full disk. Reopen and verify a consistent collection and a usable previous backup. Retry without duplicates.
- [ ] Exercise [damaged startup recovery](../../README.md#back-up-and-recover). Reject an invalid backup before replacing anything. Recover a valid one and verify that the damaged database and its photos remain available separately for repair.

### M2-01 Add photos to an orchid profile

Start on the profile. Check the main picture there before exercising the same choice in the sidebar.

#### M2-01a Add and date profile photos

Decisions D111, D112, D113, D116, D117, D131, D132, D133. Apply the shared checks for [file selection, duplicates and captions](#adding-photos) to Profile photos.

Checks C02, C03, C04, C05, C06, C07.

References [Diary design](../design/README.md#m2-photo-diary), [Profile](../../src/Orchideskit/MainWindow.Profile.cs), [Profile specs](../../tests/Orchideskit.Tests/Specs/Workflows/ProfileEditWorkflowSpecs.cs).

- [ ] Start with two same-name orchids and no events. Choose a file from disk on one profile. Reopen offline without the source file. Only that orchid shows the photo and both histories remain empty.
- [ ] Accept an EXIF capture date, override another and manually date a picture with no usable EXIF. Leave a fourth undated. After reopening, each photo shows the chosen date or **Date unknown**.
- [ ] Add a second photo after recording a Bloom. The first photo remains available and neither profile photo is automatically attached to the Bloom.
- [ ] Cancel the picker and try an unreadable file. Neither attempt changes the collection or the source files. Retry with a valid file.

#### M2-01b Choose and remove the main photo

Decisions D113, D119, D121, D124, D125, D128, D136. Check [removal](#removing-a-photo) on the profile, including a photo with prepared edits. M2-01c repeats the selection and fallback checks with the sidebar visible.

Checks C01, C02, C06, C07, C08.

References [Diary design](../design/README.md#m2-photo-diary), [Profile heading](../../src/Orchideskit/ProfileTitle.axaml), [Layout specs](../../tests/Orchideskit.Tests/Specs/Workflows/ProfileWidthSpecs.cs).

- [ ] The first profile photo becomes the main photo automatically. Adding more pictures leaves the current choice in place.
- [ ] Choose the second picture as the main photo. Switch orchids, return and reopen. Only this orchid shows that picture as its main photo. Choose the first instead. Both pictures remain in Profile photos.
- [ ] With May, April and March in diary order, cancel removal of the main photo in April. Confirm on retry. Verify March after restart, then May when March is removed, then the sprout when the album is empty.
- [ ] After confirmed photo removal, verify the stored original, preview and edits are gone. Recover a new backup and verify they stay gone. Earlier backups remain unchanged.
- [ ] Archive the orchid, back up and recover without the original files. The archived profile retains its photos and main photo choice. Restoring the orchid preserves both.

#### M2-01c Show sidebar thumbnails

Decisions D118, D119, D125, D128, D136. Use a prepared event photo until M2-02a supports attachments. Check the [sidebar design](#sidebar-thumbnails) as previews load.

Checks C02, C06.

References [Row design](../design/README.md#m2-sidebar-thumbnails), [Rows](../../src/Orchideskit/OrchidResults.axaml), [Selection specs](../../tests/Orchideskit.Tests/Specs/Workflows/OrchidSelectionWorkflowSpecs.cs).

- [ ] Add an event photo first. The sidebar still shows the sprout. Add the first profile photo and verify it becomes the main photo automatically. Adding more pictures leaves the current choice in place.
- [ ] Give two same-name orchids different main photos. Change one and verify that only its profile and sidebar thumbnail update, including after restart. An orchid without a main photo shows the sprout even if it has event photos.
- [ ] Add profile photos out of date order. With May, April and March displayed and April set as main, cancel removal and keep April. Confirm removal and verify March on the profile and sidebar after restart. Remove March to wrap to May, then May to see both sprouts. Removing a different picture never changes the main photo.
- [ ] Check [option B](#sidebar-thumbnails) at regular width, at the 240 DIP minimum and back. Keep the 40 DIP minimum row height, wrap long names and keep IDs aligned. Verify a single accessible name with plant name and ID, visible selection and distinct keyboard focus. Clicking the image selects the row.
- [ ] Filter, scroll and switch #124 → #123 → #124 while previews load. Verify each photo stays with its own ID, the list keeps its position and Enter still focuses the profile heading.

### M2-02 Manage event photos

Attach photos to individual events before testing corrections, sessions and family links.

#### M2-02a Attach photos in the editor and History

Decisions D112, D113, D114, D116, D126, D131, D132, D133, D135, D136. Apply the shared checks for [file selection, duplicates and captions](#adding-photos) to Event photos. Show the selected pictures in the draft and follow the [History layout](#history-and-diary-entries).

Checks C02, C03, C04, C05, C06, C07.

References [Diary design](../design/README.md#m2-photo-diary), [Editor](../../src/Orchideskit/EventWindow.axaml), [History row](../../src/Orchideskit/TimelineRow.axaml), [History specs](../../tests/Orchideskit.Tests/Specs/Workflows/HistoryAndDivisionWorkflowSpecs.cs).

- [ ] Attach photos to Bloom, Repotting, Division, General note, Fertilizing and Pest control. Verify each set under its event in Event photos and from the corresponding History row. Leave automatic archive and restoration entries read-only.
- [ ] Give two Blooms the same date and distinct notes. Add six pictures to the first. Verify that every preview wraps below its own note at narrow width, then widen again. Also check a photo on an event with no note.
- [ ] Save a new event with a photo. Add a second photo later from History. Reopen and verify both pictures belong to the same single event. Recording without photos still works.
- [ ] Cancel the picker and keep the event draft intact. Cancel the draft and verify no event or photos were saved. If saving fails, keep the draft and assignments for retry without partial entries or duplicates.

#### M2-02b Correct event photos

Decisions D115, D116, D121, D124. Check [permanent photo removal](#removing-a-photo) separately from reversible event removal.

Checks C01, C02, C06, C07, C08.

References [History](../../src/Orchideskit/MainWindow.Timeline.cs), [Removal specs](../../tests/Orchideskit.Tests/Specs/Workflows/EventRemovalWorkflowSpecs.cs).

- [ ] Move a photo to the correct event on that plant. Verify only that photo moves and takes the destination date. Try a conflicting EXIF date, partial event date and unknown event date. Neither event changes date.
- [ ] Replace one photo and remove another. Cancel first, then save. Unrelated pictures and original files stay untouched. A failed replacement leaves the old picture available.
- [ ] Correct the date or event type. Photos follow the event. Permanently remove one photo, then remove and restore the event through [Activity](../design/README.md#activity-and-corrections). Only the remaining pictures return, including after backup and recovery.

#### M2-02c Keep photos separate across sessions and divisions

Decisions D113, D122, D126. Show each recipient’s name and ID beside its own selection in the [event editor](#history-and-diary-entries).

Checks C01, C02, C06, C07.

References [Event sessions](../../src/Orchideskit/OrchidStore.cs), [Session specs](../../tests/Orchideskit.Tests/Specs/Workflows/EventSessionWorkflowSpecs.cs).

- [ ] During a shared session, assign different pictures to two same-name orchids and leave a third without photos. After reopening, verify each event has exactly the pictures chosen for its orchid ID.
- [ ] Record one event for two same-name plants. Add a photo to just one entry. Only the intended event and orchid show it. Both profile albums and main photos remain unchanged.
- [ ] Give a mother profile and event photos, including one on a Division. Add two children, then another later. Each starts with empty albums and no main photo. Add a photo to just one child. Follow the family links and verify the mother and siblings are unchanged, including after backup and recovery.

### M2-04 Browse an orchid’s photo diary

As a collector, I want to find an older picture and inspect the details I remember, even if I added the file much later.

#### M2-04a Browse both albums by date

Decisions D116, D120, D122, D123, D135. Follow the [diary layout](#diary-layout) and [History text styles](#history-and-diary-entries).

Checks C02, C06.

References [Diary design](../design/README.md#m2-photo-diary), [History](../../src/Orchideskit/MainWindow.Timeline.cs), [History specs](../../tests/Orchideskit.Tests/Specs/Workflows/HistoryAndDivisionWorkflowSpecs.cs).

- [ ] With no Blooms recorded, open the selected plant’s photos. Find an older whole-plant view in Profile photos and a picture of the roots in Event photos. Keep the plant’s name and ID visible.
- [ ] Add photos out of order. Browse each album by its [photo dates](#photo-dates), newest first, with undated entries last. Keep partial dates as entered. Identify each event by its type, date and available note. Two events on the same day remain separate.
- [ ] Correct a date and find the same photo at its new position. Verify a same-name plant, mother or child never contributes pictures to this diary.
- [ ] Verify that photos removed from either album stay out of the diary.
- [ ] Enter from History. Keep the selected entry visible beside the viewer at regular width and below it at narrow width. Return to the same event, search and orchid.

#### M2-04b Inspect previews and originals

Decisions D117, D123, D133, D134, D136, D137. Use a photo with prepared edits to check [viewer controls](#diary-layout). M2-03 repeats the check with edits saved in the app.

Checks C02, C06.

References [Diary design](../design/README.md#m2-photo-diary), [Viewer sketch](../design/sketches/m2-photo-diary.html).

- [ ] Browse optimized copies. Choose **Open original** on the main photo, then return to the same album selection.
- [ ] Resize the workspace with a landscape photo, then a portrait. Keep the main picture and sidebar thumbnail square. Open the diary and verify the saved framing is unchanged.
- [ ] Try the [diary layout](#diary-layout) wide, narrow and wide again with the second picture selected. Open a detail at full resolution, then return to the same album, picture and reading position. Enter from History and return to the same event. Keep the search and selected orchid intact.
- [ ] Using only the keyboard, step between pictures, zoom in, pan to an edge, zoom out and fit the whole picture again. Check that the view recenters and the zoom indicator returns to **Fit**. Repeat by pointer. Check the caption follows the selected photo and that inspecting a detail leaves the saved crop, rotation and original untouched.

#### M2-04c View full screen and return to History

Decisions D134, D135, D137. Check [full-screen navigation](#diary-layout) on both platforms.

Checks C02, C06.

References [Diary design](../design/README.md#m2-photo-diary), [Focus restoration](../../src/Orchideskit/MainWindow.Navigation.cs), [Focus specs](../../tests/Orchideskit.Tests/Specs/AccessibilityAndLayout/EventSessionFocusSpecs.cs).

- [ ] Open the sixth History preview on the first of two same-date Blooms. Check the date, note and photo position. Enter full screen, step back and forward, and stay within that Bloom. Exit to the same picture, then close the diary and check focus on the sixth preview.
- [ ] Repeat by keyboard and pointer. Verify the caption and position follow the selected photo. Exit full screen and check focus on the full-screen control before closing the diary.
- [ ] Return to the same History position, search and selected orchid after closing the diary.

### M2-03 Crop and rotate photos

Decisions D115, D117, D136. Check the saved result in the [viewer](#m2-04b-inspect-previews-and-originals) and in both albums.

Checks C01, C02, C06, C07.

References [Diary design](../design/README.md#m2-photo-diary), [Preview storage](#originals-and-optimized-copies), [Viewer sketch](../design/sketches/m2-photo-diary.html).

- [ ] Open a phone photo with orientation metadata. Rotate and crop it. Cancel to see the previous framing. Save and reopen to verify the chosen orientation and crop in the album and viewer.
- [ ] Edit the main photo and check the profile and sidebar together. Edit a Bloom photo and check the event. In each case only the chosen picture changes. The date, main photo choice, event and original file remain intact.
- [ ] After a crop and rotation, **Open original** shows the full unedited picture. Returning shows the edited preview. Rebuilding the preview preserves those edits.
- [ ] Recover the collection without the downloads and verify the saved edits. A failed edit leaves the previous version available.

### M1-13 Keep bloom photos

Decisions D111, D112, D114, D116, D117, D120, D123, D126. Exercise the [collector walkthrough](#collector-walkthrough) with both albums. Repeat [M2-00d](#m2-00d-recover-records-and-photos-together) with the finished screens, including the archived plant and restored event.

Checks C01, C02, C06, C07.

References [History](../../src/Orchideskit/MainWindow.Timeline.cs), [History specs](../../tests/Orchideskit.Tests/Specs/Workflows/HistoryAndDivisionWorkflowSpecs.cs), [Recovery specs](../../tests/Orchideskit.Tests/Specs/Workflows/BackupAndRecoveryWorkflowSpecs.cs).

- [ ] Save a Bloom with no photo. Add a photo later, then move or delete the downloaded file. Reopen offline and verify the photo belongs to that bloom and orchid, even with two same-name plants and two same-date blooms.
- [ ] Change the photos on a saved Bloom. Cancel once and verify the previous set. Save and reopen to verify the change. General profile photos and other events keep their photos.
- [ ] Visit two Blooms on the same orchid one at a time. Each shows its own date, note and pictures with saved crops and rotations. Correct one date in History or Activity and find that Bloom again without changing the other.
- [ ] Recover the collection with its photos when the original image files are unavailable.
- [ ] Recover an older backup without photos over a different collection that reuses IDs. Verify empty albums and sprouts on the profile and sidebar, with no stale thumbnails or previous images. Recover the safety copy and find the previous photos again.
- [ ] Open the intentional photo-free backup over a collection with photos. Check the warning and cancel once. Confirm on retry. Verify plants and history, empty albums and sprouts. Recover the automatic safety copy and verify both albums, edits and main pictures return.

## Done criteria

Follow the [specification workflow](../../AGENTS.md#required-tdd-loop) for each approved story. Migration, recovery, native full-screen windowing and asynchronous UI lifecycle work are Tier 3. Require a decision proposal, approved failing specs, line-by-line human inspection and native checks on both platforms. Record verification and remaining gaps by story.

## Milestone review

Pending. Repeat the [walkthrough](#collector-walkthrough) with the collector in the native workspace. Include an older collection, a collection without photos and recovery after an interrupted operation. Run [full verification](../../README.md#full-verification) including Release before sign-off.

## Decision log

[M1 D06 and D21](01-collection-management.md#decision-log) originally placed photos and comparison in M2. D123 narrows Gallery to the diary. Decision numbering continues from [M1.5 D110](01.5-desktop-experience.md#decision-log).

| ID | Applies to | Decision and reason |
| --- | --- | --- |
| D111 | M1-13 | Selecting files downloaded from Google Photos is practical for the collector. Use a local file picker. Leave Google sign-in, cloud browsing and sync outside M2. |
| D112 | M2-01, M1-13 | Support two ways to add photos from disk. The collector can add general photos directly to an orchid profile without creating an event, or attach photos to a specific event and later change the photos on a Bloom. |
| D113 | M2-01, M2-02 | Keep two albums per orchid, **Profile photos** and **Event photos**. The collector chooses a main picture from Profile photos to represent the plant on its profile. |
| D114 | M2-02, M1-13 | Allow photos on every event the collector records, including Repotting and Pest control. Bloom comparison uses only Bloom events. |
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
| D130 | M2-00 | Support JPEG, PNG and WebP. HEIC is outside M2 because the collector does not currently use it. |
| D131 | M2-01, M2-02 | Allow [multiple files per selection](#adding-photos). Flag unreadable files and let the collector continue with valid ones or cancel. |
| D132 | M2-01, M2-02 | Warn about an identical photo in the same orchid’s album, but allow another copy. |
| D133 | M2-00, M2-01, M2-02, M2-04 | Allow a short optional caption per photo, independent of event notes. |
| D134 | M2-04 | Support zoom, pan, fit to window and keyboard navigation in the [viewer](#diary-layout) to inspect details such as roots and pests. |
| D135 | M2-02, M2-04 | The collector approved [All below the note](#history-and-diary-entries) for History. Show every preview and use the same date and note styling in History and the diary. |
| D136 | M2-01, M2-02 | Use a [large square main photo and square previews](../design/README.md#m2-photo-diary). Keep the saved crop independent of the display frame. |
| D137 | M2-04 | Use [arrow navigation and full-screen viewing](#diary-layout). Keep the selected event and photo on return. Use compact zoom controls with a read-only scale and a separate fit action. |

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

### Story context retrieval review

Tooling only · `19f8c2b`. The Linux baseline passed 826 .NET and 33 Python tests. The [six approved CLI specs](../../scripts/test_brief.py#L246-L302) cover `brief.py STORY context`, selective checks and decisions, direct file links, a separate active handoff and recovery from broken references. Focused Red (`scripts.test_brief -k test_context`) affected all six methods, with 21 failures including subtests. The old CLI rejected `context`.

Green · All six new cases and all 15 [brief tests](../../scripts/test_brief.py) passed. Every live story returned a shorter brief. Mean length fell from 651 to 508 words compared with the earlier story, full checks and decision excerpts. M2-00a fell from 688 to 466 words. Linked file contents and historical evidence stay outside the brief.

Linux · `bash scripts/scratch.sh verify` passed the Debug build with warnings treated as errors, 39 Python tests and 826 .NET tests with 0 failed and 0 skipped. Line coverage was 94.7% overall, 100% for Orchid and 98.7% for OrchidStore. Formatting, health and security checks passed. The change touches developer tooling and documentation only.

## Handoff

**M2 scope approved.** [M2-00a](#m2-00a-store-photo-identities-and-upgrade-collections) is ready. Await authorization for its Tier 3 [storage and recovery proposal](#backup-choices-and-safeguards) and failing specs. Implementation requires separate human spec approval.
