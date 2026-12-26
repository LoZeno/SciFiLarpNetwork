# Web feature: Identify an item

> **Changed on 2026-12-26 (Phase G grooming):** the result shows after a short wait, 5 seconds by default ([SPEC-63](../../SPEC-63-identification-wait.md)).

**Legacy route:** `IdentificaOggetti\NewIdentificaOggetti.aspx`.

## Observed behavior

Scans a QR GUID and displays the matching item's name, description, effect, type, expiry date, cost, charges, and optional image. Invalid GUIDs and non-item labels have distinct messages.

## Decisions

Approved with the user on 2026-12-18, during the backlog grooming before Phase F. The user approved the changes made during its review on 2026-12-18 and 2026-12-19.

- The **Identify item** screen is open to every signed-in character; it needs no skill, as in the legacy page, and its tile is always on home.
- It scans an item card's QR code ([CROSSCUT-01](../../CROSSCUT-01-qr-capture.md)); without a camera, the card is read with the still-image fallback of CROSSCUT-01.
- Changed by the user on 2026-12-24: the code to type printed on the card ([MANAGER-06](../manager-tabs/MANAGER-06-items-components.md)) can be entered instead, with **Type code** (Italian: **Digita codice**), and gives the same result as the QR code. The field also takes the QR code from a keyboard-wedge scanner.
- Changed by the user on 2026-12-24: the identified item opens in front of the scan panel, as a message or a news story does, and the scan panel goes back to its buttons.
- It shows the item's name, type, description, effect, charges, expiry and picture ([MANAGER-06](../manager-tabs/MANAGER-06-items-components.md)). Cost, rarity, components and copies are not shown: they are administrator data, and the components are the technical workbench's secret. The description is the public one: it tells what the item looks like, and players already read it on the outside of the card; the effect tells what it does.
- The picture comes from a read-only player route that this row adds, by the player media access rule of [WEBFORM-08](WEBFORM-08-personal-files.md): a character session is needed, and the identifier is sent only with an item the character has identified or made.
  - The administrator picture endpoint does not change.
- A card of another kind answers `errors.notAnItem`: “This is not an item.” (Italian “Questo non è un oggetto.”). An unknown code answers `errors.codeNotRecognized` ([WEBFORM-17](WEBFORM-17-manual-datapad-reader.md)).
- A deactivated copy is still identified, with a **Used up** mark.
- Cards of an archived item are identified as usual, because archiving only stops new cards.

## Acceptance criteria

- Every signed-in character can use the screen with no skill or flag, and its tile is always on home.
- A deactivated copy is still identified and shows a **Used up** mark.
- A card of an archived item is identified as usual, with an API test.
- A decoded item code resolves to the item's approved public/character-visible information and never exposes administrative-only fields.
- Invalid, unknown, and wrong-category codes show distinct, recoverable outcomes and clear stale item data. The codes are `errors.codeNotRecognized` and `errors.notAnItem`, with API tests.
- Optional image URLs are validated/served safely; missing images do not break the result.
- Users can scan again or use the CROSSCUT-01 still-image fallback, or type the code printed on the card, in any case and with or without spaces and hyphens; the same field takes a keyboard-wedge scanner. A typed code gives the same result as the QR code, with an API test.
- Text is safely rendered and locale-aware dates/numbers are used.
