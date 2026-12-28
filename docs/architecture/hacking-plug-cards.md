# Hacking plug cards

Hacking plug cards ([SPEC-27](../specifications/SPEC-27-hacking-plugs.md)) are folded cards that are stuck to the prop of a hacking plug. Each carries the plug's **code**, as a QR image outside and as text inside. They are PDFs made by the backend with [Typst](https://typst.app), in the same sandbox as [character cards](character-cards.md).

| Card | Default template | File |
|---|---|---|
| Hacking plug card | `HackingPlugs/PlugCards/plug-cards.typ` | `plug-cards.pdf` |

Cards print with the plug-card template in use: the one an administrator uploaded, or else the default template embedded in the backend. The template is read through the keyed `ICardTemplateService<PlugCardDocument>` registered as `CardTemplateKeys.Plug`.

## Codes and printing

- A code is 16 characters in four groups, such as `K7QM-3XRP-W9TD-H4VN`. Input is accepted in any case, with or without spaces and hyphens. The QR code holds the code as printed.
- As with [network access cards](access-cards.md), every print makes new codes, and only the hash of a code is stored (`HackingPlugSecretDocument`). A plug whose card was never printed has no code: the API says so with `hasCode`, and the Management application marks the plug **(No code yet)** in the list and in the print dialog.
- `PlugCardPrintService` opens the stream of every plug for writing, makes the codes, and renders the PDF. Only then does it append `HackingPlugCodeRegenerated` to each stream and save the hashes, in one transaction. So a failed render leaves the older cards working.
- A plug that is changed or used during a print makes the whole print answer `errors.concurrentChange`, and no code changes. A save that PostgreSQL refuses answers `errors.plugCardsNotSaved` and changes no code; it is logged with its SQL state but no command parameters, so no code hash reaches the log. When the connection to the database is lost during the save, or PostgreSQL ends it, for example because it shuts down, the codes may have been saved, so the answer is an unexplained server error (`errors.internalServerError`) and the application warns that the older cards may no longer work.
- A print holds 1 to 200 plugs, in the order asked for; a plug named twice is printed once.
- A preview uses the sample code `XXXX-XXXX-XXXX-XXXX` for every card and saves nothing.

## The `cards.json` data

| Member | Type | Meaning |
|---|---|---|
| `language` | text | Two-letter language of the texts: `en` or `it`. |
| `labels` | object | Localized labels: `documentTitle`, `kind`, `strength`, `usageMode`, `uses`, `code`. |
| `cards` | list | One entry per card, in print order. |

Each card:

| Member | Type | Meaning |
|---|---|---|
| `name` | text | The plug's name. |
| `kind` | text | The localized kind: guarantee or boost. |
| `strength` | text | The localized level, or the levels a boost adds and its ceiling difficulty. |
| `usageMode` | text | The localized use: single use, limited uses or permanent. |
| `uses` | number or `null` | The uses left when the card is printed, for a limited plug only. |
| `code` | text | The code as printed: upper case with hyphens. |
| `qrSvg` | text | The code drawn as an SVG QR image (QRCoder); use `image(bytes(card.qrSvg), format: "svg")`. |

## Layout of the default template

Print on both sides of A4 paper, turned on the long edge. A sheet holds four cards of 210 × 74.25 mm, which fold in the middle to 105 × 74.25 mm. The odd pages of the PDF are the outside, with thin cut lines and a dashed fold line. The even pages are the inside.

- **Front (outside, right half):** the name in bold, and the QR code.
- **Back (outside, left half):** empty, to be stuck to the prop.
- **Inside, left:** kind, strength, use, and the number of uses when there is one.
- **Inside, right:** the code in a fixed-width font (DejaVu Sans Mono).

A long name shrinks and may break anywhere, so it never crosses the fold.

## Uploaded templates

The plug-card template follows every rule of the [character-card uploaded templates](character-cards.md#uploaded-templates), on its own stream: uploading or resetting it never changes the template of another card kind.

| API path | Sample cards | Download | Preview |
|---|---|---|---|
| `/api/v1/card-templates/plug` | `SamplePlugCards` | `plug-cards.typ` | `plug-cards-preview.pdf` |

An upload is checked by printing four made-up cards: a guarantee plug with limited uses, a boost plug with a very long name and large numbers, a permanent plug, and a single-use one.
