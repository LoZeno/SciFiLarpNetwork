# SPEC-32: Item-card templates


## Purpose and scope

Let administrators replace the look of printed item cards with their own [Typst](https://typst.app) template, as [SPEC-29](SPEC-29-card-templates.md) does for character cards. [MANAGER-06](legacy-features/manager-tabs/MANAGER-06-items-components.md) ships the default item-card template and the item-card data; this specification adds uploading, checking, previewing, and resetting an item-card template.

Split from MANAGER-06 by the user on 2026-11-25.


## Product model

- Every SPEC-29 rule applies to the **item card** kind, with its own template: storage as an event-sourced change, the 256 KB limit, the empty-file refusal, the check with sample data before saving, the ban on packages and other files, preview before saving, download, and reset to the default.
- The item-card template reads the item-card data and labels documented by MANAGER-06.
- Uploading or resetting one kind's template never changes another kind's template.


## Acceptance criteria

- The **Card templates** screen in the Management application lists **Item cards** next to **Character cards**, as **Default** or **Uploaded by** *name*, *date and time*, with the same actions and rights as character cards.
- An item-card upload is checked with sample item cards: one with every field set, one with very long names and text, one with no optional field, and one of an archived item.
- Printing item cards uses the uploaded item-card template, and the default after a reset.
- Errors, localization, authorization, auditing and concurrency follow SPEC-29.


## Decisions

Approved with the user on 2026-11-28:

- The row is titled **Item cards** (Italian: **Cartellini degli oggetti**).
- Reset asks: "Use the default item-card template again? The uploaded template is removed." (Italian: "Usare di nuovo il modello predefinito dei cartellini degli oggetti? Il modello caricato viene rimosso.")
- Each row of the Card templates screen has its own title, state, and four buttons. The screen has one status line. Typst's error box is shown under the row whose file was rejected.
- The API kind is `item`, at `/api/v1/card-templates/item`, with the same actions and rights as `character`.
- The download is `item-cards.typ`; the preview is `item-cards-preview.pdf`.
- The sample cards are four made-up items: a *Field medkit* (Medical) with a description, an effect, 3 charges, and an expiry date; one with a very long type, name, description and effect, 999 charges, and an expiry date; a *Plasma cutter* (Tool) with no optional field; and an archived *Old blaster* (Weapon) with a description only.
- An uploaded template that fails on real data at print time gives `errors.cardRenderingFailed`, as for character cards.


Changed by the user on 2026-12-24: the default template prints folded two-sided cards with a code to type (MANAGER-06). The card data gained `code`, and the labels gained `code` and `type`; nothing was removed, so uploaded templates still work and keep their own layout until an administrator replaces or resets them.


Changed by the user on 2026-12-25: the default template prints the type above the QR code on the front, and the description and the charges on the back (MANAGER-06). The description is a public field: it tells what the item looks like, not what it does, so a template may print it on the outside; the effect belongs inside. The card data did not change.


## Verification

- xUnit and integration tests cover the item-card kind as SPEC-29 does for character cards, and show that changing one kind leaves the other unchanged.
- Management-client tests cover the second row of the Card templates screen.
