# Milestone 1 — A usable orchid collection

[Product roadmap](README.md)

**Goal:** A collector can tell identical-looking entries apart, correct and enrich their records, find a plant, retire it without losing it, and recover the collection from a local backup.

**Starting point:** Add by name, list newest first, reopen the collection. Names can repeat; the ID identifies the plant. These are existing behaviors to preserve, not new stories.

**Collector's priority:** Enter the name as she knows it, find it by name and remember who sold her the plant. No family, genus or species fields are needed. All details beyond the name are optional (D05).

**Collection today:** The collector has 100+ orchids now and has owned 150+ including plants that died or were sold. About 90% have physical tags, mostly original nursery labels with some handwritten plant names. She has no personal numbering system. She wants to start keeping a history and already keeps her bloom photos in Google Photos.

**Plant history:** Record dated events (M1-12). One division can create several plants, each linked to the same source event (M1-14). Adding an orchid by name never requires entering past history.

**Not in this milestone:** The [M1.5 workspace redesign](01.5-desktop-experience.md), location tracking and filtering, photo attachments (deferred to Milestone 2), Google Photos integration, plant passports, breeding parentage and family trees, care schedules, reminders, permanent deletion, data exchange with other apps, sync and installers.

## Backlog

Read top to bottom for suggested priority, not a fixed schedule. The state lives here; the checkboxes below track verified parts of each story. IDs stay stable when priorities change.

