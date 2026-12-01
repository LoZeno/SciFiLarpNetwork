# SPEC-34: Shared copies and printing


## Purpose and scope

Items ([MANAGER-06](legacy-features/manager-tabs/MANAGER-06-items-components.md)) and substances ([MANAGER-07](legacy-features/manager-tabs/MANAGER-07-substances-ingredients.md)) each have their own copy, print, reprint and preview code, built in parallel. The two copies differ mostly in names. Datapads ([MANAGER-08](legacy-features/manager-tabs/MANAGER-08-datapads-files.md)) will print QR cards as copies too, and later features look up any copy by its QR code and deactivate it. This specification replaces the parallel code with one shared copy and print part that every printable catalog uses, before a third copy is written.

Planned with the user on 2026-11-30, after the review of PR #54 pointed out the duplication.

This is a refactoring: what administrators see and do does not change.


## Product model

- A **copy** belongs to one **subject**: an item or a substance, and later a datapad. Every copy rule of MANAGER-06 stays the same: a random 32-digit QR code, the print it belongs to, who printed it and when, active or deactivated, never deleted.
- A **print** creates copies for one or more subjects of one kind and one card. The client-chosen print identifier, the copy and card limits, reprint and preview keep their MANAGER-06 and MANAGER-07 rules.
- A QR code is unique across all subjects, so one lookup finds a copy and its subject whatever its kind.
- Each catalog keeps its own subject rules: which subjects can print, which card they use, and the card data. It gives these to the shared part through a small adapter.


## Acceptance criteria

- One set of copy and print events, documents, projections and services serves items and substances, with the subject kind recorded on each copy and print. The item-only and substance-only copy and print events, documents and services are removed.
- One lookup finds a copy by its QR code and returns its subject kind and identifier.
- The image upload, the write and stream helpers, and the catalog type services share their common code where the only difference is the catalog.
- The API paths, Siren actions, error codes, card PDFs and Management screens of MANAGER-06 and MANAGER-07 do not change, except where the decisions below agree otherwise.
- Local and test databases are recreated, because the copy events change. [SPEC-12](SPEC-12-greenfield-replacement.md) makes no data compatibility commitment.


## Decisions

To be agreed with the user before implementation: the shared event and document names, whether the copy and print API paths stay per catalog or become shared, which helpers are shared beyond copies and printing, and whether the QR lookup gets an API now or with its first consumer.


## Verification

- The existing item and substance copy, print, reprint and preview tests pass unchanged, apart from renamed internal types.
- New tests show that a QR code is unique across items and substances, that the lookup finds a copy of each kind, and that a print never mixes subject kinds.
- Concurrency tests for prints and copy changes run several times, as for MANAGER-06.
