# Ingredient and substance cards

Substance cards ([MANAGER-07](../specifications/legacy-features/manager-tabs/MANAGER-07-substances-ingredients.md)) are PDFs made by the backend with [Typst](https://typst.app), in the same sandbox as [item cards](item-cards.md). Each card is one copy of a substance, with the copy's own QR code. The substance's role picks the card kind:

| Role | Card | Default template | File |
|---|---|---|---|
| Ingredient | Ingredient card | `Substances/SubstanceCards/ingredient-cards.typ` | `ingredient-cards.pdf` |
| Medicine, toxin, drug | Substance card | `Substances/SubstanceCards/substance-cards.typ` | `substance-cards.pdf` |

Cards print with the template of their kind in use: the one an administrator uploaded ([SPEC-33](../specifications/SPEC-33-substance-card-templates.md)), or else the default template embedded in the backend.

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

Labels of ingredient cards: `documentTitle`, `ingredient`, `useMode`, `type`, `description`, `expires`. Labels of substance cards: `documentTitle`, `substance`, `useMode`, `type`, `description`, `effect`, `efficacy`, `expires`.

Each card:

| Member | Type | Card | Meaning |
|---|---|---|---|
| `substanceType` | text | both | The substance type's current name. |
| `name` | text | both | The substance's name. |
| `qrCode` | text | both | The copy's QR code: 32 lower-case hexadecimal digits. |
| `qrSvg` | text | both | The QR code drawn as SVG; use `image(bytes(card.qrSvg), format: "svg")`. |
| `useMode` | text | both | The use mode in the label language, for example “Contact”. |
| `description` | text or `none` | both | The description, when set. |
| `effect` | text or `none` | substance | The effect, when set. |
| `efficacy` | number | substance | The efficacy, 0 to 999. |
| `expiresOn` | text or `none` | both | The expiry date as `YYYY-MM-DD`, when set. |
| `isArchived` | true/false | both | Whether the substance is archived (only reprints include archived substances). |

User content is printed as entered; cost, rarity and the picture are not in the data.

## Layout of the default templates

An A4 page holds four cards; each row is one card, 105 × 74.25 mm per side, as on item cards. Text that does not fit is shrunk, then cut with “…”.

- **Ingredient card.** Front: “INGREDIENT”, the name, the QR code and the use mode. Back: the type, the description and the expiry date when set.
- **Substance card.** Front: “SUBSTANCE”, the QR code and the use mode, without the name, so players must identify the substance. Back: the name, the type, the description, the effect, the efficacy and the expiry date when set.

## Uploaded templates

Each kind's template follows every rule of the [character-card uploaded templates](character-cards.md#uploaded-templates), on its own stream: uploading or resetting one never changes the template of another card kind.

| Kind | API path | Sample cards | Download | Preview |
|---|---|---|---|---|
| Ingredient card | `/api/v1/card-templates/ingredient` | `SampleIngredientCards` | `ingredient-cards.typ` | `ingredient-cards-preview.pdf` |
| Substance card | `/api/v1/card-templates/substance` | `SampleSubstanceCards` | `substance-cards.typ` | `substance-cards-preview.pdf` |

An upload is checked by printing four made-up sample cards of its kind: one with every field set, one with very long text (the substance one also has efficacy 999), one with no optional field, and one archived substance. A template that passes this check but fails on real cards at print time answers `errors.cardRenderingFailed`.
