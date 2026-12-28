# Network access cards

Network access cards ([SPEC-44](../specifications/SPEC-44-network-access-cards.md)) are printed in-game identity cards. Each carries an **access code**, as a QR image and as text, that signs its character in to the networks it may use ([SPEC-43](../specifications/SPEC-43-network-sign-in.md)). They are PDFs made by the backend with [Typst](https://typst.app), in the same sandbox as [character cards](character-cards.md).

| Card | Default template | File |
|---|---|---|
| Network access card | `AccessCards/AccessCardTemplate/access-cards.typ` | `access-cards.pdf` |

Cards print with the access-card template in use: the one an administrator uploaded, or else the default template embedded in the backend. The template is read through the keyed `ICardTemplateService<AccessCardDocument>` registered as `CardTemplateKeys.Access`.

## Access codes

- A code is 12 characters from `23456789ABCDEFGHJKMNPQRSTUVWXYZ`, shown as `XXXX-XXXX-XXXX` (for example `K7QM-3XRP-W9TD`) and made with a cryptographically secure generator. Input is accepted in any case, with or without spaces and hyphens (`AccessCodeText`, which shares `GroupedCodeText` with the registration codes of [device registration](device-registration.md)).
- A character has at most one code per event. Each (event, character) pair is an event stream whose id is made from the SHA-256 of both identifiers (`AccessCodeStreams`), so the same pair always lands on the same stream.
- Each print appends `AccessCodeIssued(EventId, CharacterId, OccurredAtUtc)`, attributed to the administrator. The event holds neither the code nor its hash. The inline `AccessCodeProjection` keeps `AccessCodeDocument` (event, character, who issued it, when).
- `AccessCodeSecretDocument` keeps the SHA-256 hash of the current code, keyed by the stream id, with a unique index on the hash. Each print overwrites it, so the previous code stops working in the same transaction. Codes are never in events, logs, URLs or API responses; nobody can read one back through the application. While a PDF renders, the plain codes sit for a moment in the renderer's private temporary folder (`cards.json`, `cards.pdf`), which is then removed. If removal fails, for example because a virus scanner holds a file, a warning names the folder so the operator can delete it.
- The preview code `XXXX-XXXX-XXXX` is never issued: the generator skips it, as it skips any code already stored or made earlier in the same print.
- `IAccessCodeService.FindAsync(code, gameDay)` finds the holder (character and event) of a current code when `gameDay` is one of the event's days. Working out the game day, and the other sign-in rules, belong to SPEC-43.

## How a PDF is made

1. An event advertises `preview-access-cards` to readers and administrators, and `print-access-cards` to administrators, whatever its status (see the [Siren API profile](siren-api-profile.md)). The request body is `{characterIds}`, in print order; responses carry `Cache-Control: no-store`.
2. `IAccessCardPrintService` loads the event and the characters and checks the selection: none (`errors.noCharactersSelected`), more than 200 (`errors.tooManyCharacters`), unknown ones (`errors.unknownCharacters` with their identifiers), or characters not registered for the event (`errors.notRegistered`). Each card's validity is the character's first and last registered day.
3. A print opens every character's stream for writing, makes the new codes and stores their hashes in the session, then renders. Only when the PDF is made are the events appended and the session saved. If rendering fails (`errors.cardRenderingFailed`), nothing is saved and the cards already printed keep working.
4. Two prints for the same character race on the stream version: the first to save wins, the other answers `errors.concurrentChange`. A save that PostgreSQL refuses answers `errors.accessCardsNotSaved` and logs a warning with the event, the exception and its SQL state, but no command parameters, so no code hash reaches the log. When the connection to the database is lost during the save, or PostgreSQL ends it, for example because it shuts down, the codes may have been saved, so the answer is an unexplained server error (`errors.internalServerError`).
5. A preview uses the sample code for every card and saves nothing.

The Management application asks where to save the PDF before it sends the print, so cancelling the file picker changes no code. It then locks the chosen file without emptying it: a file open in another program fails before the print, says no code changed, and keeps its content. The file is emptied and written only once the PDF arrives; a file the app created is removed again if the print is refused. If writing still fails after the print, the dialog says the codes were replaced and the cards must be printed again. If the connection is lost or times out during the print, or the server answers with an error it does not explain (any 5xx), the server may already have saved the new codes, so the dialog names both causes and says the old cards may no longer work and the cards should be printed again. Three server errors are known to change no code and show their own text instead: `errors.cardRenderingFailed`, `errors.accessCardsNotSaved` and `errors.plugCardsNotSaved`. A new error code of that kind must be added to `CardPrintViewModel.NothingChangedCodes`. If the dialog is closed during a print, the result or the error is shown in the screen's status message when the print ends. Exporting participant cards uses the same save path (`PdfFileWriter`).

## The `cards.json` data

| Member | Type | Meaning |
|---|---|---|
| `language` | text | Two-letter language of the labels: `en` or `it`. |
| `labels` | object | Localized labels: `documentTitle`, `card`, `validity`, `accessCode`. |
| `cards` | list | One entry per card, in print order. |

Each card:

| Member | Type | Meaning |
|---|---|---|
| `characterNumber` | number | The character's running number. |
| `title` | text or `null` | The character's title, when set. |
| `characterName` | text | The character's name. |
| `eventName` | text | The event's name. |
| `validity` | `{from, to}` | The character's first and last registered day of the event, as `YYYY-MM-DD`. |
| `accessCode` | text | The code as printed: upper case with hyphens. |
| `qrSvg` | text | The code drawn as an SVG QR image (QRCoder); use `image(bytes(card.qrSvg), format: "svg")`. |

## Layout of the default template

An A4 page holds four cards; each row is one card, front on the left and back on the right, 105 × 74.25 mm per side, with thin cut lines.

- **Front, left:** the QR code.
- **Front, right, from the top:** "NETWORK ACCESS CARD", the event's name, the running number and title, the name in bold, and "Valid: from – to".
- **Back:** "ACCESS CODE" and the code in a fixed-width font (DejaVu Sans Mono; if the sandbox lacks it, Typst falls back to another font). It is on the back so that nobody can read it while the player holds the QR code up to a webcam.

Text that does not fit shrinks, then is cut with "…".

## Uploaded templates

The access-card template follows every rule of the [character-card uploaded templates](character-cards.md#uploaded-templates), on its own stream: uploading or resetting it never changes the template of another card kind.

| API path | Sample cards | Download | Preview |
|---|---|---|---|
| `/api/v1/card-templates/access` | `SampleAccessCards` | `access-cards.typ` | `access-cards-preview.pdf` |

An upload is checked by printing four made-up cards: one with every field set, one with a very long title, name and event name, one without a title, and one valid for a single day.
