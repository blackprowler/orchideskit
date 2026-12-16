# Milestone 1 — A usable orchid collection

**Goal:** A collector can tell identical-looking entries apart, correct and enrich their records, find a plant, retire it without losing it, and recover the collection from a local backup.

**Starting point:** Add by name, list newest first, reopen the collection. Names can repeat; the ID identifies the plant. These are existing behaviors to preserve, not new stories.

**Not in this milestone:** Care and flowering journals, photos, reminders, permanent deletion, data exchange with other apps, sync and installers.

## Backlog

Read top to bottom for suggested priority, not a fixed schedule. The state lives here; the checkboxes below track verified parts of each story. IDs stay stable when priorities change.

| Story | State | Needs |
| --- | --- | --- |
| [M1-01 Rename a plant](#m1-01-rename-a-plant) | Ready | — |
| [M1-02 View a plant profile](#m1-02-view-a-plant-profile) | Backlog | M1-01 |
| [M1-03 Keep notes](#m1-03-keep-notes) | Backlog | M1-02 |
| [M1-04 Record acquisition date](#m1-04-record-acquisition-date) | Backlog | M1-02 |
| [M1-05 Record location](#m1-05-record-location) | Backlog | M1-02 |
| [M1-06 Archive and bring back a plant](#m1-06-archive-and-bring-back-a-plant) | Backlog | — |
| [M1-07 Search by name](#m1-07-search-by-name) | Backlog | — |
| [M1-08 Filter by location](#m1-08-filter-by-location) | Backlog | M1-05, M1-07 |
| [M1-09 Back up the collection](#m1-09-back-up-the-collection) | Backlog | — |
| [M1-10 Recover from a backup](#m1-10-recover-from-a-backup) | Backlog | M1-09 |

## Working in short sessions

1. **Choose** the requested story, or resume `In progress` before taking the first `Ready` story. `Backlog` means proposed: review the outcomes, dependencies and open questions with the user before making it `Ready`. Split or reorder as needed; give new stories unused IDs.
2. **Start** one story by marking it `In progress`. Take one unchecked behavior at a time using [the repository TDD loop](../../AGENTS.md#required-tdd-loop). A session need not finish a story. If work cannot proceed, mark it `Blocked` and record what would unblock it.
3. **Hand off** by updating the state, checking only verified outcomes and adding a short entry to the [session log](#session-log). Record significant choices in the [decision log](#decision-log), not just in chat. Stop at the agreed scope.

**Done** means the collector can use the whole story, all its outcomes are verified, and the required build, tests, security checks and applicable [desktop](../../.agents/skills/desktop-smoke-test/SKILL.md) and [migration](../../.agents/skills/sqlite-schema-change/SKILL.md) checks passed. Link evidence or summarize it below. Missing checks stay visible; they are not a pass.

**Milestone review:** When all in-scope stories are Done, demonstrate the following with disposable data: add two plants with the same name, distinguish them by their profiles, find and rename one, archive the other, back up and recover the collection, then bring the archived plant back. After restart, verify both original IDs and their separate details. Record the result in the session log.

## Stories and acceptance checks

### M1-01 Rename a plant

As a collector, I want to correct a name without creating a new plant or changing another plant with the same name.

- [ ] **Start here:** Add two `Vanda` plants, rename the older one to `  Vanda Blue  ` and reopen the store. Only its name changes to `Vanda Blue`; both IDs, order and count are unchanged.
- [ ] Renaming to a name already in use succeeds. Null, empty or whitespace-only names are rejected without changing the saved record.
- [ ] Select a plant and start Rename. The editor shows its current name. Cancel leaves the list and saved name unchanged.
- [ ] Save updates the selected row without adding a plant. Reopening the app shows the new name. Invalid input or a failed save shows an error without displaying an unsaved name as saved.

### M1-02 View a plant profile

As a collector, I want to inspect a particular plant so I know which one I am editing.

- [ ] Open either of two same-name plants by keyboard or mouse. The profile shows the selected ID and name, never the previous plant's details.
- [ ] Return to the list without losing selection. A saved rename is reflected in both views.

### M1-03 Keep notes

As a collector, I want to note distinguishing features such as “chip in the blue pot” so I can identify a plant later.

- [ ] Existing and newly added plants can have no notes. Adding a plant still requires only its name.
- [ ] Save multiline notes with accents and punctuation, reopen and verify they belong only to the selected ID.
- [ ] Edit or clear the notes and reopen to verify the change. Cancelling an edit preserves the previous text.

### M1-04 Record acquisition date

As a collector, I want to remember when I acquired a plant, even if I entered it much later.

- [ ] An unknown date stays unset, including for existing plants. Saving a date preserves the same calendar day after restart.
- [ ] Correct or clear the date without changing other details. Invalid dates cannot replace a saved date.

**Refine before starting:** Should future dates be allowed? Is a partial date useful when only the year is known?

### M1-05 Record location

As a collector, I want to record where a plant lives so I can find it in my home.

- [ ] Set a location such as `East windowsill` on more than one plant. Each profile shows its saved location after restart.
- [ ] Move one plant or clear its location without changing the others. Plants without a location remain usable.

### M1-06 Archive and bring back a plant

As a collector, I want to take a plant out of my active collection without losing its record.

- [ ] Archive one of two same-name plants. The active list and count exclude only that ID, including after restart.
- [ ] Find it in the archive and inspect its retained details, even when the active collection is empty.
- [ ] Return it to the active list exactly once with its original ID and details. It no longer appears in the archive after restart.

### M1-07 Search by name

As a collector, I want to find plants by part of a name without scrolling through the collection.

- [ ] A case-insensitive name fragment returns every matching ID in the current list, including duplicate names, in the original order.
- [ ] A miss shows a no-results message, not an empty-collection prompt. Clearing the search restores the list without changing stored data.

### M1-08 Filter by location

As a collector, I want to see the plants in one place so I can check that group together.

- [ ] Filter by a recorded location or find plants with no location. Only plants in the current list qualify.
- [ ] Combine a location and name search. Clearing either keeps the other restriction; clearing both restores the full list.

### M1-09 Back up the collection

As a collector, I want an independent local copy before I move computers or make substantial edits.

- [ ] Choose a destination and create a consistent backup. Open the copy in isolation and verify IDs, duplicate names, all profile fields and archived plants.
- [ ] Later edits do not change the backup. Cancelling or failing to write leaves the live collection and any existing backup intact. Failure is reported, not shown as success.

### M1-10 Recover from a backup

As a collector, I want to recover my saved collection without accidentally destroying my current one.

- [ ] Recover a valid backup into an empty collection and verify all IDs, details and archive states after restart. The backup remains unchanged.
- [ ] Reject invalid, corrupt or unsupported newer files. Cancellation or failure leaves the current collection usable and unchanged.
- [ ] A nonempty collection cannot be silently replaced. Verify the agreed recovery policy with two distinct disposable collections.

**Refine before starting:** Allow recovery only into an empty collection, or offer confirmed replacement with a recoverable copy of the previous collection? Merging is outside this milestone.

## Decision log

Record choices that affect future stories: ID, affected stories, decision and reason. Keep open questions with their story. If a choice changes, add a superseding entry and update the affected checks rather than erasing the rationale.

| ID | Applies to | Decision and reason |
| --- | --- | --- |
| D01 | All | Keep the existing ID as identity. Names can repeat or change, so neither a name nor a row position identifies a plant. |
| D02 | M1-06 | Archive rather than permanently delete. A plant can leave the collection while its record remains valuable. |
| D03 | First schema change onward | Introduce versioned, data-preserving migrations with the first stored field that needs one, not for renaming. Existing unversioned collections must survive upgrades. |
| D04 | Collection UI | Use the [desktop design guide](../design/README.md) and shared Fluent resources. Draw the Orchinest mark with Avalonia shapes to keep scaling and theme switching local without another runtime dependency. Orchideskit remains the app name. |

## Session log

Append one short entry per working session. Use a PR or test name when available; keep detailed test output in the handoff or PR. Record scope changes here and link any decision ID.

| Session / story | Outcome and evidence | Gaps or next action |
| --- | --- | --- |
| Planning / M1 | Initial backlog only. No stories implemented. | M1-01: start with the duplicate-name rename persistence test. |
| Collection window / D04 | Applied the guide to existing Add and List. No M1 feature started. Debug and Release builds clean; 19 tests passed, 0 skipped in both. Linux Native AOT smoke and local security checks passed. | Windows 11 runtime and spoken screen reader feedback unverified. M1-01 remains Ready: start with the duplicate-name rename persistence test. |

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
