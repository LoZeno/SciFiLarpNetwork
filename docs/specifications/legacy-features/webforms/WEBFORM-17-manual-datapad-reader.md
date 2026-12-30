# Web feature: Manual datapad reader

> **Changed on 2026-12-26 (Phase G grooming).** For both datapad readers:
>
> - A protected datapad and a locked folder or file are hacked on the **Computer** screen, not here. What a character has hacked opens here too, for that character, until the game day ends ([SPEC-37](../../SPEC-37-datapad-hacking.md)).
> - The screen marks a read-only datapad with **Read-only**, and offers **Delete** on a read-write one, on open folders in the tree and in an open file ([SPEC-66](../../SPEC-66-datapads-as-drives.md)).
> - Datapads are encrypted on the **Computer** screen ([SPEC-67](../../SPEC-67-datapad-encryption.md)).

**Legacy route:** `Holodischi\LetturaDischi.aspx`.

## Observed behavior

Accepts a manually entered datapad access code, lists files on the matching disk, and displays the selected file. The legacy query assumes the code resolves to a disk and does not provide a robust invalid-code result.

## Decisions

Approved with the user on 2026-12-18, during the backlog grooming before Phase F. The user approved the changes made during its review on 2026-12-18 and 2026-12-19. These decisions apply to both datapad readers; [WEBFORM-18](WEBFORM-18-qr-datapad-reader.md) refers here.

- There is one **Datapads** screen (Italian: **Datapad**), scan first, with **Type access code** below, as on network sign-in. This row builds it with the access code; row 76 adds the scan.
- Every signed-in character can use it; it needs no skill, and its tile is always on home.
- After 10 unknown access codes within a minute, the server refuses every typed access code from that character until the minute has passed, right ones included, so short codes chosen by game masters cannot be guessed with a word list.
  - It answers `errors.tooManyAccessCodeAttempts`: “Too many wrong codes. Wait a minute and try again.” (Italian “Troppi codici errati. Attendi un minuto e riprova.”).
  - Known codes never count, and QR codes are never limited.
- The tree follows [MANAGER-08](../manager-tabs/MANAGER-08-datapads-files.md): expand, collapse, sort by name or by creation date. Returning from a file keeps the open folders and the sort.
- A protected datapad (hacking difficulty above 0) shows its name and **Protected**, with no tree, until the character hacks it on the **Computer** screen ([SPEC-37](../../SPEC-37-datapad-hacking.md)).
- A locked gate folder or file shows its name and a lock; nothing inside it is sent to the client.
- A deactivated card's QR code answers "This datapad no longer works."
  - The access code still opens the datapad, because it belongs to the datapad, not to a card.
  - Deactivating a card stops only its QR code; the access code is printed on every card, so the MANAGER-08 deactivate confirmation reminds game masters to change the datapad's access code to stop the code printed on its cards, and that every other active card still opens the datapad by QR code until it is deactivated too (built with row 75).
- An archived datapad still opens, by QR code and by access code: archiving only stops printing new cards ([MANAGER-08](../manager-tabs/MANAGER-08-datapads-files.md)), as an archived condition's sample codes still answer. To take a datapad out of play, game masters deactivate its cards and change its access code.
- An opening belongs to the character session that made it, and keeps the card or the access code it used.
  - Every later request for the tree, a file or **Save to Storage** names the opening, and the server checks that it belongs to this session and that its card is still active, or its access code is still the datapad's current one.
  - Otherwise it answers “This datapad no longer works.” and sends nothing.
  - So stopping the codes also stops players who already have the datapad open; copies they saved stay theirs.
- “This datapad no longer works.” is `errors.datapadNoLongerWorks` everywhere (Italian “Questo datapad non funziona più.”). An unknown or malformed code answers `errors.codeNotRecognized`: “This code is not recognized.” (Italian “Questo codice non è riconosciuto.”); the identification and workbench screens use the same code.
- Each open file offers **Save to Storage**, which copies its title and body to the top folder of the Storage of the signed-in network ([WEBFORM-08](WEBFORM-08-personal-files.md)).
  - The copy follows the WEBFORM-08 copy rules.
  - Files behind locked gates cannot be copied until Phase G.
- Each opening of a datapad is recorded with the character, the datapad, the card when scanned, and the time. A Management view of these records is not part of these rows.

## Acceptance criteria

- Users can enter a datapad code and view only files permitted by its configured access rules.
- The datapad's folders and files are shown as a tree that expands and collapses and sorts by name or by creation date, by the rules of [MANAGER-08](../manager-tabs/MANAGER-08-datapads-files.md). Locked gates follow [SPEC-37](../../SPEC-37-datapad-hacking.md).
- Unknown, malformed, expired, or unauthorized codes produce a clear generic result and never an unhandled server error. A stopped datapad answers `errors.datapadNoLongerWorks` and an unknown code `errors.codeNotRecognized`, with API tests and a web client test of the texts.
- Selecting a file displays its title and content safely; returning to the list preserves the selected datapad.
- Access checks occur server-side and are auditable where game rules require it.
- After 10 unknown access codes within a minute, the next typed code is refused with `errors.tooManyAccessCodeAttempts`, even a right one, while opening known codes is never limited, with API tests.
- The manual code path remains available as a fallback if QR capture is unavailable.
- A protected datapad shows its name and **Protected**, with no tree; a locked gate shows its name and a lock, and nothing inside it is sent.
- A deactivated card's QR code answers “This datapad no longer works.”; the access code still opens the datapad until an administrator changes it; the deactivate confirmation says so. The QR code's answer is built with row 76.
- An archived datapad opens by access code, with an API test, and by QR code (built with row 76, [WEBFORM-18](WEBFORM-18-qr-datapad-reader.md)).
- After the access code changes, an opening made with the old code lists nothing, reads nothing and copies nothing, and answers “This datapad no longer works.”
  - The same requests are refused without an opening, or with one from another session.
  - Each has an API test; row 76 adds one for a card deactivated after it was scanned.
- **Save to Storage** copies an open file to the top folder of the signed-in network's Storage, with no level of its own, with its pictures and videos, by the WEBFORM-08 copy rules (numbered title suffix, `errors.storageFull`); files behind locked gates cannot be copied.
- Every opening is recorded with the character, the datapad and the time; the card, when scanned, is added with row 76.
