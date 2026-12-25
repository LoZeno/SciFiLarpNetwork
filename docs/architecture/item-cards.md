# Item cards

Item cards ([MANAGER-06](../specifications/legacy-features/manager-tabs/MANAGER-06-items-components.md)) are PDFs made by the backend with [Typst](https://typst.app), in the same sandbox as [character cards](character-cards.md). Each card is one copy of an item, with the copy's own QR code and its own [code to type](#the-code-to-type). Cards print with the item-card template in use: the one an administrator uploaded ([SPEC-32](../specifications/SPEC-32-item-card-templates.md)), or else the default template embedded in the backend (`Items/ItemCards/item-cards.typ`).

## How a PDF is made

1. The item collection advertises `print-item-cards`, `reprint-item-cards` and `reprint-item-print` to administrators, and `preview-item-cards` to readers and administrators (see the [Siren API profile](siren-api-profile.md)).
2. `IItemPrintService` collects the cards: a print creates the copies first, a reprint reads existing copies (chosen ones, or every copy of one print), and a preview uses the sample QR code `00000000000000000000000000000000`.
3. The renderer writes `cards.json` and runs Typst with the item-card template in use, exactly as for character cards. The QR image is drawn by the backend (QRCoder) as SVG.

## Uploaded templates

The item-card template follows every rule of the [character-card uploaded templates](character-cards.md#uploaded-templates), at `/api/v1/card-templates/item`, on its own stream: uploading or resetting it never changes the template of another card kind. An upload is checked by printing four made-up sample cards (`SampleItemCards`): one with every field set, one with very long text, one with no optional field, and one archived item. Download the template in use as `item-cards.typ` to start a new one.

A template that passes the sample check can still fail on real cards. Printing then gives `errors.cardRenderingFailed`, with Typst's error in the server log. A print has already created its copies by then: fix or reset the template, then send the same print identifier again to print those copies without making more.

## The `cards.json` data

| Member | Type | Meaning |
|---|---|---|
| `language` | text | Two-letter language of the labels. |
| `labels` | object | Localized labels: `documentTitle`, `code`, `type`, `description`, `effect`, `charges`, `expires`. |
| `cards` | list | One entry per card, in print order. |

Each card:

| Member | Type | Meaning |
|---|---|---|
| `itemType` | text | The item type's current name. |
| `name` | text | The item's name. |
| `qrCode` | text | The copy's QR code: 32 lower-case hexadecimal digits. |
| `code` | text | The copy's code to type, for example `7MJR-UKTX-YC5E`. |
| `qrSvg` | text | The QR code drawn as SVG; use `image(bytes(card.qrSvg), format: "svg")`. |
| `description` | text or `none` | The public description, when set: what the item looks like, not what it does. |
| `effect` | text or `none` | The effect, when set: what it does. Keep it off the outside of the card. |
| `charges` | number or `none` | The charges, when set. |
| `expiresOn` | text or `none` | The expiry date as `YYYY-MM-DD`, when set. |
| `isArchived` | true/false | Whether the item is archived (only reprints include archived items). |

User content is printed as entered; cost, rarity and the picture are not in the data.

## Layout of the default template

A sheet is an A4 page printed on both sides, turned on the long edge, so the PDF always has an even number of pages: each odd page is the outside of up to four cards and the page after it is their inside. Each row is one card, two panels of 105 × 74.25 mm. Cut out along the solid lines, fold along the dashed line like a book, and staple the card shut. The two pages need no reordering, because turning the paper on its long edge puts the left half of the inside behind the right half of the outside.

| Panel | Place in the PDF | Content |
|---|---|---|
| Front | Outside, right | The type and the QR code. |
| Back | Outside, left | The code to type, and the public description and the charges, each when set. |
| Inside left | Inside, left | The name. |
| Inside right | Inside, right | The effect and the expiry date, each when set. |

The outside never prints the name or the effect. The description is public: it tells what the item looks like, and every player sees it when they pick up the card.

Text that does not fit is shrunk, then cut with “…”, as on character cards. The charges and the expiry date are never cut. An uploaded template keeps its own layout until it is replaced or reset; `code` and the labels `code` and `type` were added to the data on 2026-12-24, and nothing was removed.

## The code to type

Each item and substance card has a code to type for when its QR code cannot be scanned. It works exactly like scanning the QR code: it is fixed, belongs to that one copy, is not tied to an event, and a deactivated copy is shown as used up.

- It has 12 characters in three groups of four, from the letters and digits without 0, O, 1, I and L, as on [network access cards](access-cards.md). Case, spaces and hyphens do not matter when it is typed.
- `CopyCodes` makes it from the copy's identifier, which the QR code also holds: the first 59 random bits, written in base 31. It is not stored, so a card printed before the code existed gets one with a reprint, and a reprint always shows the same code.
- `ICopyLookup.FindByCodeAsync` finds the copy again with a range over the identifiers that start with those bits.
- 59 bits are too many to guess, so wrong codes are not limited.
