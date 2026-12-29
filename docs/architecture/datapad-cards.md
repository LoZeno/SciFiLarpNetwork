# Datapad cards

Datapad cards ([MANAGER-08](../specifications/legacy-features/manager-tabs/MANAGER-08-datapads-files.md)) are PDFs made by the backend with [Typst](https://typst.app), in the same sandbox as [item cards](item-cards.md). Each card is one copy of a datapad, with the copy's own QR code. The access code, printed on every card of the datapad, opens the datapad by itself ([WEBFORM-17](../specifications/legacy-features/webforms/WEBFORM-17-manual-datapad-reader.md)). Scanning a card's QR code is a separate way in ([WEBFORM-18](../specifications/legacy-features/webforms/WEBFORM-18-qr-datapad-reader.md)). Deactivating a card stops only its QR code, also for players who already opened the datapad with it; to stop the access code, change it on the datapad.

| Card | Default template | File |
|---|---|---|
| Datapad card | `Datapads/DatapadCards/datapad-cards.typ` | `datapad-cards.pdf` |

Cards print with the datapad-card template in use: the one an administrator uploaded ([SPEC-36](../specifications/SPEC-36-datapad-card-templates.md)), or else the default template embedded in the backend. The template is read through the keyed `ICardTemplateService<DatapadCardDocument>` registered as `CardTemplateKeys.Datapad`.

## How a PDF is made

1. The datapad collection advertises `print-datapad-cards`, `reprint-datapad-cards` and `reprint-datapad-print` to administrators, and `preview-datapad-cards` to readers and administrators (see the [Siren API profile](siren-api-profile.md)).
2. `IDatapadPrintService` collects the cards: a print creates the copies first, a reprint reads existing copies, and a preview uses the sample QR code `00000000000000000000000000000000`. Archived datapads cannot be printed or previewed (`errors.datapadArchived`); their existing copies can be reprinted.
3. A print carries a `printId` chosen by the client. Sending the same print again returns the copies already made instead of making more; the same `printId` with other datapads or another count is refused with `errors.datapadPrintIdInUse`.
   The **Workbench products** screen makes datapad cards too: `PrintProductsAsync` creates one new datapad and one copy for each product, in the transaction that marks the products as printed ([SPEC-72](../specifications/SPEC-72-workbench-datapads.md)).
4. The renderer writes `cards.json` and runs Typst with the template in use. The QR image is drawn by the backend (QRCoder) as SVG.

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

An A4 page holds four cards; each row is one card, 105 × 74.25 mm per side, with the front on the left and the back on the right. The sheet is printed on one side only, then cut and folded; unlike item cards, nothing is printed inside.

- **Front:** “DATAPAD”, the name, the QR code and the access code in a fixed-width font.
- **Back:** the description, when set. Text that does not fit is shrunk, then cut with “…”.

The fixed-width font is DejaVu Sans Mono. If the Typst sandbox does not have it, Typst falls back to another font and the card still prints.

## Uploaded templates

The datapad-card template follows every rule of the [character-card uploaded templates](character-cards.md#uploaded-templates), on its own stream: uploading or resetting it never changes the template of another card kind.

| API path | Sample cards | Download | Preview |
|---|---|---|---|
| `/api/v1/card-templates/datapad` | `SampleDatapadCards` | `datapad-cards.typ` | `datapad-cards-preview.pdf` |

An upload is checked by printing four made-up sample cards: one with every field set, one with a very long name and description and the longest access code, one with the shortest access code and no description, and one archived datapad. A template that passes this check but fails on real cards at print time answers `errors.cardRenderingFailed`. A print has already created its copies by then: fix or reset the template, then send the same print identifier again to print those copies without making more.
