# SPEC-34: Shared copies and printing


## Purpose and scope

Items ([MANAGER-06](legacy-features/manager-tabs/MANAGER-06-items-components.md)) and substances ([MANAGER-07](legacy-features/manager-tabs/MANAGER-07-substances-ingredients.md)) each have their own copy, print, reprint and preview code, built in parallel. The two copies differ mostly in names. Datapads ([MANAGER-08](legacy-features/manager-tabs/MANAGER-08-datapads-files.md)) will print QR cards as copies too, and later features look up any copy by its QR code and deactivate it. This specification replaces the parallel code with one shared copy and print part that every printable catalog uses, before a third copy is written.

Planned with the user on 2026-11-30, after the review of PR #54 pointed out the duplication.

This is a refactoring: what administrators see and do does not change.


## Product model

- A **copy** belongs to one **subject**: an item or a substance, and later a datapad. Every copy rule of MANAGER-06 stays the same: a random 32-digit QR code, the print it belongs to, who printed it and when, active or deactivated, never deleted.
- A **print** creates copies for one or more subjects of one kind and one card. The client-chosen print identifier, the copy and card limits, reprint and preview keep their MANAGER-06 and MANAGER-07 rules.
- A print from an event's print list ([MANAGER-10](legacy-features/manager-tabs/MANAGER-10-event-printing.md)) gives each subject its own number of copies and records the event. `PrintCreated` then carries `SubjectCopies`, the copies of each subject in the order of `SubjectIds`, with `CopiesPerSubject` set to 0, and `LarpEventId`. Both are optional, so earlier prints load unchanged and catalog prints leave them empty; read a print's copies through its lines, never `CopiesPerSubject` alone. A repeated request with the same print identifier must match the kind, the subjects with their copies, and the event, or it is refused.
- A print of workbench products ([WEBFORM-23](legacy-features/webforms/WEBFORM-23-biochemistry-lab.md), row 79) also records the product identifiers, in the order of its copies, and can give each subject its own number of copies without an event. A repeated request must match the products too. Other prints leave them empty (added 2026-12-19).
- A QR code is unique across all subjects, so one lookup finds a copy and its subject whatever its kind.
- Each catalog keeps its own subject rules: which subjects can print, which card they use, and the card data. It gives these to the shared part through a small adapter.


## Acceptance criteria

- One set of copy and print events, documents, projections and services serves items and substances, with the subject kind recorded on each copy and print. The item-only and substance-only copy and print events, documents and services are removed.
- One lookup finds a copy by its QR code and returns its subject kind and identifier.
- The image upload, the write and stream helpers, and the catalog type services share their common code where the only difference is the catalog.
- The API paths, Siren actions, error codes, card PDFs and Management screens of MANAGER-06 and MANAGER-07 do not change, except where the decisions below agree otherwise.
- Local and test databases are recreated, because the copy events change. [SPEC-12](SPEC-12-greenfield-replacement.md) makes no data compatibility commitment.


## Decisions

Approved with the user on 2026-12-01:

- The events are `CopyPrinted`, `CopyDeactivated`, `CopyReactivated` and `PrintCreated`. Each records the subject kind (`Item` or `Substance`) and the subject identifiers. They replace the four item and the four substance copy and print events.
- The documents are `CopyDocument` and `PrintDocument`, in `Infrastructure/Copies`, with `CopyCodes` (formerly `ItemCopyCodes`).
- The API paths stay per catalog. A copy or print of another kind is not found on a catalog's paths.
- The QR lookup is built and tested inside the backend now, with no API; the first feature that scans copies adds one.
- The image upload, the fetch of a stream for an edit, and the lost-race decision are shared as well.
- The type services and the Management application are not shared: substance types have roles, item types do not.


## Verification

- The existing item and substance copy, print, reprint and preview tests pass unchanged, apart from renamed internal types.
- New tests show that a QR code is unique across items and substances, that the lookup finds a copy of each kind, and that a print never mixes subject kinds.
- Concurrency tests for prints and copy changes run several times, as for MANAGER-06.

## Not yet approved by the user

Chosen during the review of the Phase F grooming (PR #103), after the user last approved the review changes. Each point names a rule stated above.

- A print of workbench products records the product identifiers, and each product gets its own card.
