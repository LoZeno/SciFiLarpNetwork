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

Approved with the user on 2026-12-01:

- The rows are titled **Ingredient cards** (Italian: **Cartellini degli ingredienti**) and **Substance cards** (Italian: **Cartellini delle sostanze**), listed after **Character cards** and **Item cards**.
- Reset asks: "Use the default ingredient-card template again? The uploaded template is removed." (Italian: "Usare di nuovo il modello predefinito dei cartellini degli ingredienti? Il modello caricato viene rimosso."), and the same with "substance-card" (Italian: "delle sostanze").
- The API kinds are `ingredient` at `/api/v1/card-templates/ingredient` and `substance` at `/api/v1/card-templates/substance`, with the same actions and rights as `character`.
- The downloads are `ingredient-cards.typ` and `substance-cards.typ`; the previews are `ingredient-cards-preview.pdf` and `substance-cards-preview.pdf`.
- The ingredient sample cards are four made-up ingredients: a *Glowmoss extract* (Botanical, Contact) with a description and an expiry date; one with a very long type, name and description (Inhalation) and an expiry date; *Iron filings* (Mineral, Inert) with no optional field; and an archived *Old spore dust* (Fungal, Ingestion) with a description only.
- The substance sample cards are four made-up substances: a *Stim-heal serum* (Medicine, Injection) with a description, an effect, efficacy 40 and an expiry date; one with a very long type, name, description and effect, efficacy 999 and an expiry date; a *Grey tonic* (Drug, Ingestion) with efficacy 0 and no optional field; and an archived *Old nerve agent* (Toxin, Inhalation) with a description only.
- The substance renderer takes the template source, like the item renderer. Each kind has its own stream. One shared template service is registered once per kind as a keyed service (`CardTemplateKeys`); printing picks the service from the card kind. Agreed with the user on 2026-12-01, replacing one service class per kind.
- The Management application already lists every kind the API returns; only the reset texts are added.


Changed by the user on 2026-12-24: the default cards are folded, two-sided, and have a code to type (MANAGER-07). Ingredient cards and substance cards now share one default template and the same card data, and stay two kinds with their own uploaded templates. The data only gained members and labels, so uploaded templates still work and keep their own layout until an administrator replaces or resets them.


Changed by the user on 2026-12-25: the default template prints “Ingredient” or “Substance”, the QR code and the use mode on the front, the description on the back, and the role (under the name) and the type inside (MANAGER-07). The description is a public field: it tells what the ingredient or substance looks like, not what it does, so a template may print it on the outside; the role, the type and the effect belong inside. The card data gained `role`; nothing was removed, so uploaded templates still work.


## Verification

- xUnit and integration tests cover the ingredient-card and substance-card kinds as SPEC-29 does for character cards, and show that changing one kind leaves the other kinds unchanged.
- Management-client tests cover the new rows of the Card templates screen.
