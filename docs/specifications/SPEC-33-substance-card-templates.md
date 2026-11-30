# SPEC-33: Ingredient and substance card templates


## Purpose and scope

Let administrators replace the look of printed ingredient cards and substance cards with their own [Typst](https://typst.app) templates, as [SPEC-29](SPEC-29-card-templates.md) does for character cards and [SPEC-32](SPEC-32-item-card-templates.md) does for item cards. [MANAGER-07](legacy-features/manager-tabs/MANAGER-07-substances-ingredients.md) ships the default ingredient-card and substance-card templates and their card data; this specification adds uploading, checking, previewing, and resetting those templates.

Split from MANAGER-07 by the user on 2026-11-30.


## Product model

- Ingredient cards and substance cards are two card kinds, each with its own template. MANAGER-07 chooses the kind from the substance's role: ingredients print on ingredient cards; medicines, toxins and drugs print on substance cards.
- Every SPEC-29 rule applies to each kind: storage as an event-sourced change, the 256 KB limit, the empty-file refusal, the check with sample data before saving, the ban on packages and other files, preview before saving, download, and reset to the default.
- Each template reads the card data and labels documented by MANAGER-07 for its kind.
- Uploading or resetting one kind's template never changes another kind's template.


## Acceptance criteria

- The **Card templates** screen in the Management application lists **Ingredient cards** and **Substance cards** next to **Character cards** and **Item cards**, each as **Default** or **Uploaded by** *name*, *date and time*, with the same actions and rights as character cards.
- Each upload is checked with sample cards of its kind, covering every field set, very long names and text, no optional field, and an archived substance.
- Printing uses the uploaded template of each kind, and the default after a reset.
- An uploaded template that fails on real data at print time gives `errors.cardRenderingFailed`, as for character and item cards.
- Errors, localization, authorization, auditing and concurrency follow SPEC-29.


## Decisions

To be agreed with the user before implementation: the row titles in Italian, the reset questions, the API kinds and paths, the download and preview file names, and the exact sample cards.


## Verification

- xUnit and integration tests cover the ingredient-card and substance-card kinds as SPEC-29 does for character cards, and show that changing one kind leaves the other kinds unchanged.
- Management-client tests cover the new rows of the Card templates screen.
