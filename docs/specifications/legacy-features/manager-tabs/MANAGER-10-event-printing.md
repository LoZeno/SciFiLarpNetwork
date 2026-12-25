# Manager tab: Event print management

**Legacy entry:** `HolonetManager` → “Gestione Stampe Eventi” (`HolonetWinControls\Eventi\ControlStampeEventi`).

## Observed behavior

Lists events in pages of 50 and shows printable items and datapads associated with a selected event. Administrators can add item/substance/ingredient or datapad print entries, remove entries by setting their print copies to zero, and generate separate PDFs for objects, substances, ingredients, and datapads.

In detail, the legacy tab (`ControlStampeEventi`, `AggiungiElementoAEvento`, `AggiungiDiscoAEvento`; data access in `CommonBusiness\Eventi\EventiManagerNew`):

- Showed two grids for the selected event: items and substances together, and datapads.
- Added an entry by choosing items or substances, a type, one record, and a number of copies. Choosing a record already on the list showed its count, and saving replaced it. A count of 0 removed the entry.
- Removed an entry after a confirmation, by setting its count to 0.
- Printed into a chosen folder up to four PDFs, for items, substances, ingredients and datapads, each in name order with every copy of a record together. A kind with nothing to print made no file. It always reported success, even when a file failed.
- Had no check on closed events.

## Product model

Approved by the user on 2026-12-04. Events are defined by [MANAGER-03](MANAGER-03-events.md). Copies and prints are shared by [SPEC-34](../../SPEC-34-shared-copies-and-printing.md); the cards are those of [MANAGER-06](MANAGER-06-items-components.md), [MANAGER-07](MANAGER-07-substances-ingredients.md) and [MANAGER-08](MANAGER-08-datapads-files.md). Character cards are printed from the Events screen (MANAGER-03), not here.

### Print list

- Each event has a **print list**: entries, each one subject (an item, a substance or a datapad) and a number of copies from 1 to 50. A subject is on an event's list at most once.
- The print list is its own event stream, apart from the event, so editing it never conflicts with registrations or closing.
- Adding a subject already on the list replaces its count. Removing an entry is its own action, with a confirmation.
- Archived subjects cannot be added. An entry whose subject is archived later stays on the list, marked as archived.
- The list can change only while the event is Open. Printing and previewing work whether the event is Open or Closed.

### Groups

- The list is shown in four groups: **Items**, **Ingredients** (substances with the ingredient role), **Substances** (medicines, toxins and drugs) and **Datapads**. Each entry shows its name, its type (for datapads, the access code), its copies, and an archived mark when its subject is archived.
- Within a group, entries are in name order.

### Printing

- **Print** makes one PDF for each group that is not empty, with new copies and new QR codes made by the shared copy printer of SPEC-34, on the catalog's own card. A group with nothing to print makes no file.
- Entries whose subject is archived are left out of the print, and the result names them.
- A group of more than 200 cards is split into parts of at most 200 cards, one PDF each. Cards are in name order, with the copies of one subject together.
- Each entry has its own number of copies, so a print records a number of copies for each subject. A print made from an event also records the event. Both values are optional on the print event, so earlier prints load unchanged.
- The client gives each run an identifier. Each group part gets a print identifier made from the run identifier, the group and the part, so sending the same part again returns the copies already made and creates nothing new.
- Each group carries a fingerprint of the cards it prints. The client sends it with each part; when the list or a subject has changed since, the part is refused with `errors.unknownPrintPart`, so a run never skips or repeats cards. The Management application reloads the list before each run.
- The Management application asks for one folder, prints each group in turn, and reports each group as saved (with its files), nothing to print, or failed. A failed group does not stop the others, and the failed groups can be tried again into the same folder. A retry reloads the list first: a failed group unchanged since the run started keeps the run and its file names, so parts already made are not made again; a changed group prints the list as it is now with a new run and new file names stamped with the retry's time, so it makes new copies and saves nothing over its old files, which are named in the results for the user to discard. A new print while failed groups wait for a retry also makes new copies, so it names that failed run's files for discard as well. The copies in those files stay active until an administrator deactivates them, by the QR codes printed in the files, on the item, substance or datapad screen. A part printed whose file could not be saved has no file; its copies stay active and are found only on those screens. After a run, the application says to print the default cards of items, ingredients and substances on both sides, flipped on the long edge. The run lives only in the Management application: the screen keeps the run, its results and its retry while the user visits other screens, such as to deactivate copies, but after the application closes or connects again a failed group can only be printed again with a new run. A part that times out fails its group like any other connection error. The selected event cannot change while a print or a retry runs, so its results stay with it. Each event keeps its last results, with any files to discard, while another event is selected.
- **Preview** makes the same PDFs with a sample QR code and saves nothing.
- File names are the group, the event's running number and the time, for example `Items-12-20261204-131600.pdf`. A group in more than one part adds the part number: `Items-12-20261204-131600-2.pdf`.
- Printing never changes the catalog records.

