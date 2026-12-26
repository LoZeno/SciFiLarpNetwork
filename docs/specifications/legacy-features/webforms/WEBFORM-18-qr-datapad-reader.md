# Web feature: QR datapad reader

> **Changed on 2026-12-26 (Phase G grooming):** see the note at the top of [WEBFORM-17](WEBFORM-17-manual-datapad-reader.md), which covers both readers.

**Legacy route:** `Holodischi\NewLetturaDischi.aspx`.

## Observed behavior

Scans a QR GUID, resolves it to a datapad, lists files with paging, and displays a selected file with a return-to-list action.

## Decisions

The decisions of [WEBFORM-17](WEBFORM-17-manual-datapad-reader.md) (approved 2026-12-18) apply: this row adds scanning to the one **Datapads** screen that WEBFORM-17 builds, and a deactivated card's QR code answers "This datapad no longer works."

- The **Type access code** field accepts both codes of a datapad card, so a keyboard-wedge scanner can type the QR code into it, and the shared scanner shows no field of its own.
  - The server tells them apart by length: a QR code has 32 hexadecimal digits, an access code 6–16 letters and digits ([MANAGER-08](../manager-tabs/MANAGER-08-datapads-files.md)).
  - A QR code entered there follows the rules of a scanned one, a deactivated card included.
- A known card of another kind, scanned or entered in that field, answers `errors.notADatapad`: “This is not a datapad.” (Italian “Questo non è un datapad.”). An unknown code answers `errors.codeNotRecognized` (WEBFORM-17).
  - Cards of another kind are item, substance and character cards. A network access card's code is a secret, so it answers like an unknown code.
- Text written like neither code, such as another QR code a player scans, is not recognized and does not count as a wrong access code, so scanning never stops a character from typing.
- After a refused code, the field selects it, so the next code a keyboard-wedge scanner types replaces it.

## Acceptance criteria

- Scanning a valid datapad code loads only that datapad's files; invalid or non-datapad codes show a recoverable error. A card of another kind answers `errors.notADatapad` and an unknown code `errors.codeNotRecognized`, with API tests.
- File selection shows the correct file and a return action restores the selected datapad's tree, with its open folders and sort.
- The datapad's folders and files are shown as a tree that expands and collapses and sorts by name or by creation date, by the rules of [MANAGER-08](../manager-tabs/MANAGER-08-datapads-files.md); returning from a file keeps the open folders and the sort. Locked gates follow [SPEC-37](../../SPEC-37-datapad-hacking.md).
- The user can retry, switch to manual code entry, and continue without camera access using CROSSCUT-01. A card's QR code entered through the **Type access code** field opens the same datapad as a scan, with an API test and a web client test.
- A deactivated card's QR code answers “This datapad no longer works.”; an archived datapad opens by QR code; an opening by QR code also records the card. Each has an API test.
- Every list, file and **Save to Storage** request checks the opening by the rule of [WEBFORM-17](WEBFORM-17-manual-datapad-reader.md).
  - After a card is deactivated, an opening made by scanning it answers “This datapad no longer works.”, while an opening made with another active card still works, with an API test for each.
- QR payloads are validated server-side and do not directly encode file contents or sensitive identifiers.
