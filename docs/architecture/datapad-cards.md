# Datapad cards

Datapad cards ([MANAGER-08](../specifications/legacy-features/manager-tabs/MANAGER-08-datapads-files.md)) are PDFs made by the backend with [Typst](https://typst.app), in the same sandbox as [item cards](item-cards.md). Each card is one copy of a datapad, with the copy's own QR code. A player scans the code and types the access code to open the datapad.

| Card | Default template | File |
|---|---|---|
| Datapad card | `Datapads/DatapadCards/datapad-cards.typ` | `datapad-cards.pdf` |

Cards print with the default template embedded in the backend. The template is read through the keyed `ICardTemplateService<DatapadCardDocument>` registered as `CardTemplateKeys.Datapad`, so uploading a datapad-card template ([SPEC-36](../specifications/SPEC-36-datapad-card-templates.md)) needs no change to printing.

## How a PDF is made

1. The datapad collection advertises `print-datapad-cards`, `reprint-datapad-cards` and `reprint-datapad-print` to administrators, and `preview-datapad-cards` to readers and administrators (see the [Siren API profile](siren-api-profile.md)).
2. `IDatapadPrintService` collects the cards: a print creates the copies first, a reprint reads existing copies, and a preview uses the sample QR code `00000000000000000000000000000000`. Archived datapads cannot be printed or previewed (`errors.datapadArchived`); their existing copies can be reprinted.
3. A print carries a `printId` chosen by the client. Sending the same print again returns the copies already made instead of making more; the same `printId` with other datapads or another count is refused with `errors.datapadPrintIdInUse`.
4. The renderer writes `cards.json` and runs Typst. The QR image is drawn by the backend (QRCoder) as SVG.

## The `cards.json` data

| Member | Type | Meaning |
|---|---|---|
| `language` | text | Two-letter language of the labels. |
| `labels` | object | Localized labels: `documentTitle`, `datapad`, `accessCode`, `description`. |
| `cards` | list | One entry per card, in print order. |

Each card:

| Member | Type | Meaning |
|---|---|---|
| `name` | text | The datapad's name. |
| `accessCode` | text | The access code as stored: upper case, at the time of printing. |
| `description` | text or `none` | The description, when set. |
| `qrCode` | text | The copy's QR code: 32 lower-case hexadecimal digits. |
| `qrSvg` | text | The QR code drawn as SVG; use `image(bytes(card.qrSvg), format: "svg")`. |
| `isArchived` | true/false | Whether the datapad is archived (only reprints include archived datapads). |

The folders, files and levels are not on the card: players read them on their device after opening the datapad. A card printed before the access code changed still shows the old code; reprint it to show the new one.

## Layout of the default template

An A4 page holds four cards; each row is one card, 105 × 74.25 mm per side, as on item cards.

- **Front:** “DATAPAD”, the name, the QR code and the access code in a fixed-width font.
- **Back:** the description, when set. Text that does not fit is shrunk, then cut with “…”.

The fixed-width font is DejaVu Sans Mono. If the Typst sandbox does not have it, Typst falls back to another font and the card still prints.