### Lists and rights

- A separate **Event printing** screen (Italian: **Stampe eventi**) lists events like the Events screen: 50 per page, archived events hidden. Selecting an event shows its print list. The API root offers it as its own navigation link, with the relation `urn:scifilarnetwork:rels:event-prints` and the same href as the Events link, so clients tell the two apart by relation. The web application has no event printing screen and leaves this link out.
- Readers and administrators can browse the list and preview. Only administrators can change the list and print, because printing makes copies.

### Error codes

Approved by the maintainer on 2026-12-04.

- `errors.printListEventClosed` (409): the list of a Closed event cannot change.
- `errors.invalidPrintListCopyCount` (400): copies outside 1–50.
- `errors.unknownPrintSubject` (400): the item, substance or datapad does not exist.
- `errors.printSubjectArchived` (409): an archived subject cannot be added.
- `errors.notOnPrintList` (409): removing an entry that is not on the list.
- `errors.nothingToPrint` (400): printing or previewing a group with no cards.
- `errors.unknownPrintPart` (400): a part number outside the group, usually because the list changed.
- Reused: `errors.notFound`, `errors.concurrentChange`, `errors.invalidPrintId` (a print without a run identifier), and the catalogs' own print errors.

## Decisions

Approved by the user on 2026-12-04.

| # | Choice | Decision |
|--:|---|---|
| 1 | Where the list lives | One print list per event, in its own event stream. |
| 2 | Copies | 1–50 per entry. **Remove** is its own action with a confirmation, not a count of 0. |
| 3 | Add dialog | Kind, type filter, search, one subject and a count. A subject already on the list has its count replaced. Archived subjects cannot be added. |
| 4 | Closed events | The list changes only while the event is Open; printing works when Open or Closed. |
| 5 | Groups | Items, Ingredients, Substances and Datapads, with name, type, copies and an archived mark. |
| 6 | Print | One PDF per group that is not empty, with new copies and QR codes through the SPEC-34 printer. No file for an empty group. |
| 7 | Archived entries | Left out of the print and named in the result. |
| 8 | Large groups | Split into parts of at most 200 cards, one PDF each. |
| 9 | Print record | `PrintCreated` gains optional copies per subject and an optional event identifier; earlier events load unchanged. |
| 10 | Result | One folder; each group saved, nothing to print, or failed; a failure does not stop the other groups. |
| 11 | Repeated requests | Each group part's print identifier is made from the run identifier, so retrying a group unchanged since the run started makes no duplicate copies. A group changed since prints with a new run and makes new copies; the copies of its old files stay active until deactivated (revised by the maintainer on 2026-12-04, after review). |
| 12 | Preview | The same PDFs with a sample QR code; saves nothing. |
| 13 | Rights | Readers browse and preview; administrators change the list and print. |
| 14 | Screen | A separate **Event printing** / **Stampe eventi** screen with the Events screen's event list. |
| 15 | Order and file names | Name order, copies of a subject together; `<Group>-<event number>-<yyyyMMdd-HHmmss>.pdf`. |

## Acceptance criteria

- Selecting an event displays all configured printable item, substance, ingredient, and datapad entries with requested copy counts.
- Administrators can add entries and set or remove their copy counts with validation, confirmation, and clear update status.
- Printing generates correctly categorized downloadable PDFs for non-empty categories, using current event assignments and requested quantities.
- An empty category produces no misleading “printed” result; partial print failure identifies which files were successfully created.
- Event paging and selection do not mix entries between events; print operations are repeatable and do not alter source catalog records.

## Verification

- Domain tests cover the copy range, the group of each subject, splitting a group into parts of at most 200 cards, the group fingerprint, and the derived print-list and print identifiers. A guard test checks that the event print limits fit within every catalog's print limits.
- Integration tests cover setting, replacing and removing entries, archived and unknown subjects, closed events, concurrent first changes, the group parts and their order, line prints with their own copies, repeated prints, previews with the sample QR code, and the API's links, actions, rights and errors.
- Management-client tests cover the event list and paging, the four groups and their entries, the add and change-copies dialog, the remove confirmation, printing to a folder with one run, numbered parts, the per-group report, retrying failed groups with the same run, previews, readers' rights, closed events, and the screen layout in both languages.
