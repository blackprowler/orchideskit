# Milestone 2 — Orchid photo diary

**Planning · Scope under discussion.** [Roadmap](README.md) · [M1.5 review](01.5-desktop-experience.md#milestone-review) · [Decision log](#decision-log) · [Handoff](#handoff)

The collector wants to look back through one orchid’s photos to see how it looked at a particular time. What did the roots look like at the last repotting? How many flowers opened last spring? She can choose files from her computer, including downloads from Google Photos (D111).

## Scope

Each orchid has two albums (D112–D116).

- **Profile photos.** Add pictures directly from disk without recording an event. Suggest the capture date from EXIF when available and let the collector specify the date. The first profile photo becomes the main photo automatically. Choose another at any time with **Set as main photo**. The profile and [sidebar thumbnail](#sidebar-thumbnails) show the same choice ([M2-01](#m2-01-add-photos-to-an-orchid-profile)).
- **Event photos.** Attach photos while recording an event or add them later from History. Photos are optional and take their date from the event. Group pictures by the specific event, even when two events have the same date and type ([M2-02](#m2-02-manage-event-photos)).

The collector can [remove a mistaken upload](#removing-a-photo) from either album, replace a picture, move it to the correct event, or [crop and rotate it](#m2-03-crop-and-rotate-photos).

**[Photo diary](#m2-04-browse-an-orchids-photo-diary).** Browse by date and view one photo at a time. Open a detail at full size, then return to the same entry. [M1-13](#m1-13-keep-bloom-photos) keeps each flowering’s pictures with its Bloom. A dedicated comparison view is outside M2 (D123).

**Divisions.** A new child orchid starts with two empty albums and the sprout in the sidebar. The mother keeps her photos, including any attached to the Division event. Follow the existing [Mother link](01.5-desktop-experience.md#m15-09-follow-divisions-and-add-children) to see her diary.

**Later idea.** A future [PDF plant passport](README.md#later-ideas) could include photos from the plant’s Profile photos album. Passport design and PDF export are outside M2.

Show an [optimized copy](#originals-and-optimized-copies) first in both albums and on the profile. **Open original** shows the full-resolution image on request. Both albums, the originals, edits and main photo choice must survive backup and recovery without access to the downloads.

Keep [B — Workspace](../design/README.md#desktop-direction) as the default. Use [C — Gallery](../design/sketches/c-gallery.webp) as a reference for viewing a flowering in context. A plant without photos still has a complete profile and History.

### Sidebar thumbnails

**Approved · B (D118).** Show a 32 px thumbnail of the main profile photo beside the orchid’s name. Use a small sprout when there is no main photo. Keep IDs aligned and the minimum row height at 40 px. Let long names wrap as the sidebar narrows.

[Open the offline comparison](../design/sketches/m2-sidebar.html) or [view both options](../design/sketches/m2-sidebar.png). Choose **B only** and switch between Vanda Blue #124 and #123. Try **Narrow list** with the long Cattleya name. The sketch uses fictional plants.

### Removing a photo

**Remove photo** asks for confirmation in both albums (D124). Identify the picture and orchid, explain that removal cannot be undone in the diary and offer **Cancel** and **Remove**. On confirmation, delete the app’s stored original, optimized copy and edits for that picture. Leave the file the collector selected on disk, other photos and existing backups untouched. There is no photo trash or Undo.

If the main photo is removed, use the next available **Profile photo** on the profile and in the sidebar. If none remain, show the sprout in both places, even if the orchid has event photos (D125).

Removing a photo leaves the event intact. Removing a whole event through [Activity](01.5-desktop-experience.md#d98-recoverable-event-removal) remains reversible. Restoring it brings back the pictures still attached when it was removed.

## Design for discussion

On the orchid profile, place **Add photos** near **Edit profile**. Open the file picker directly for Profile photos. Show the chosen main picture beside the plant name and ID when space permits. **View photos** opens the two albums. In History, **Add photos** targets that row’s event. Once photos exist, **2 photos** opens that event in Event photos.

**New events.** Offer **Add photos** in the event editor. Show the selected pictures with the draft so the collector can check them before saving. For a [multi-orchid session](01.5-desktop-experience.md#m15-11-record-one-session-for-several-orchids), show each plant’s name and ID beside its own photo selection. Never automatically attach one plant’s photos to the whole group.

**Layout to try.** At 1280×800, show the selected photo beside the dated list. At 720×600, move the list below the viewer and let controls wrap. Fit the photo without stretching or cutting off details. Return to the profile or History row that opened the viewer.

**Correction to try.** Correct a Bloom to Repotting ([M1.5 D39](01.5-desktop-experience.md#decision-log)). Its photos follow the event to Repotting. Check that the profile album and main photo stay the same.

### Photo dates

| Album | Date shown | Example |
| --- | --- | --- |
| Profile photos | Suggest the EXIF capture date for each file. Let the collector correct it, enter it manually or leave it unknown. | A downloaded photo taken in May 2025 keeps the chosen date even after a crop or rotation. |
| Event photos | Show the current event date, including its precision. Correct it on the event. | A photo taken on 14 May attached to **Bloom · 12 May** shows 12 May. Move it to a Bloom dated **June 2025** and it shows June 2025. |

For an unknown event date, show **Date unknown** even when the file has a capture date. Importing a photo never changes the event date. Avoid using the download date or file modification time as the capture date.

## Proposed collector walkthrough

Use the two fictional **Vanda Blue** plants from sketch C. Find the chipped pot (#124) and keep #123 in the search results throughout.

1. Add a picture of the chipped pot. Check that it appears on the profile and in the sidebar automatically. Add a whole-plant picture and choose **Set as main photo**. Check one suggested date and enter the other manually.
2. Record last year’s Repotting with a root picture. Later, open the saved event in History and add another picture. Remove a mistaken upload, cancelling once before confirming. Reopen the diary, find the repotting and inspect the roots with **Open original**. Return to the same entry.
3. Add two Blooms. For **12 May 2026**, choose a close-up taken on 14 May. Check the plant ID and the 12 May event date. Rotate the close-up and crop it to the flower. Browse back to **21 May 2025** and check how many flowers were open.
4. Correct the 2026 event date. Find the photo at its new date. Add a child from a Division on #124 and check the child’s empty diary. Check #123 for unintended changes.
5. Back up, remove access to the downloads and recover into a fresh collection. Verify the main picture, both albums, the corrected date and the separate child diary offline. Open the unedited flower and return to the saved crop.

## Originals and optimized copies

Keep the two versions in separate folders (D117). The proposed layout below uses the [collection data directory](../../src/Orchideskit/App.axaml.cs#L95-L113) for both albums.

| Location | Purpose |
| --- | --- |
| `Photos/Originals/` | Copy the selected file unchanged. Keep it even if the collector deletes the download. Use it for **Open original** and rebuilding previews. |
| `Photos/Optimized/` | Keep a reusable preview with the saved crop and rotation applied. Rebuild a missing or outdated preview from the original and saved edits. |
| `collection.db` | Track photo identity, album, orchid, event when applicable, date rules, main photo choice and edits. Files with the same name must stay distinct. |

**Resize proposal.** Try a maximum long edge of 2,048 pixels, preserve proportions and never enlarge small images. Generate previews in the background on import and after edits. Reuse them when browsing. Measure processing time, peak memory, disk use and responsiveness with representative phone photos on Linux and Windows 11 before settling on a size. If processing a batch is too costly, prioritize visible photos and defer the rest.

**Backup proposal.** Today [Back up](../../src/Orchideskit/OrchidStore.Backup.cs#L306-L309) copies SQLite alone, including when making a [safety copy](../../src/Orchideskit/OrchidStore.Backup.cs#L250-L256). That would omit the originals. Keep one portable backup containing a consistent database snapshot and its originals. Rebuild previews after recovery, including after undoing a replacement. Preserve recovery of older `.db` files. The backup format and how to replace the database and photos together still need a Tier 3 proposal.

## Backlog

| Story | State | Needs |
| --- | --- | --- |
| [M2-00 Keep and recover original photos](#m2-00-keep-and-recover-original-photos) | Proposed | [M1.5-04](01.5-desktop-experience.md#m15-04-back-up-and-recover-from-more) |
| [M2-01 Add photos to an orchid profile](#m2-01-add-photos-to-an-orchid-profile) | Proposed | M2-00, [M1.5-01](01.5-desktop-experience.md#m15-01-browse-without-leaving-the-list) |
| [M2-02 Manage event photos](#m2-02-manage-event-photos) | Proposed | [M1.5-08](01.5-desktop-experience.md#m15-08-correct-one-event), [M1.5-11](01.5-desktop-experience.md#m15-11-record-one-session-for-several-orchids), M2-01 |
| [M2-03 Crop and rotate photos](#m2-03-crop-and-rotate-photos) | Proposed | M2-01, M2-02 |
| [M2-04 Browse an orchid’s photo diary](#m2-04-browse-an-orchids-photo-diary) | Proposed | M2-01, M2-02 |
| [M1-13 Keep bloom photos](#m1-13-keep-bloom-photos) | Backlog | [M1-12](01-collection-management.md#m1-12-record-plant-history), M2-03, M2-04 |

## Stories and acceptance checks

Keep the [original photo story](01-collection-management.md#m1-13-keep-bloom-photos) under its existing ID. The following checks apply to both entry points.

- Identify the orchid by ID. For an event photo, also identify the exact event on that orchid. Follow the [photo date rules](#photo-dates) and keep partial and unknown event dates intact ([M1 D23](01-collection-management.md#decision-log)).
- Keep keyboard and pointer access in both themes at [720×600 and 1280×800](../design/README.md#desktop-window-sizing), including larger text. Check focus and reading position on return.
- On cancellation or failed save, leave the collection unchanged. Explain how to retry. If only the display refresh fails after a save, reload without adding a second copy ([M1.5 D40](01.5-desktop-experience.md#decision-log)).
- In each album, try [Remove photo](#removing-a-photo). Cancel once, then confirm. Reopen and check the photo is gone from the album and diary, with no entry in Recently removed. Preserve other pictures, the source file on disk and any underlying event, even when removing its last picture.

### M2-00 Keep and recover original photos

- [ ] Import two different files with the same name. Remove the downloads and reopen offline. Each photo has its own unchanged original and a separate optimized copy.
- [ ] Reuse an existing preview. Lose a preview and rebuild it without reimporting. If resizing fails, keep the original available and offer a retry. If the original is missing, report that clearly and never present the preview as the original.
- [ ] Recover on a second computer without the downloads or previews. Verify each original byte for byte, regenerate previews and check the photo associations and edits.
- [ ] After confirmed photo removal, verify the stored original, preview and edits are gone. Recover a new backup and verify they stay gone. Earlier backups remain unchanged.
- [ ] Interrupt import, backup and replacement, including a full disk. Preserve the previous usable collection and backup. Never mix one collection’s records with another’s photos. Check [safety copies and damaged collection recovery](../../README.md#back-up-and-recover) as well as older backups.

### M2-01 Add photos to an orchid profile

- [ ] Start with two same-name orchids and no events. Choose a file from disk on one profile. Reopen offline without the source file. Only that orchid shows the photo and both histories remain empty.
- [ ] Add an event photo first. The sidebar still shows the sprout. Add the first profile photo and verify it becomes the main photo automatically. Adding more pictures leaves the current choice in place.
- [ ] Accept an EXIF capture date, override another and manually date a picture with no usable EXIF. Leave a fourth undated. After reopening, each photo shows the chosen date or **Date unknown**.
- [ ] Add a second photo after recording a Bloom. The first photo remains available and neither profile photo is automatically attached to the Bloom.
- [ ] Choose the second picture as the main photo. Switch orchids, return and reopen. Only this orchid shows that picture as its main photo. Choose the first instead. Both pictures remain in Profile photos.
- [ ] Give two same-name orchids different main photos. Change one and verify that only its profile and sidebar thumbnail update, including after restart. An orchid without a main photo shows the sprout even if it has event photos.
- [ ] Cancel removal of the main picture. The choice stays unchanged. Confirm removal and verify the next available profile photo appears in both places after restart. Remove the last profile photo and verify both show the sprout. Removing a different picture never changes the main photo.
- [ ] Check [option B](#sidebar-thumbnails) at regular and narrow list widths. Keep the 40 px minimum row height, wrap long names and keep IDs aligned and readable. Selection and keyboard focus remain visible.
- [ ] Browse optimized copies. Choose **Open original** on the main photo, then return to the same album selection.
- [ ] Cancel the picker and try an unreadable file. Neither attempt changes the collection or the source files. Retry with a valid file.
- [ ] Archive the orchid, back up and recover without the original files. The archived profile retains its photos and main photo choice. Restoring the orchid preserves both.

### M2-02 Manage event photos

- [ ] Attach photos to Bloom, Repotting, Division, General note, Fertilizing and Pest control. Verify each set under its event in Event photos and from the corresponding History row. Leave automatic archive and restoration entries read-only.
- [ ] Save a new event with a photo. Add a second photo later from History. Reopen and verify both pictures belong to the same single event. Recording without photos still works.
- [ ] Cancel the picker and keep the event draft intact. Cancel the draft and verify no event or photos were saved. If saving fails, keep the draft and assignments for retry without partial entries or duplicates.
- [ ] During a shared session, assign different pictures to two same-name orchids and leave a third without photos. After reopening, verify each event has exactly the pictures chosen for its orchid ID.
- [ ] Record one event for two same-name plants. Add a photo to just one entry. Only the intended event and orchid show it. Both profile albums and main photos remain unchanged.
- [ ] Give a mother profile and event photos, including one on a Division. Add two children, then another later. Each starts with empty albums and no main photo. Add a photo to just one child. Follow the family links and verify the mother and siblings are unchanged, including after backup and recovery.
- [ ] Move a photo to the correct event on that plant. Verify only that photo moves and takes the destination date. Try a conflicting EXIF date, partial event date and unknown event date. Neither event changes date.
- [ ] Replace one photo and remove another. Cancel first, then save. Unrelated pictures and original files stay untouched. A failed replacement leaves the old picture available.
- [ ] Correct the date or event type. Photos follow the event. Permanently remove one photo, then remove and restore the event through [Activity](../design/README.md#activity-and-corrections). Only the remaining pictures return, including after backup and recovery.

### M2-03 Crop and rotate photos

- [ ] Open a phone photo with orientation metadata. Rotate and crop it. Cancel to see the previous framing. Save and reopen to verify the chosen orientation and crop in the album and viewer.
- [ ] Edit the main photo and check the profile. Edit a Bloom photo and check the event. In each case only the chosen picture changes. The date, main photo choice, event and original file remain intact.
- [ ] After a crop and rotation, **Open original** shows the full unedited picture. Returning shows the edited preview. Rebuilding the preview preserves those edits.
- [ ] Recover the collection without the downloads and verify the saved edits. A failed edit leaves the previous version available.

### M2-04 Browse an orchid’s photo diary

As a collector, I want to find an older picture and inspect the details I remember, even if I added the file much later.

- [ ] With no Blooms recorded, open the selected plant’s photos. Find an older whole-plant view in Profile photos and a picture of the roots in Event photos. Keep the plant’s name and ID visible.
- [ ] Add photos out of order. Browse each album by its [photo dates](#photo-dates), newest first, with undated entries last. Keep partial dates as entered. Identify each event by its type, date and available note. Two events on the same day remain separate.
- [ ] Open a detail at full resolution, then return to the same album, picture and reading position. Enter from History and return to the same event. Keep the search and selected orchid intact.
- [ ] Correct a date and find the same photo at its new position. Verify a same-name plant, mother or child never contributes pictures to this diary.

### M1-13 Keep bloom photos

- [ ] Save a Bloom with no photo. Add a photo later, then move or delete the downloaded file. Reopen offline and verify the photo belongs to that bloom and orchid, even with two same-name plants and two same-date blooms.
- [ ] Change the photos on a saved Bloom. Cancel once and verify the previous set. Save and reopen to verify the change. General profile photos and other events keep their photos.
- [ ] Visit two Blooms on the same orchid one at a time. Each shows its own date, note and pictures with saved crops and rotations. Correct one date in History or Activity and find that Bloom again without changing the other.
- [ ] Recover the collection with its photos when the original image files are unavailable.
- [ ] Recover an older backup without photos over a different collection that reuses IDs. No previous image appears. Recover the safety copy and find the previous photos again.

## Done criteria

Follow the [specification workflow](../../AGENTS.md#required-tdd-loop) for each approved story. Migration, recovery and asynchronous UI lifecycle work are Tier 3. Require a decision proposal, approved failing specs, line-by-line human inspection and native checks on both platforms. Record verification and remaining gaps by story.

## Milestone review

Pending. Repeat the [walkthrough](#proposed-collector-walkthrough) with the collector in the native workspace. Include an older collection, a collection without photos and recovery after an interrupted operation. Run [full verification](../../README.md#full-verification) including Release before sign-off.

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

## Handoff

**Planning only.** [M2-02](#m2-02-manage-event-photos) supports photos during event entry and later from History (D126). Next, review the [collector walkthrough](#proposed-collector-walkthrough) and [M2-00 storage proposal](#originals-and-optimized-copies). No specs or implementation are authorized.