| Story | State | Needs |
| --- | --- | --- |
| [M1-01 Rename a plant](#m1-01-rename-a-plant) | Done | — |
| [M1-02 View a plant profile](#m1-02-view-a-plant-profile) | Done | M1-01 |
| [M1-07 Search by name](#m1-07-search-by-name) | Done | — |
| [M1-03 Keep notes](#m1-03-keep-notes) | Done | M1-02 |
| [M1-11 Remember who sold the plant](#m1-11-remember-who-sold-the-plant) | Done | M1-02 |
| [M1-15 Record purchase price](#m1-15-record-purchase-price) | Done | M1-02 |
| [M1-04 Record acquisition date](#m1-04-record-acquisition-date) | Done | M1-02 |
| [M1-16 Classify a plant](#m1-16-classify-a-plant) | Done | M1-02 |
| [M1-06 Archive and bring back a plant](#m1-06-archive-and-bring-back-a-plant) | Done | — |
| [M1-12 Record plant history](#m1-12-record-plant-history) | Done | M1-02 |
| [M1-14 Link plants to a division](#m1-14-link-plants-to-a-division) | Done | M1-12 |
| [M1-09 Back up the collection](#m1-09-back-up-the-collection) | Done | — |
| [M1-10 Recover from a backup](#m1-10-recover-from-a-backup) | Done | M1-09 |

**[Deferred stories](#deferred-stories)** retain their IDs and do not count toward M1 completion. Photos are planned for Milestone 2 (D06), and recording and filtering by location for Milestone 5 (D19).

## Working in short sessions

1. **Choose** the requested story, or resume `In progress` before taking the first `Ready` story. `Backlog` means proposed: review the outcomes, dependencies and open questions with the user before making it `Ready`. Split or reorder as needed; give new stories unused IDs.
2. **Start** one story by marking it `In progress`. Take one unchecked behavior at a time using [the repository TDD loop](../../AGENTS.md#required-tdd-loop). A session need not finish a story. If work cannot proceed, mark it `Blocked` and record what would unblock it.
3. **Hand off** by updating the state, checking only verified outcomes and adding a short entry to the [session log](#session-log). Record significant choices in the [decision log](#decision-log), not just in chat. Stop at the agreed scope.

**Done** means the collector can use the whole story, all its outcomes are verified, and the required build, tests, security checks and applicable [desktop](../../.agents/skills/desktop-smoke-test/SKILL.md) and [migration](../../.agents/skills/sqlite-schema-change/SKILL.md) checks passed. Link evidence or summarize it below. Missing checks stay visible; they are not a pass.

### Milestone review

When all in-scope stories are Done, demonstrate the following with disposable data and record the result in the session log:

1. Add two plants with the same name. Mark one as Hybrid and leave the other Unspecified. Find both by name, distinguish them by their profiles and rename the hybrid.
2. Record one division of the hybrid that creates two new plants. Record a bloom on just one of them.
3. Archive the other original plant, back up and recover the collection, then bring the archived plant back.
4. Restart and verify all four IDs, the originals' classifications, both links to the same division and the separate bloom history.

## Stories and acceptance checks

### M1-01 Rename a plant

As a collector, I want to correct a name without creating a new plant or changing another plant with the same name.

- [x] **Start here:** Add two `Vanda` plants, rename the older one to `  Vanda Blue  ` and reopen the store. Only its name changes to `Vanda Blue`; both IDs, order and count are unchanged.
- [x] Renaming to a name already in use succeeds. Null, empty or whitespace-only names are rejected without changing the saved record.
- [x] Select a plant and start Rename. The editor shows its current name. Cancel leaves the list and saved name unchanged.
- [x] Save updates the selected row without adding a plant. Reopening the app shows the new name. Invalid input or a failed save shows an error without displaying an unsaved name as saved.

### M1-02 View a plant profile

As a collector, I want to inspect a particular plant so I know which one I am editing.

- [x] Open either of two same-name plants by keyboard or mouse. The profile shows the selected ID and name, never the previous plant's details.
- [x] Return to the list without losing selection. A saved rename is reflected in both views.

### M1-16 Classify a plant

As a collector, I want to indicate whether an orchid is a species or a hybrid when I know, without needing to research every plant.

- [x] Existing and newly added plants default to `Unspecified`. Adding a plant still requires only its name.
- [x] Set one of two same-name plants to `Species` and the other to `Hybrid`. After restart, each profile shows its own classification.
- [x] Correct a classification or return it to `Unspecified`. After restart, the other plant and all other details are unchanged.

### M1-12 Record plant history

As a collector, I want to record what happened to an orchid and when, so I can look back at earlier blooms and changes to that plant.

- [x] Record a bloom for one of two same-name plants with a date and optional note. After restart, only that plant shows the entry.
- [x] Add an earlier event later, then correct its date or note. The history shows events by date, newest first, without overwriting later entries.
- [x] Record fertilizing with when and what was applied. Keep the product separate from the optional note.
- [x] Preserve date precision and list undated events last. Reject invalid and future dates.
- [x] Archive and bring back the plant without losing its history. Show each archive and restoration once (D22).
- [x] Backup and recovery preserve the entries and their association with the plant (SQLite round trip; repeat through the app in M1-09/M1-10).

**Scope (D23):** Record events, not care reminders. A division can be recorded here; linking new plants follows in M1-14. A sale is an archive reason (D09).

### M1-14 Link plants to a division

As a collector, I want to record a division once and see which plants came from it.

- [x] Divide one of two same-name orchids. Record the date on the selected source and create one new plant with a distinct ID, even if it keeps the same name. The source retains its ID and earlier history; the other orchid is unchanged.
- [x] Divide a plant with a recorded purchase price. Each new plant starts with no price, and the source keeps its original price (M1-15).
- [x] Create two new plants from a single division. Both have distinct IDs. The source shows one dated entry linking to both plants, and each new plant links back to that source and date.
- [x] Record a bloom on just one new plant. It appears only in that plant's history. Renaming or archiving any of the plants preserves both connections across restart, backup and recovery.
- [x] Cancelling or failing to save a multi-plant division leaves no partial event, plants or links.
- [x] Allow zero children and append new children when editing an existing division. Navigate between mother and child profiles across generations (D24).

### M1-03 Keep notes

As a collector, I want to note distinguishing features such as “chip in the blue pot” so I can identify a plant later.

- [x] Existing and newly added plants can have no notes. Adding a plant still requires only its name.
- [x] Save multiline notes with accents and punctuation, reopen and verify they belong only to the selected ID.
- [x] Edit or clear the notes and reopen to verify the change. Cancelling an edit preserves the previous text.

**Scope (D15):** Keep one optional profile note, separate from dated history.

### M1-11 Remember who sold the plant

As a collector, I want to remember which person or nursery sold me each orchid, even when I have several with the same name.

- [x] Leave “Bought from” blank when adding a plant. Existing plants need no seller information.
- [x] Save different seller names for two same-name plants and reopen the collection. Each profile shows the correct seller.
- [x] Correct or clear one seller without changing the other plant or any other details.
- [x] Typing part of a seller name suggests matching sellers from the collection once each. Pick one or type a new name (D16).

### M1-15 Record purchase price

As a collector, I want to remember what I paid for an orchid in euros without having to classify how I acquired it.

- [x] Existing and newly added plants can have no recorded price. After restart, an unknown price remains distinct from an explicitly recorded €0.00.
- [x] Save different euro prices for two same-name plants. After restart, each profile shows the correct amount and currency, including cents.
- [x] Correct or clear one price without changing either plant's seller or the other plant's price.
- [x] Accept `12,50` and `12.50`. Reject negative amounts and extra decimal places without changing the saved price.

**Division integration:** A new division does not inherit the source plant's purchase price. Verified in [M1-14](#division-verification).

**Scope (D09, D17):** Record only the price paid for the plant. For purchases in other currencies, the collector enters the euro equivalent herself.

### M1-04 Record acquisition date

As a collector, I want to remember when I acquired a plant, even if I entered it much later.

- [x] An unknown date stays unset, including for existing plants. Saving a date preserves the same calendar day after restart.
- [x] Correct or clear the date without changing other details. Invalid dates cannot replace a saved date.
- [x] Keep a year alone, a month and year, or a full date at the precision entered. Reject future years, months and days (D18).

### M1-06 Archive and bring back a plant

As a collector, I want to take a plant out of my active collection without losing its record.

- [x] Archive one of two same-name plants. The active list and count exclude only that ID, including after restart.
- [x] Archive a plant as sold without entering a sale price. After restart, the archive shows the reason and retains the original purchase price if recorded.
- [x] Search the archive by name and inspect retained details, even when the active collection is empty.
- [x] Choose Died, Sold, Given away or Other, optionally record a date and multiline note, or cancel without changing the plant.
- [x] Return it to the active list exactly once with its original ID and details. It no longer appears in the archive after restart.

### M1-07 Search by name

As a collector, I want to find plants by part of a name without scrolling through the collection.

- [x] As the collector types, a case-insensitive name fragment returns every matching ID in the current list, including duplicate names, in the original order.
- [x] A miss shows a no-results message, not an empty-collection prompt. Clearing the search restores the list without changing stored data.
- [x] Back from a profile preserves the search and returns to the selected result if it still matches.
- [x] Rename a mother so it no longer matches, follow a link to a matching child and go Back. Show only matching plants and keep the child selected.

**Collector workflow (D01, D05):** Search for part of the name on the nursery or handwritten label. No separate tag code or relabelling is needed. When names match, use profile details such as seller or distinguishing notes to identify the plant.

### M1-09 Back up the collection

As a collector, I want an independent local copy before I move computers or make substantial edits.

- [x] Choose a destination with a dated default name, confirm replacement and create a consistent SQLite backup retaining the collection schema version. Open the copy in isolation and verify IDs, duplicate names, all profile fields, archived plants, history and division links.
- [x] Later edits do not change the backup. Cancelling or failing to write leaves the live collection and any existing backup intact. Failure is reported, not shown as success.

### M1-10 Recover from a backup

As a collector, I want to recover my saved collection without accidentally destroying my current one.

- [x] Recover a valid backup into an empty collection and verify all IDs, details and archive states after restart. The backup remains unchanged.
- [x] Reject invalid, corrupt or unsupported newer files. Cancellation or failure leaves the current collection usable and unchanged.
- [x] A nonempty collection cannot be silently replaced. Verify the agreed recovery policy with two distinct disposable collections.

**Stabilization review**

- [x] Prevent a second app instance recovering over a plant being edited in the first, even when both collections use the same IDs.
- [x] Offer confirmed recovery after a corrupt collection fails to open, preserving the damaged original separately. Never replace a newer schema or bypass an access failure.
- [x] Reject a backup containing a whitespace-only name without changing the open collection.

**Scope (D26):** Confirm replacement and automatically save a recoverable copy of the previous collection. Merging is outside this milestone.

## Deferred stories

### M1-05 Record location

**Milestone 5, not required for M1 (D19).** Needs M1-02.

As a collector, I want to record where a plant lives so I can find it in my home.

- [ ] Set a location such as `East windowsill` on more than one plant. Each profile shows its saved location after restart.
- [ ] Move one plant or clear its location without changing the others. Plants without a location remain usable.

### M1-08 Filter by location

**Milestone 5, not required for M1 (D19).** Needs M1-05 and M1-07.

As a collector, I want to see the plants in one place so I can check that group together.

- [ ] Filter by a recorded location or find plants with no location. Only plants in the current list qualify.
- [ ] Combine a location and name search. Clearing either keeps the other restriction; clearing both restores the full list.

### M1-13 Keep bloom photos

**Milestone 2, not required for M1 (D06).** Needs M1-12.

As a collector, I want to see photos of a particular bloom alongside its date, so I can compare it with another flowering of the same plant.

- [ ] Record a bloom without a photo and add a photo later. After restart, the photo appears with the correct bloom, not with another bloom or a same-name plant.
- [ ] Verify photo storage and recovery, including recovery when the original photo files are unavailable.

**Refine in Milestone 2:** Ask whether manually attaching downloaded images is practical. Storing photos in Google Photos does not imply a request for account integration.

## Decision log

Record choices that affect future stories: ID, affected stories, decision and reason. Keep open questions with their story. If a choice changes, add a superseding entry and update the affected checks rather than erasing the rationale.

| ID | Applies to | Decision and reason |
| --- | --- | --- |
| D01 | All | Keep the existing ID as identity. Names can repeat or change, so neither a name nor a row position identifies a plant. |
| D02 | M1-06 | Archive rather than permanently delete. A plant can leave the collection while its record remains valuable. |
| D03 | First schema change onward | Introduce versioned, data-preserving migrations with the first stored field that needs one, not for renaming. Existing unversioned collections must survive upgrades. |
| D04 | Collection UI | Use the [desktop design guide](../design/README.md) and shared Fluent resources. Draw the Orchinest mark with Avalonia shapes to keep scaling and theme switching local without another runtime dependency. Orchideskit remains the app name. |
| D05 | Add, profiles and search | Keep the name as the only required field and support finding plants by that name. The collector wants a personal inventory without entering a botanical hierarchy. |
| D06 | M1-12, M1-13 | Defer photo attachments to Milestone 2. The collector can start a dated history while keeping bloom photos in Google Photos. |
| D07 | M1-12, M1-14 | Link a new plant by ID to the source division so its origin stays known even if names change. Each plant has its own history. This is a physical division, not a breeding relationship. A plant passport and ancestry tracking are outside the current app scope. |
| D08 | M1-04, M1-11, M1-14, M1-15 | Omit acquisition type. The collector cares about costs and sellers, not classifying purchases, gifts or exchanges. A division link records where a plant came from without requiring a category. |
| D09 | M1-06, M1-12, M1-15 | Track only the optional plant purchase price in EUR. The collector handles occasional conversions herself and does not track supplies or ongoing costs. Selling is a way to rehome a plant, so “Sold” is an archive reason, not a transaction. No sale price or sales tracking. |
| D10 | M1-14 | A single division can yield multiple new plants. This has happened occasionally, so link all of them to one event rather than recording the division repeatedly. |
| D11 | M1-16 | Offer `Unspecified` (default), `Species` and `Hybrid`. An optional classification is useful without requiring taxonomy or assuming that an unmarked plant is a species. |
| D12 | M1-05, M1-08 | Defer both location entry and filtering. Name search meets the current need; revisit location later if useful. |
| D13 | M1-02 | Open a dedicated profile in the collection window with Back and Rename. Keep the existing list and rename editor so returning preserves context and both views use the same saved record. |
| D14 | M1-07 | Filter the loaded plants as the collector types, without querying SQLite or changing order. Keep the search through Profile and Rename; return focus to Search if the renamed plant no longer matches. After a successful Add, clear only a search that would hide the new plant so the collector can see what was saved. |
| D15 | M1-03, M1-12 | Keep one editable profile note for distinguishing features. A collector can identify a plant without reading through its dated history. |
| D16 | M1-11 | Suggest distinct seller names from current plant records, ignoring case. Store text on each plant, not a shared seller record, so reuse needs no registration and corrections affect only that plant. |
| D17 | M1-15 | Store optional whole cents to avoid rounding and distinguish unknown from zero. Accept a comma or point as the decimal separator; reject negative prices and more than two fractional digits rather than rounding. |
| D18 | M1-04 | Allow a year, month and year, or full date because the collector may remember only part of an older acquisition. Reject future dates at the supplied precision: this records something that already happened. |
| D19 | Roadmap, M1-05, M1-08 | After M2 photos, prioritize M3 care management, then M4 distribution, then M5 locations. Name search meets the current need while care planning and independent installation take priority. This supersedes D12’s open timing, not the deferral from M1. |
| D20 | M1 → M1.5 → M2 | Insert [M1.5 — Desktop experience](01.5-desktop-experience.md) after M1, before photos. Evaluate the complete M1 workflows and replace per-field dialogs with one editing experience before more features add controls. D13 remains the M1 profile design; preserve plant identity and search context in the redesign. |
| D21 | Desktop views, M1-13 | Choose [B — Workspace](../design/README.md#desktop-direction) for everyday use because it keeps the list, profile and history together. It must work without photos. A is an optional table for comparing records after M1.5 (no target yet); C is the M2 gallery for comparing blooms (D06). |
| D22 | M1-06, M1-12 | Archive as Died, Sold, Given away or Other. Date and note are optional because a collector may not know when a plant left or why it died. Accept partial dates as for acquisitions (D18). Keep each archive and restoration for later history without double entry; do not infer an unknown event date from the recording date. |
| D23 | M1-12 | Record Bloom, Repotting, Division, General note and Fertilizing, including what was applied. Keep optional notes and accept full, month, year or unknown dates as for acquisitions (D18). Show only known parts, newest first, unknown dates last. This lets the collector record older events without guessing. |
| D24 | M1-14 | A division records vegetative propagation, not breeding. Link each new child to one division, deriving its mother and date from that event. Allow zero or multiple children and later additions. Default to the mother's name. Show links both ways across generations; defer a graphical tree. |
| D25 | M1-09 | Use SQLite’s online backup API and retain `PRAGMA user_version` (currently 8). Schema compatibility, not the app release, determines which migrations recovery needs. No new schema or sidecar metadata. Stage beside the destination and confirm the final path in the app because native pickers differ on replacement and extension handling. |
| D26 | M1-10 | Allow explicit replacement, not just recovery into an empty collection, so collectors can undo unwanted edits. Save a separate local safety backup before replacing any plants (including archived ones); if the copy fails, stop. Show where to find it. |
| D27 | M1-01, M1-10 | Allow one app instance per data directory. Recovery can reuse IDs for unrelated plants, so a stale editor must not outlive a replacement in another instance. Hold an exclusive file handle, not a flag that survives a crash. |
| D28 | M1-10 | When SQLite reports corruption at startup, D26’s usable undo copy is impossible. Require confirmation, import into a separate database, recheck damage and keep the original for repair on replacement. Refuse linked files and journals rather than risk mixing databases. D26 still applies to readable collections. |
| D29 | M1.5, M3 | Include multi-plant event recording in [M1.5](01.5-desktop-experience.md). Record keeping comes first, then browsing. The plants treated together vary by occasion, so choose them for each activity and record it once in each selected plant’s history. No saved groups or locations required. Planning future care stays in M3. |
| D30 | M1.5 | Add [Activity](01.5-desktop-experience.md#activity) for reviewing, editing and removing selected events across plants. Correcting a multi-plant entry should not require visiting each profile. Keep it to events, not a log of profile edits or previous values. |
| D31 | M1.5 | Make event removal reversible through [Activity → Recently removed](01.5-desktop-experience.md#activity) with no automatic expiry. Hide removed entries from ordinary Activity and plant timelines, never delete plants, and block removal of divisions with linked children. This lets the collector correct mistakes without losing plants or their origins. |

## Session log

Append one short entry per working session. Use a PR or test name when available; keep detailed test output in the handoff or PR. Record scope changes here and link any decision ID.

| Session / story | Outcome and evidence | Gaps or next action |
| --- | --- | --- |
| Planning / M1 | Initial backlog only. No stories implemented. | M1-01: start with the duplicate-name rename persistence test. |
| Collection window / D04 | Applied the guide to existing Add and List. No M1 feature started. Debug and Release builds clean; 19 tests passed, 0 skipped in both. Linux Native AOT smoke and local security checks passed. | Windows 11 runtime and spoken screen reader feedback unverified. M1-01 remains Ready: start with the duplicate-name rename persistence test. |
| Scope discussion / M1 | Recorded the collector's preference for name-based entry and search (D05). Proposed optional seller information (M1-11). No implementation or story state changes. | Clarify whether notes need a dated history and whether a separate hybrid indicator would be used. |
| Collector workflow / M1 | Confirmed interest in starting a history and an existing habit of photographing blooms. Added M1-12 and M1-13 as proposals only. | Ask what the tags say and whether photos are needed in the first release. No implementation or story state changes. |
| Labels and photos / M1 | Existing labels support the planned name search (M1-07). Recorded Google Photos as the current home for bloom photos (M1-13). | Confirm whether dated history without embedded photos is enough for M1. |
| Division and photos / M1 | Deferred photos to M2 (D06) and added linked divisions (M1-14, D07) to the backlog and milestone review. Planning only. | Refine whether a division can create zero or several new records. |
| Acquisition and costs / M1 | Omitted acquisition type (D08). Proposed optional purchase price (M1-15), not an expense ledger. | Clarify which costs the collector tracks and whether purchases span currencies. |
| Purchase price and sales / M1 | Confirmed EUR purchase price only, manual conversion and no sale price (D09). Updated M1-15 and M1-06 checks. Planning only. | Cost questions resolved. Next scope question: how many new records can a division create (M1-14)? |
| M1 scope review | Confirmed multiple plants per division (D10), added optional classification (D11) and deferred location and its filter (D12). Updated suggested order and milestone review. Planning only. | M1-01 remains Ready. When implementation is requested, start with the duplicate-name rename persistence test. |
| M1-01 / Rename persistence | `ReopeningPreservesRenameOfOnlyTheOlderSameNamedPlant`: older row reopened as `Vanda` instead of `Vanda Blue` before `Rename` existed (test used conditional reflection). Passed unchanged after the ID-based update (D01), then passed with a direct call. No schema change (D03). Build clean; 20 passed, 0 skipped (baseline 19). Local security checks passed with Semgrep 1.189.0 from a temporary environment. | Next: test renaming to an existing name and rejecting null, empty and whitespace-only names without changing the saved record. UI not started. |
| M1-01 / Rename validation | `RenameAllowsANameAlreadyInUse` and `RenameRejectsMissingNameWithoutChangingSavedPlant` (3 cases) passed on first run after reopening the store. No red or production change: names are not unique (D01) and `Orchid.NormalizeName` already rejects blank input before SQL. Build clean; 24 passed, 0 skipped (baseline 20). | Next: select a plant, open Rename with its current name and verify Cancel leaves the list and saved name unchanged. |
| M1-01 / Open and cancel Rename | A modal keeps the draft separate from Add and the saved row. [Editor checks](#rename-editor-verification) passed. Build clean; 28 passed, 0 skipped (baseline 24). Format and local security checks passed. | Next: implement Save changes for the selected ID, persistence after reopen and recoverable validation/save errors. Windows 11, separate text scaling and spoken screen reader output unverified. |
| M1-01 / Save and retry | [Save checks](#rename-save-verification) passed. Debug and Release builds clean; 32 passed, 0 skipped in each (baseline 28). Format, local security and Linux Native AOT publish and smoke passed. No schema change (D03). | Windows 11 runtime, separate text scaling and spoken feedback unverified. Next: review M1-02 profile outcomes with the collector before moving it from Backlog to Ready. |
| M1-02 / Plant profile | [Profile checks](#profile-verification) passed. Debug and Release builds clean; 42 passed, 0 skipped in each (baseline 32). Format and local security checks passed. No storage change. | Windows 11 runtime, separate text scaling and spoken feedback unverified. Next: review M1-07 search outcomes before moving it from Backlog to Ready. |
| M1-07 / Search by name | [Search checks](#search-verification) passed. Debug and Release builds clean; 52 passed, 0 skipped in each (baseline 42). Format and local security passed using Semgrep 1.189.0 from a temporary environment after the local installation failed to launch. No storage change. | Windows 11 runtime, separate text scaling and spoken feedback unverified. Next: review M1-03 notes with the collector before moving it to Ready. |
| M1-03 / Keep notes | [Notes checks](#notes-verification) passed. Added an optional profile note (D15) and transactional schema v1 upgrade (D03). Debug and Release builds clean; 69 passed, 0 skipped in each (baseline 52). Format and local security checks passed. | Windows 11 runtime, separate text scaling and spoken feedback unverified. Next: review M1-11 “Bought from” outcomes before moving it to Ready. |
| M1-11 / Bought from | [Seller checks](#seller-verification) passed. Optional seller text with suggestions (D16), transactional schema v2 upgrade (D03). Debug and Release builds clean; 85 passed, 0 skipped in each (baseline 69). Format and local security checks passed. | Windows 11 runtime, separate text scaling and spoken feedback unverified. Next: review M1-15 purchase price outcomes before moving it to Ready. |
| M1-15 / Purchase price | [Price checks](#price-verification) passed. Optional EUR cents (D17), transactional schema v3 upgrade (D03). Debug and Release builds clean; 105 passed, 0 skipped in each (baseline 85). Format and local security passed with Semgrep 1.189.0 in a temporary environment. | Windows 11, native window-manager focus, independent text scaling and spoken feedback unverified. Split the division-specific check into M1-14: Add starts without a price, but divisions do not exist yet. Next: review M1-04, including future and partial dates. |
| M1-04 / Acquisition date | [Date checks](#acquisition-date-verification) passed. Optional calendar date (D18), transactional schema v4 upgrade (D03). Debug and Release builds clean; 121 passed, 0 skipped in each (baseline 105). Format, Linux Native AOT publish and local security passed (temporary Semgrep 1.189.0 environment). | Windows 11, native window-manager focus, independent text scaling and spoken feedback unverified. Next: review M1-16 classification outcomes (D11) before moving it to Ready. |
| Roadmap / Planning | Added the [product roadmap](README.md). Bloom photos remain planned for M2 (D06); later options are unsequenced, including location (D12). No story state or scope changes. | Ask which collector task should drive M3. Next M1 review remains M1-16. |
| Roadmap / Priorities | Confirmed M3 care management, M4 distribution and M5 locations (D19). Assigned M1-05 and M1-08 to M5 without changing M1 scope or progress. | Next M1 review: M1-16. When refining M3, ask which care tasks and reminders the collector needs. |
| Desktop sketches / Exploration | [Compare three static concepts](../design/sketches/index.html) with the same sample collection: [register](../design/sketches/a-native.webp), [workspace](../design/sketches/b-workspace.webp) and [gallery](../design/sketches/c-gallery.webp). Downloading only the HTML left all three images missing. Embedded them and verified switching, zoom and return offline in Chromium at desktop and phone widths. No app changes or milestone decisions. | Ask which view should open by default and how the collector would distinguish the two Vanda Blue plants. |
| Desktop experience / Planning | Added M1.5 and recorded the roles of B, A and C (D20–D21). Planning only; no M1 story changes. | Next M1 review: M1-16 (D11). For M1.5, [review photo-free layouts and editing](01.5-desktop-experience.md#first-design-review) before writing implementation stories. |
| M1-16 / Classify a plant | [Classification checks](#classification-verification) passed. Profile → Classify (D11), transactional schema v5 upgrade (D03). Debug and Release builds clean; 136 passed, 0 skipped in each (baseline 121). Format, Linux Native AOT publish and smoke, and local security passed (temporary Semgrep 1.189.0 environment). | Windows 11, native window-manager focus, independent text scaling and spoken feedback unverified. Next: review M1-06 archive reasons, including how death relates to M1-12, before moving it to Ready. |
| M1-06 / Archive and restore | [Archive checks](#archive-verification). Profile → Archive orchid; Archive → Profile → Restore orchid. Transactional schema v6 (D03, D22). Debug and Release builds clean; 158 passed, 0 skipped in each (baseline 136). Format, Linux Native AOT publish and smoke, and local security passed (temporary Semgrep 1.189.0 environment). | Next: review M1-12 event types and date handling before moving it to Ready. |
| M1-12 / Plant history | [History checks](#history-verification). Profile → History → Add event or Edit event. Schema v7 (D03, D22–D23). Debug and Release builds clean; 180 passed, 0 skipped in each (baseline 158). Format, linux-x64 Native AOT publish and smoke, and local security passed (temporary Semgrep 1.189.0 environment). | Next: review M1-14, including how to link plants to a division already recorded in history. Repeat history recovery through the app in M1-09/M1-10. |
| M1-14 / Mother and child plants | [Division checks](#division-verification). Profile → History → Add or edit a Division → Add child. Transactional schema v8 (D03, D24). Debug and Release builds clean; 186 passed, 0 skipped in each (baseline 180). Format, Linux Native AOT publish and smoke, local security passed (temporary Semgrep 1.189.0 environment). | Next: review M1-09 local backup outcomes. Repeat division recovery through the app in M1-09/M1-10. |
| M1-09 / Back up collection | [Backup checks](#backup-verification). Collection or Archive → Back up (D25). Clean Debug and Release builds; 194 passed, 0 skipped in each (baseline 186). Format, Linux Native AOT publish and smoke, local security passed (temporary Semgrep 1.189.0 environment). | Next: review M1-10 recovery into an empty collection versus confirmed replacement with a safety copy. Check `user_version` before migration and repeat division recovery through the app. |
| M1-10 / Recovery and milestone review | [Recovery checks](#recovery-verification) passed. Collection or Archive → Recover (D26). Debug and Release builds clean, 214 passed, 0 skipped in each (baseline 194). Format, Linux Native AOT publish and smoke, local security passed (temporary Semgrep environment). | M1 complete. Next: [M1.5 first design review](01.5-desktop-experience.md#first-design-review), not implementation. |
| M1-07, M1-10 / Stabilization | [Four review findings fixed](#stabilization-verification) (D27–D28). Debug and Release builds clean; 222 passed, 0 skipped in each (baseline 214). Format, Linux Native AOT publish, desktop smoke and local security passed (temporary Semgrep 1.189.0 environment). No schema change. | M1 complete. Next: [M1.5 first design review](01.5-desktop-experience.md#first-design-review) with the collector, not implementation. |
| M1.5 / Workflow planning | Agreed on recording completed activities for one or several plants (D29). Added a [design review task](01.5-desktop-experience.md#first-design-review) with duplicate names and multiple searches. Planning only; M1 remains complete. | Confirm which activities need multi-plant entry, then sketch regular and narrow layouts. No implementation stories Ready. |
| M1.5 / Activity planning | Chose collection-wide Activity over full change history (D30). The [design review](01.5-desktop-experience.md#first-design-review) now covers correcting a subset of a batch and removing a mistaken entry. Planning only. | Agree on recovery after removal and protection for divisions with children, then sketch regular and narrow layouts. No implementation stories Ready. |
| M1.5 / Event removal | Agreed on recoverable removal and protection for linked divisions (D31). Added both cases to the [design review](01.5-desktop-experience.md#first-design-review). Planning only. | Next: sketch the photo-free workspace, multi-plant selection, Activity and combined editor at regular and narrow widths. No implementation stories Ready. |
| M1.5 / Planning handoff | Checked the [M1.5 plan](01.5-desktop-experience.md#handoff) against M1 workflows and storage. Listed five views to sketch, review tasks and data preservation checks. Interaction proposals remain open. No app changes. | Sketch the photo-free workspace and event editor first at regular and narrow widths. Review all five views with the collector before making implementation stories Ready. |

### Stabilization verification

- `OnlyOneWindowCanEditOrRecoverTheSameCollection`: Recover enabled in a second window during Rename → blocked editing and recovery until the first window closed; reopening retained the edit.
- `RecoveryRejectsWhitespaceOnlyNamesBeforeReplacingPlants`: accepted a tab-only name → rejected before replacement, with the original plant and backup unchanged.
- `RecoveryAfterCorruptStartupPreservesTheDamagedFile`: Recover disabled on damaged startup → cancellation and invalid input preserved the file, confirmed recovery reopened the backup and retained the damaged bytes separately. `DamagedRecoveryStopsWhenReplacementIsUnsafe`, `NewerCollectionCannotBeReplacedAsDamaged` and the extended `UnavailableCollectionGivesARecoveryStep` passed on first run for a now-healthy file, WAL, blocked preservation folder, newer version and unavailable storage.
- `BackFromLinkedChildRechecksSearchAfterRenamingMother`: both Blue and Vanda appeared for “and” → only the matching child remained, selected and focused.
- Linux/Xvfb disposable collections: Debug light 100% and linux-x64 Native AOT dark 150%, default and minimum sizes. Compared damaged startup before/after at 100%. Verified blank Add, duplicate Léas by Enter/button, restart, two processes, GTK picker, Cancel, invalid file, confirmed recovery, byte comparisons, integrity and reopen. Checked search → Rename → Child → Back → Clear with 30 rows, long accented names, keyboard, pointer and AT-SPI focus. Fixed the smoke harness to wait for a distinct second window and removed “and” from filler names that legitimately matched. Isolated GTK accessibility, FUSE and session-bus warnings; Windows 11 runtime, real window-manager focus, independent text scaling and spoken feedback unverified.

### Recovery verification

- `RecoveryRestoresAnIndependentCollectionWithHistoryAndDivisionLinks`: empty instead of three plants → restored all profiles, IDs, archive, division and bloom after reopen; original bytes unchanged. Read the resulting rows before commit to avoid leaving stale IDs on screen if refresh fails.
- `RecoveryUpgradesOnlyTheCopyOfAnOriginalNameOnlyCollection`: missing notes column → migrated the private snapshot, preserving distinct IDs for duplicate names and allowing a new write. `RecoveryRejectsInvalidCollectionsBeforeImport`: newer, malformed or unexpected schema, bad links and invalid dates were accepted or surfaced SQLite errors → rejected before import. `RecoveryRejectsTheLiveFileAndTruncatedBackupsWithoutChangingAnyPlants`: truncation rejected from the start, live file accepted → both rejected.
- `RecoveryRequiresConfirmationAndKeepsARecoverableCopyEvenForArchiveOnly` and `RecoveryStopsIfSafetyCopyFailsAndRollsBackInterruptedReplacement`: confirmed replacement refused → recovery and undo across two collections; blocked safety folder and failed second insert left the original usable. `RecoveryStopsIfTheSafetyBackupWouldNotBeRecoverable`: copied an unsupported view and replaced anyway → reopen and validate safety before deleting rows. Used a unique index instead of a trigger to exercise rollback because triggers now fail validation earlier.
- `RecoverCollectionConfirmsReplacementAndShowsTheSafetyPath` and `RecoverCollectionHandlesPickerCancellationCorruptFilesAndAnEmptyDestination`: missing Recover action → keyboard/pointer, Cancel focus, Escape (release on owner after dismissal), invalid file, empty recovery, replacement, copyable safety location and refreshed rows passed. `PendingRecoveryPreventsClosingOrEditingTheCollection`: owner closed while busy → close and edits blocked.
- `RecoveryErrorLeavesAWholeRowReachableAtMinimumSize`: zero-height list → reserve one row, allow entry controls to scroll if needed. Linux/Xvfb before/after, light and dark at 100% and 150%, default and minimum: distinct IDs for two Léas, restart, native GTK picker, cancellation, failed recovery, focus outlines, successful replacement and keyboard undo verified. Native AOT smoke repeated duplicates, restart, replacement and undo; integrity, foreign keys, table contents and source/safety hashes checked. Isolated GTK accessibility and session-bus shutdown warnings; Windows 11, real window-manager focus, independent text scaling and spoken output unverified.
- **Milestone review:** `MilestoneOneCollectionRoundTrip` passed on first run. Seeded two Vandas, one Hybrid and one Unspecified. In Avalonia, searched, inspected both profiles, renamed the hybrid, created two children in one division and recorded one bloom. Archived the other original, backed up, made a later edit, recovered from Archive and restored the plant. Reopening the store verified exactly four IDs, classifications, both links to the same event and only one child’s bloom. Desktop restart checks separately verified the archived mother and both children.

### Backup verification

- `BackupIsAnIndependentVersionedSnapshotIncludingCommittedWalChanges`: no copy (SQLite error 14) → green. Read version 8 before opening in isolation; committed WAL data, distinct IDs for duplicate names, profile fields, history, archive and division links survived a later live rename.
- `BackupNeverPublishesOverLiveFilesEvenWithConfirmation`: no exception on the database or its three journal paths → all four rejected. `BackupOnlyReplacesOnConfirmationAndPreservesPreviousCopyOnFailure` passed on first run against staged publication, including unavailable source and byte-for-byte preservation.
- `BackUpCollectionUsesDatedPickerAndReportsCancelFailureAndSuccess`: no action → green with keyboard cancellation, pointer retry, accessible feedback and selection retained. Minimum-size regressions (14 DIPs of list and unreachable first row) fixed by allowing a narrower name field. Shortened the visible action to “Back up” while testing the full accessible name.
- `BackUpConfirmsTheFinalFileWithCancelFocused`: no dialog → green with Escape, focus return and explicit replacement. Send key release to the owner because Escape closes the dialog on key down.
- Linux Xvfb, disposable data: blank entry, duplicate `Phalaenopsis 'Léa'` by Enter/button, restart and IDs, native Save As by keyboard/pointer, cancellation and confirmed replacement (2 → 3 rows). GTK portal also prompted before app confirmation. At minimum size with long names and scrolling, opened the app-created copy separately: integrity OK, v8, archived mother, two children of one division and one child’s bloom. Light/dark, default/minimum sizes, 100% and 150% display scaling across runs; native Linux build saved both same-name plants with distinct IDs. Windows 11, window-manager focus, independent text scaling and spoken feedback unverified.

### Division verification

- `DivisionUpgradeKeepsVersionSevenPlantsAndEvents` and `DivisionUpgradeRollsBackOnIndexConflict`: red at version 7 and no exception; green after transactional v8. Reopening retains earlier records and permits adding a first child to an old event. An index conflict rolls back the column too.
- `DivisionChildrenShareOneEventAcrossGenerationsAndRecovery` and `DivisionChildrenRollbackIfSecondInsertFails`: red at two plants instead of four and no second-insert error. Green with one transaction for event and children. Checked independent history, price, rename, archive, date correction, generations, SQLite backup/recovery and rollback on both add and edit. Linked events cannot change type: doing so would turn a child's origin into an unrelated event.
- `DivisionEditorCreatesOnlySavedChildrenAndAppendsOnEdit`: red without Add child; green for default names, cancellation, invalid input, append and list refresh. Escape closes on key-down, so the test checks dismissal rather than sending key-up to a disposed window.
- `DivisionLinksNavigateByIdThroughArchivedGenerations` and the editor's refresh assertion: red without dated links; green for keyboard and pointer navigation, same-name plants distinguished by ID, archived relatives, filtered lists and one heading per division.
- Linux Native AOT under Xvfb, light 1×: blank rejection, duplicates, restart, 27-row collection, long accented child name and ID at 620×500 and 380×300. Followed Mother, edited the existing division, rejected an empty child, forced an insert failure with a disposable SQLite trigger, verified the draft remained and count stayed 27. Removed trigger, retried and reopened: child #28 linked to mother #1 with the same month.

- Debug Linux/Xvfb: light 1× pointer and dark 1.5× keyboard, including minimum sizes. Verified duplicate Léa entries, two children, append, multi-generation navigation, cancellation and restart. Windows 11, physical window-manager focus, independent text scaling and spoken feedback unverified.

### History verification

- `AddingHistoryPreservesVersionSixPlantsAndArchiveCycles` and previous migration cases (`OpeningCollectionAddsEmptyNotesWithoutReplacingPlants`, `AddingSellerPreservesVersionOneNotesAndDuplicateIds`, `AddingPricePreservesVersionTwoPlantsAndLeavesPricesUnknown`, `AddingAcquisitionDatePreservesVersionThreePlants`, `AddingClassificationPreservesVersionFourPlants`, `AddingArchiveKeepsVersionFivePlantsActive`): fresh and v0–v6 stopped at 6 → 7, preserving IDs, details and archive records through Add and reopen. Updated the shared version expectation for the events table. `FailedHistoryUpgradeRollsBackArchiveAndVersion`: conflicting table unnoticed → transaction rolled back the archive step and version.
- `ReopeningShowsBloomOnlyOnSelectedDuplicate`: null instead of the multiline note → saved on the correct ID only (conditional reflection first, then direct calls). `CorrectingFertilizingReordersHistoryWithoutChangingOtherEntries`: undated first → newest first across all five types, edits scoped to plant and event ID. `InvalidEventCannotAddOrReplaceHistory`: bad dates accepted or SQLite constraint errors → invalid drafts rejected before writing.
- `HistoryIncludesEachArchiveAndRestorationOnceAcrossSqliteBackupAndRecovery`: missing Sold entry → archive and restore rows read directly from the archive log. Two cycles, an unknown date, a bloom and distinct IDs for same-name plants survived SQLite backup, later live edits and recovery to a separate file.
- `HistoryShowsOnlySelectedPlantsEventsAndReturnsToProfile`: missing History → labelled, selectable entries, read-only archive rows and focus return. `FailedHistoryLoadOffersRecoveryInsteadOfEmptyHistory`: SQLite error 14 → guidance to reopen. `CancelEventPreservesHistoryAndFocus`: missing editor → labelled drafts, multiline input, Cancel and Escape. `SavingEventSelectsTheCommittedEntryAfterAddAndCorrection`: missing Save changes → locked writes blocked dismissal and resubmission; saved product, date and note followed the selected entry across reordering. `BackdatedEventIsVisibleAndFocusedBeyondFirstPage` passed first run with the existing scroll and focus handling.
- `InvalidEventKeepsDraftUntilCorrected`: unfocused missing type or invalid date exception → accessible feedback and correction. `FailedEventSaveKeepsDraftAndOriginalUntilRetry`: missing guidance or SQLite error 14 → draft retained until retry, no stale fertilizer after changing type.
- `BackdatedEventKeepsAccessibleRowsInDisplayOrder`: AT-SPI and headless traversal put the newly saved older entry first despite correct visual order → use a non-virtualized panel for the open plant’s history. Rechecked traversal, keyboard scrolling and focus at 150% dark in Debug and Native AOT.
- Linux Debug under Xvfb with disposable data: compared v6/v7 profiles, light/dark at 100% and 150%, default/minimum sizes. Checked keyboard Bloom, pointer Fertilizing, correction across dates, restart on both duplicates, invalid dates, cancellation, long accented names, AT-SPI labels and sampled contrast. Pre-existing limitation: after Add, a long collection row can expose a generic AT-SPI name; profile and history still show name and ID.
- Linux Native AOT under Xvfb, disposable collection at 100%: empty, blank Add, duplicate `Phalaenopsis 'Léa'` via Enter/button, restart, bloom on #1, unavailable folder and retry, Sold without a date, archived history, restore and restart at minimum size. AT-SPI exposed error guidance and all three entries. At 150% dark, recorded Fertilizing by keyboard with a partial date, product and multiline note, reopened, then corrected the product at minimum editor size. Windows 11 runtime, native window-manager focus, independent text scaling and spoken feedback unverified.

### Archive verification

- `AddingArchiveKeepsVersionFivePlantsActive` and previous migration cases (`OpeningCollectionAddsEmptyNotesWithoutReplacingPlants`, `AddingSellerPreservesVersionOneNotesAndDuplicateIds`, `AddingPricePreservesVersionTwoPlantsAndLeavesPricesUnknown`, `AddingAcquisitionDatePreservesVersionThreePlants`, `AddingClassificationPreservesVersionFourPlants`): fresh and v0–v5 files stopped at v5 → v6, duplicate names, IDs, order and all details intact after Add and reopen. Updated the shared version expectation for the new archive table. `FailedArchiveUpgradeRollsBackClassificationAndVersion`: conflicting table unnoticed → failed and rolled back classification and version.
- `ArchivingMovesOnlyOneDuplicateAcrossReopens`: both IDs active → only the selected ID archived with reason, optional date, note and purchase price. `InvalidArchiveKeepsPlantActive`: invalid dates accepted or blank reason raised a SQLite error → rejected before writing. `RestoringOncePreservesPlantAndEarlierArchive`: missing active ID → original records restored once, previous archive retained across another cycle. Archive and restore first passed unchanged using conditional reflection, then with direct calls.
- `SearchArchiveAndInspectSoldPlantAfterRestart`: missing archive switch → searchable list, correct saved details and return even with zero active plants. `ProfileActionLeavesRoomForTheCollectionTitleAtMinimumSize` and `LongNotesLeaveTheProfileIdClearOfTheScrollbar` caught an extra header row leaving only 12 DIPs and an unreachable profile → shorter Archive/Active labels with descriptive accessible names restored space.
- `CancelArchiveLeavesActiveProfileUnchanged`: missing profile action → labelled choices, multiline draft, Escape/Cancel and focus return. `ArchiveMovesOnlySelectedDuplicateAfterCommit`, `InvalidArchiveRetainsDraftUntilCorrected`, `FailedArchiveKeepsProfileAndDraftUntilRetry`: missing confirmation → locked writes blocked repeat submission and close, invalid input or unavailable storage kept the draft until retry. `RestoreReturnsArchivedPlantOnceAfterCancelAndRetry`: no restore action → cancellation, failure, retry and reopen passed.
- `ArchiveReasonPromptIsReadableOnFocus`: light prompt 3.19:1 in headless → above 4.5:1 in both themes. `KeyboardCanScrollArchivedProfileAtMinimumSize`: Tab skipped the profile → visible focus and Page Down to offscreen details. Rechecked both fixes in Linux Debug/Xvfb at 100% light and 150% dark.
- Disposable Linux/Xvfb collections: compared v5 and v6, checked default and minimum sizes, both themes at 150%, long accented names, keyboard and pointer, scrolling, AT-SPI labels, Sold with retained €12.50, Given away without date and restore across restarts. Debug and linux-x64 Native AOT at 100%: empty, blank Add, duplicate `Phalaenopsis 'Léa'` by Enter/button, Escape, invalid date, missing folder and retry, archive search, restore and restart. Windows 11 runtime, native window-manager focus, independent text scaling and spoken feedback unverified.

### Classification verification

- `AddingClassificationPreservesVersionFourPlants`, `OpeningCollectionAddsEmptyNotesWithoutReplacingPlants`, `AddingSellerPreservesVersionOneNotesAndDuplicateIds`, `AddingPricePreservesVersionTwoPlantsAndLeavesPricesUnknown` and `AddingAcquisitionDatePreservesVersionThreePlants`: fresh and v0–v4 files stopped at v4 → v5 with ID order, duplicate names and details preserved after Add and reopen. Updated the prior version expectations for the new column. `FailedClassificationUpgradeRollsBackDateAndVersion`: conflicting column ignored → migration failed and rolled back the date column and version.
- `ClassificationStaysWithOnePlantAcrossCorrectionsAndReopens`: null instead of Species before the API existed (conditional reflection) → passed unchanged, then with direct calls checking complete records. Fixed integer values and a SQLite constraint keep the three choices stable; zero means Unspecified for old and new plants.
- `ProfileShowsEachDuplicatesClassificationAfterReopening`: absent field → correct value for each ID. `CancellingClassificationKeepsSavedChoiceAndFocus`: missing Classify → labelled, preselected list, arrow navigation and Cancel/Escape without saving. `SavingClassificationUpdatesOnlyTheSelectedPlantAfterCommit`: missing Save changes → set, correct and clear by ID; blocked repeat saves and close during a locked write. `FailedClassificationSaveKeepsDraftAndSavedProfileUntilRetry`: SQLite error 14 or stale “Saving…” → accessible guidance, retained draft and successful retry.
- `ClassificationFocusFollowsArrowNavigation`: no outline after Down → focus border follows the choice. `ClassificationSelectionRemainsDistinctOnTabToSave`: faint background alone → persistent selection marker with at least 3:1 contrast in both themes.
- Linux/Xvfb with disposable data: compared profiles before/after, checked Debug light/dark at 100% and 150%, default and minimum sizes, long accented names, scrolling, focus and AT-SPI labels. In Debug and linux-x64 Native AOT at 100%, blank Add wrote nothing; added duplicate `Phalaenopsis 'Léa'` by Enter/button, classified by keyboard and pointer, cancelled and retried after restoring the data folder. Reopened #1 Species and #2 Hybrid, then corrected and reset #1; restarted with #1 Unspecified and #2 still Hybrid. At minimum height an exceptionally long collection row can scroll its ID above the viewport; the profile and editor retain the ID.

### Acquisition date verification

- `AddingAcquisitionDatePreservesVersionThreePlants`, `OpeningCollectionAddsEmptyNotesWithoutReplacingPlants`, `AddingSellerPreservesVersionOneNotesAndDuplicateIds` and `AddingPricePreservesVersionTwoPlantsAndLeavesPricesUnknown`: fresh and v0–v3 files stopped at v3 → v4, duplicate IDs and details intact after Add and reopen. Updated the three prior schema expectations. `FailedDateUpgradeRollsBackPriceAndVersion`: conflicting column ignored → migration failed and rolled back price and version.
- `AcquisitionDatesPreservePrecisionAndOtherDetailsAcrossReopens`: null instead of `2024-02-29` before the API existed (conditional reflection) → full, month, year and unset values persisted by ID; passed unchanged, then with direct calls. Store nullable `yyyy`, `yyyy-MM` or `yyyy-MM-dd` text, never an inferred day or timestamp.
- `AcquisitionDateRejectsInvalidAndFutureValuesWithoutReplacingToday`: invalid input did not throw → malformed, impossible and future dates rejected without replacing the saved value. `AcquisitionDatePermitsCurrentButNotNextPeriod` also passed at a fixed leap-year boundary.
- `ProfileShowsOnlyKnownAcquisitionDatePartsAfterReopening`: absent field → only known parts shown for each duplicate. `CancellingDateEditKeepsPrecisionAndRestoresFocus`: missing Edit date → labelled, prefilled draft; Escape and Cancel restored focus without saving.
- `SavingAcquisitionDateUpdatesOnlyTheSelectedPlant`, `InvalidAcquisitionDateRetainsDraftUntilCorrected` and `FailedDateSaveKeepsDraftAndSavedProfileUntilRetry`: missing Save changes → save, correct and clear by ID; invalid dates, missing plants and inaccessible storage kept the draft and previous profile until successful retry.

- Linux Debug under Xvfb: compared v3 and v4 with disposable data, light/dark at 100% and 150%, default and minimum sizes. Verified blank Add, duplicate order, long names, scrolling, keyboard and pointer editing, focus, AT-SPI labels, validation, cancellation, offline retry, clearing and restart at all three precisions. Also passed 15 focused date cases with `TZ=Pacific/Kiritimati LANG=pt_PT.UTF-8`.

### Price verification

- `AddingPricePreservesVersionTwoPlantsAndLeavesPricesUnknown`, `OpeningCollectionAddsEmptyNotesWithoutReplacingPlants` and `AddingSellerPreservesVersionOneNotesAndDuplicateIds`: fresh, unversioned, v1 and v2 files stopped at v2 → v3 with IDs, notes, sellers and order preserved after Add and reopen. Updated the two prior version assertions for the price column. `FailedPriceUpgradeRollsBackSellerAndVersion`: conflicting price column went undetected → failure rolled back seller and version changes.
- `PurchasePricesStayWithTheirPlantAndDistinguishZeroFromUnknown`: null instead of 1250 cents before the API existed (conditional reflection) → 1250, zero and unknown persisted separately; passed unchanged, then with direct calls.
- `ProfileShowsEuroPriceOrUnknownForEachDuplicateAfterReopening`: missing field → €12.05, €0.00 and “No price recorded” on the correct IDs. `CancellingPriceEditPreservesSavedAmountAndFocus`: missing Edit price → labelled, prefilled draft; Cancel and Escape preserved price and returned focus.
- `SavingPriceUpdatesOnlyTheSelectedPlant` and `InvalidPriceKeepsDraftAndSavedPriceUntilCorrected`: missing Save changes → comma/point, correction, zero and clearing persisted without disturbing either seller, notes, selection or the other price. Negative, malformed, overprecise and overflowing amounts kept the draft and saved value until corrected.
- `PendingPriceSaveCannotBeDismissedOrResubmitted`: Save stayed enabled under lock → disabled submission and close until completion. `FailedPriceSaveKeepsDraftAndSavedProfileUntilRetry`: SQLite error 14 or stale “Saving…” → accessible guidance, retained draft and successful retry.

- All 20 price cases also passed with `LANG=de_DE.UTF-8`. Linux/Xvfb Debug, disposable data, 100% and 150%, light/dark, default and minimum sizes: compared v2 and upgraded profiles, checked blank Add, duplicate `Phalaenopsis 'Léa'` by Enter/button, long-name scrolling, keyboard/pointer edits, cancellation, invalid input and offline retry. Reopened #1 at €12.50 and #2 at €3.07, then again with #1 cleared and #2 at €0.00. AT-SPI exposed the EUR/ID label, validation and retry guidance; focus returned to Edit price.

### Seller verification

- `AddingSellerPreservesVersionOneNotesAndDuplicateIds` and `OpeningCollectionAddsEmptyNotesWithoutReplacingPlants`: fresh, unversioned and v1 files stayed at v1 → upgraded to v2 with blank sellers, IDs and notes preserved across add and reopen. Updated the older version assertion because the seller column requires v2. `FailedSellerUpgradeRollsBackNotesAndVersion`: a conflicting seller column went undetected → the migration failed and rolled back the earlier notes step and version change.
- `ReopeningPreservesDifferentSellersForSameNamedPlants`: null instead of Maria Silva before the API existed (conditional reflection) → both sellers and notes preserved, first unchanged then with direct calls. `ChangingAReusedSellerOnlyUpdatesOnePlant` passed on first run: the ID-based update already handles replacements and clears.
- `ProfileShowsTheSelectedPlantsSellerAfterReopening`, `CancellingSellerEditKeepsTheOriginalAndRestoresFocus` and `SavingSellerUpdatesOnlyTheSelectedProfile`: missing field, Edit seller and Save changes respectively → correct seller per ID, Cancel/Escape preserved the original, save/edit/clear persisted with notes and selection intact.
- `SellerSuggestionsReuseDistinctMatchesFromOutsideTheSearch`: no matches → two distinct case-insensitive matches from the whole collection. Arrow and Enter selected a suggestion without saving until confirmed. `PendingSellerSaveCannotBeDismissedOrResubmitted`: Save remained enabled under lock → blocked repeat submission and close. `FailedSellerSaveKeepsDraftAndSavedProfileUntilRetry`: unhandled SQLite error or empty guidance → accessible recovery steps, retained draft and successful retry.
- Linux/Xvfb Debug, disposable collections at 100% and 150%, light/dark, default and minimum sizes: compared a v1 profile before/after upgrade, verified blank Add and duplicate `Phalaenopsis 'Léa'` by Enter/button, typed a new seller, picked suggestions by keyboard and pointer, cancelled, edited, cleared and reopened. Checked offline save/retry, long accented names, scrolling, focus and AT-SPI labels.

### Notes verification

- `OpeningCollectionAddsEmptyNotesWithoutReplacingPlants`: fresh and unversioned files stayed at version 0 → both upgraded to 1; duplicate names, nonconsecutive IDs, order and a subsequent add survived reopening. `FailedUpgradePreservesUnversionedCollection` passed on first run: a conflicting column left the original row and version intact. `NewerCollectionIsRejectedWithoutChanges`: version 99 opened → rejected unchanged.
- `ReopeningPreservesMultilineNotesOnlyForTheSelectedId`: null instead of the accented multiline text (conditional reflection before the API existed) → passed unchanged, then with direct calls. `EditingOrClearingNotesPreservesOtherDetails` passed both cases on first run: the ID-based update already replaces the entire text, including with an empty string, independently of rename.
- `ProfileShowsNotesOnlyForTheSelectedDuplicate`: name and ID alone → saved text or “No notes yet.” for the correct ID. `CancellingMultilineEditKeepsSavedNotes`: no Edit notes action → labelled multiline draft, Enter inserts a newline, Cancel/Escape restore focus without saving. Corrected the headless Escape key release to target the owner after the dialog closed.
- `SavingNotesUpdatesTheProfileAndKeepsTheFilteredSelection`: no Save changes action, then inconsistent focus after saving → add, replace and clear passed with focus, filtered selection and reopened data intact. `PendingNotesCannotBeDismissedOrSubmittedTwice`: Save stayed enabled under a writer lock → controls and close blocked until completion. `FailedNotesSaveKeepsDraftAndSavedProfileUntilRetry`: unhandled SQLite error or stale “Saving…” → accessible guidance and successful retry after restoring the collection.
- Linux/Xvfb Debug, disposable collections at 100% and 150%, light/dark, default and minimum sizes: compared profiles before/after upgrade, checked empty/blank Add, duplicate `Phalaenopsis 'Léa'` by Enter and button, keyboard and pointer edits, cancel, offline failure/retry, clearing, restarts, AT-SPI labels and scrolling. `LongNotesLeaveTheProfileIdClearOfTheScrollbar`: a long profile’s overlay scrollbar crossed the ID → a separate scrollbar kept the ID readable on rerun.

### Search verification

- `TypingANameFragmentKeepsMatchingIdsInCollectionOrder`: missing search field → typing `lÉ` then `a` narrowed results to both matching IDs in order. `ProfileActionLeavesRoomForTheCollectionTitleAtMinimumSize` caught a regression (29 DIPs left); tighter margins and spacing restored room for a row.
- `ClearingAMissRestoresTheListWithoutChangingStoredPlants`: missing feedback → accessible no-match hint, disabled Profile, Clear restored all rows and search focus; reopened store unchanged.
- `EnterInSearchDoesNotSubmitTheAddDraft`: Enter cleared the draft → only the name field defaults to Add. `BackFromProfileKeepsSearchAndTheSameDuplicateFocused` passed on first run: Profile already hides rather than replaces the collection.
- `AddRevealsTheNewPlantAndKeepsSearchWhenItMatches` (2 cases): stale results → both matching and nonmatching additions appeared first, with focus back at name entry.
- `RenameRechecksTheSearchWhenReturningToResults` (4 cases): stale rows or missing profile name → list and profile renames kept the matching row focused or removed the nonmatch on return. Clearing showed the saved name at its original position.

- Linux Debug/Xvfb, disposable data, 100% and 150%, light/dark, default and minimum sizes: compared before/after, checked blank Add, duplicates, scrolling, keyboard and pointer search, no matches, Clear, Profile/Back, AT-SPI labels and restart. `aNdA` returned IDs 13, 12, 9, 3; `LÉA` returned 14, 2, 1. All 14 records survived unchanged. At minimum height a three-line row’s bottom focus edge can fall outside the viewport; text, ID and other focus edges remained visible.

### Profile verification

- `EnterOnRowOpensThatPlantsProfileInsteadOfAdding`: list stayed visible → Enter on either duplicate opened the correct ID and left the Add draft alone. Handle Enter before the list consumes it.
- `ProfileButtonOpensTheClickedPlant`: no Profile button → disabled without a selection, opened the clicked duplicate by mouse.
- `BackRestoresTheRowAndNextProfileUsesTheNewSelection`: no Back button → keyboard and pointer returned to the focused, selected row; opening the other duplicate showed its ID. Back exposes name and ID as accessible help.
- `ProfileRenameUpdatesBothViewsAndReturnsToTheSameRow`: Back lost focus after a rename → bringing the updated row into view and laying it out before focus restored keyboard navigation. Profile, list and reopened store agreed.
- `ProfileActionLeavesRoomForTheCollectionTitleAtMinimumSize`: actions squeezed the title (Linux split “orchids” mid-word) → actions wrap below the title. Set minimum size before Show in the test; changing Width afterwards still measured the default window.
- `ProfileRenameKeepsAVisibleFocusCueAfterDismissal`: transparent border after Escape → contrasting focus border in both themes when the normal keyboard outline is absent.
- Linux Debug/Xvfb with disposable collections at 100% and 150%, light/dark, 620×500 and 380×300: compared collection before/after at 100%; checked empty and blank Add, duplicate accented names via Enter/button, restart, scrolling, long wrapping names, keyboard and pointer Profile/Back/Rename, AT-SPI labels and focus. Cancelled with Escape, rejected a blank name, temporarily moved the data directory and retried after restoring it. Relaunch showed both saved renames on the correct IDs.

### Rename save verification

- `SavingRenameUpdatesOnlyTheSelectedPlantAndKeepsItFocused`: no Save changes button → Enter saved the trimmed name on the older duplicate only, preserving selection, focus and order.
- `RejectedRenameKeepsDraftAndSavedRowUntilRetry`: whitespace and unavailable storage raised unhandled `ArgumentException` and SQLite error 14 respectively → both cases showed accessible feedback, retained the editable draft and original records, then saved on retry.
- `PendingRenameCannotBeDismissedBeforeTheWriteCompletes`: Close dismissed the editor during a locked write → the editor stayed open until the lock was released and the saved row was displayed. This prevents a write completing after apparent cancellation.
- Linux/Xvfb with disposable collections, Debug at 100% and 150% and published linux-x64 at 100%: repeated Add/reopen and Cancel/Escape, then saved via Enter and button. Checked both themes, default and minimum sizes, scrolling, duplicate and long accented names, focus, AT-SPI labels and persistence after relaunch. Tried a blank draft, temporarily moved the data folder and (at 150% and on Native AOT) changed the target ID externally. Errors kept the draft; restoring the collection and retrying updated only the selected ID.

### Rename editor verification

- `RenameOpensWithTheSelectedPlantsNameAndId`: no Rename button → focused draft with the selected name and an accessible label including the ID.
- `CancellingRenameReturnsToTheUnchangedPlant`: no Cancel button and Escape left the editor open → both paths returned focus to the selected row with list and database unchanged. Corrected the headless test to send key-up to the owner because key-down closes the editor.
- `CollectionCountFitsAfterLoadingMultipleDigits`: the first header layout clipped `13` until resize (14 units available for 28 in headless). A grid restored the full count; test passed.
- Linux Debug under Xvfb, disposable collections at 100% and 150% display scaling, light/dark, 620×500 and 380×300: checked empty and blank Add, duplicate accented names via Enter/button, reopen, scrolling, long names and AT-SPI labels. Tab from the older duplicate to Rename, Enter, edit, Escape; repeat by pointer with Cancel. Selection and saved data survived both paths; Enter in the draft did not add a plant. Compared before/after at 100%.

<details>
<summary>Collection window verification</summary>

Baseline: 6 tests passed. Added test-only Avalonia.Headless; all 13 new cases in [CollectionWindowTests](../../tests/Orchideskit.Tests/CollectionWindowTests.cs) failed as below before their respective fixes and passed unchanged afterwards.

| Test | Observed red → green |
| --- | --- |
| `CollectionAndAddActionUseContrastingThemePairs` | Old mauve/pink accents → guide colors on both canvases and Add. |
| `OrchidNameStaysLabelledWhileTyping` | Placeholder disappeared → persistent label matching the accessible name. |
| `AddActionMovesBelowNameWhenLargeTextNeedsMoreRoom` | Action stayed beside input at minimum size with 28 DIP text → wraps below. |
| `SameNameRowsAnnounceEachPlantsId` | Record dump → “Vanda, ID 2” and separate ID 1. |
| `SelectedIdsStayReadable` | 3.78:1 light / 3.12:1 dark → both above 4.5:1. |
| `HighlightedNameStaysReadable` | 2.54:1 light / 2.52:1 dark → both above 4.5:1. |
| `ArrowNavigationKeepsAFocusOutlineDistinctFromSelection` | Down lost the outline → outline follows focus independently of selection. |
| `EntryFeedbackIsAccessibleFromTheNameField` | Empty help text → field help and polite feedback. |
| `UnavailableCollectionGivesARecoveryStep` | Raw SQLite errors without next steps → restart or retry guidance, draft retained on failure. |

Visual checks need a real renderer: the headless tests do not establish artwork fidelity or native font layout. Repeat [desktop-smoke-test](../../.agents/skills/desktop-smoke-test/SKILL.md) with a long accented name and enough rows to scroll. Compare light/dark at 620×500 and 380×300. Linux/Xvfb before: monochrome mark, faint IDs. After: theme-specific mark matched the SVGs, names wrapped beside aligned IDs, focus and selection stayed distinct. Verified Enter/button, blank input, duplicate persistence, scrolling, unavailable folder, retained draft and retry on Debug at 150% and published linux-x64 at 100%. Inspected AT-SPI row names, not spoken output. Format passed. The existing Semgrep environment lacked Python; reran security with Semgrep 1.189.0 in a temporary Python 3.12 environment.

</details>
