# SPEC-36: Datapad card templates


## Purpose and scope

Let administrators replace the look of printed datapad cards with their own [Typst](https://typst.app) template, as [SPEC-29](SPEC-29-card-templates.md) does for character cards, [SPEC-32](SPEC-32-item-card-templates.md) for item cards, and [SPEC-33](SPEC-33-substance-card-templates.md) for ingredient and substance cards. [MANAGER-08](legacy-features/manager-tabs/MANAGER-08-datapads-files.md) ships the default datapad-card template and its card data; this specification adds uploading, checking, previewing, and resetting that template.

Split from MANAGER-08 by the user on 2026-12-01.


## Product model

- Datapad cards are one card kind with its own template.
- Every SPEC-29 rule applies: storage as an event-sourced change, the 256 KB limit, the empty-file refusal, the check with sample data before saving, the ban on packages and other files, preview before saving, download, and reset to the default.
- The template reads the card data and labels documented by MANAGER-08.
- Uploading or resetting the datapad-card template never changes another kind's template.


## Acceptance criteria

- The **Card templates** screen lists **Datapad cards** (Italian: **Cartellini dei datapad**) after the existing kinds, as **Default** or **Uploaded by** *name*, *date and time*, with the same actions and rights as character cards.
- Each upload is checked with sample datapad cards covering every field set, a very long name and description, no optional field, and an archived datapad.
- Printing uses the uploaded template, and the default after a reset.
- An uploaded template that fails on real data at print time gives `errors.cardRenderingFailed`.
- The API kind is `datapad` at `/api/v1/card-templates/datapad`; the download is `datapad-cards.typ` and the preview `datapad-cards-preview.pdf`.
- The template service is the shared keyed service of SPEC-33, registered once more for the datapad kind.
- Errors, localization, authorization, auditing and concurrency follow SPEC-29.


## Verification

- xUnit and integration tests cover the datapad-card kind as SPEC-29 does for character cards, and show that changing it leaves the other kinds unchanged.
- Management-client tests cover the new row of the Card templates screen and its reset text.
