# Ingredient and substance cards

Substance cards ([MANAGER-07](../specifications/legacy-features/manager-tabs/MANAGER-07-substances-ingredients.md)) are PDFs made by the backend with [Typst](https://typst.app), in the same sandbox as [item cards](item-cards.md). Each card is one copy of a substance, with the copy's own QR code and its own [code to type](item-cards.md#the-code-to-type). The substance's role picks the card kind:

| Role | Card | Default template | File |
|---|---|---|---|
| Ingredient | Ingredient card | `Substances/SubstanceCards/substance-cards.typ` | `ingredient-cards.pdf` |
| Medicine, toxin, drug | Substance card | `Substances/SubstanceCards/substance-cards.typ` | `substance-cards.pdf` |

Cards print with the template of their kind in use: the one an administrator uploaded ([SPEC-33](../specifications/SPEC-33-substance-card-templates.md)), or else the default template embedded in the backend. Both kinds share one default template and the same card data.

One print, reprint or preview holds one card kind; a selection of both is refused with `errors.mixedCardKinds`. A substance's role never changes, so the copies of one print always reprint on the same kind.

## How a PDF is made

1. The substance collection advertises `print-substance-cards`, `reprint-substance-cards` and `reprint-substance-print` to administrators, and `preview-substance-cards` to readers and administrators (see the [Siren API profile](siren-api-profile.md)).
2. `ISubstancePrintService` collects the cards and their kind: a print creates the copies first, a reprint reads existing copies, and a preview uses the sample QR code `00000000000000000000000000000000`.
3. The renderer writes `cards.json` and runs Typst with the template of the kind in use. The QR image is drawn by the backend (QRCoder) as SVG.

## The `cards.json` data

| Member | Type | Meaning |
|---|---|---|
| `language` | text | Two-letter language of the labels. |
| `labels` | object | Localized labels; see below. |
| `cards` | list | One entry per card, in print order. |

Both kinds have the labels `documentTitle`, `code`, `useMode`, `type`, `description`, `effect`, `efficacy` and `expires`. Ingredient cards also have `ingredient`, and substance cards `substance`; the default template prints neither, so the role's name is not on the card.

Each card:

| Member | Type | Meaning |
|---|---|---|
| `substanceType` | text | The substance type's current name. |
| `name` | text | The substance's name. |
| `qrCode` | text | The copy's QR code: 32 lower-case hexadecimal digits. |
| `code` | text | The copy's code to type, for example `7MJR-UKTX-YC5E`. |
| `qrSvg` | text | The QR code drawn as SVG; use `image(bytes(card.qrSvg), format: "svg")`. |
| `useMode` | text | The use mode in the label language, for example “Contact”. |
| `description` | text or `none` | The description, when set. |
| `effect` | text or `none` | The effect, when set. |
| `efficacy` | number | The efficacy, 0 to 999. |
| `expiresOn` | text or `none` | The expiry date as `YYYY-MM-DD`, when set. |
| `isArchived` | true/false | Whether the substance is archived (only reprints include archived substances). |

User content is printed as entered; cost, rarity and the picture are not in the data.

## Layout of the default template

The sheet is the one of [item cards](item-cards.md#layout-of-the-default-template): printed on both sides, turned on the long edge, four cards per sheet, cut, folded and stapled. Text that does not fit is shrunk, then cut with “…”. An uploaded template keeps its own layout until it is replaced or reset; the data only gained members and labels on 2026-12-24.

| Panel | Place in the PDF | Content |
|---|---|---|
| Front | Outside, right | The QR code only. |
| Back | Outside, left | The code to type, the use mode, the type, and the description when set. |
| Inside left | Inside, left | The name. |
| Inside right | Inside, right | The effect when set, the efficacy, and the expiry date when set. |

The outside never prints the name, the role or the effect: players identify the substance, or open the staple when they use it. The type is on the outside because the user chose so (2026-12-24). A type belongs to one role, so a type name such as “Nerve agent” tells players the role; administrators choose type names that do not give away more than they want.

## Uploaded templates

Each kind's template follows every rule of the [character-card uploaded templates](character-cards.md#uploaded-templates), on its own stream: uploading or resetting one never changes the template of another card kind.

| Kind | API path | Sample cards | Download | Preview |
|---|---|---|---|---|
| Ingredient card | `/api/v1/card-templates/ingredient` | `SampleIngredientCards` | `ingredient-cards.typ` | `ingredient-cards-preview.pdf` |
| Substance card | `/api/v1/card-templates/substance` | `SampleSubstanceCards` | `substance-cards.typ` | `substance-cards-preview.pdf` |

An upload is checked by printing four made-up sample cards of its kind: one with every field set, one with very long text (the substance one also has efficacy 999), one with no optional field, and one archived substance. A template that passes this check but fails on real cards at print time answers `errors.cardRenderingFailed`.
