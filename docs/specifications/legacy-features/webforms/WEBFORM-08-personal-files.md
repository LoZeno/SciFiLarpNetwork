# Web feature: Personal files

> **Changed by [SPEC-73](../../SPEC-73-encryption-effort.md) (2026-12-30):** a file enters an encrypted folder only after a new encryption game, and closing the pop-over no longer cancels a request that a helper has opened. Where the two differ, SPEC-73 holds.

> **Changed on 2026-12-26 (Phase G grooming).** Where this page differs, these apply:
>
> - A Storage has its **own protection level**, separate from the inbox's. The **Encrypt** pop-over, the move warning and the **Save to Storage** warning compare with it, instead of counting the top of the Storage as 0 ([SPEC-69](../../SPEC-69-inbox-and-storage-protection.md)).
> - The helper chooses the level to give, from 1 to their own, and an opened request lasts longer ([CROSSCUT-04](../../CROSSCUT-04-hacking-simulation-rules-update.md)).
> - What hackers see and reach is in [SPEC-68](../../SPEC-68-network-breach.md) and [WEBFORM-11](WEBFORM-11-hacked-files.md).

**Legacy route:** `CartellaPersonale\FilePersonali.aspx`.

This feature precedes WEBFORM-33 because messaging can copy messages into the authenticated character's personal files.

## Observed behavior

For the signed-in character, lists saved files, allows creating a title/body file, stores line breaks and an optional encryption level, and displays a selected file. The legacy decryption-success callback is unimplemented.

## Product additions

Approved with the user on 2026-12-02. Personal files work like datapad files ([MANAGER-08](../manager-tabs/MANAGER-08-datapads-files.md)) and reuse its shared tree part:

- A character's personal files can be organized in folders, with the MANAGER-08 rules for names, uniqueness within a folder, moving, removing only empty folders, and the 200-item limit (per Storage, as MANAGER-08 sets it per datapad), and no limit on depth.
- They are shown as a tree that expands and collapses and sorts by name, by creation date (oldest first) or by last change (newest first), folders first, with the MANAGER-08 defaults.
  - A last change is an add, an edit or a rename; a move is not, and a folder does not change when the files inside it do.
  - Each row shows its date: the creation date while sorted by creation, otherwise the last change.
- Folders and files have an encryption level that works as a gate from the parent down, by the rule of [SPEC-37](../../SPEC-37-datapad-hacking.md).
  - The owner always sees their own files; gates apply to other characters, after a breach.
  - The top of the tree has the level of the Storage ([SPEC-69](../../SPEC-69-inbox-and-storage-protection.md)), and [WEBFORM-11](WEBFORM-11-hacked-files.md) applies the gates.
- Administrators read them in the Management application through [SPEC-39](../../SPEC-39-management-personal-files.md).

## Legacy encryption

Analysed in the Holonet3 repository on 2026-12-18 (`Informatica\Criptazione.ascx.cs`, `Informatica\Decriptazione.ascx.cs`, `Utilities\Encryption.cs`, `CartellaPersonale\FilePersonali.aspx.cs`):

- The new-file form had an **Encrypt** box. It asked for a character number and that character's password, so another character could encrypt the file. That character needed the skill CRITTOGRAFIA I; the level was 2 with it, 3 with CRITTOGRAFIA II as well, and 4 with CRITTOGRAFIA III as well. There was no choice of level.
- A fake progress bar (33 %, 66 %, 99 %) ran before the file was saved with that level, faster at higher levels.
- On a hacked account, an encrypted body showed as random capital letters of the same length. A decrypter with CRITTOGRAFIA II or III had a chance of `10 + 20 × decrypter level − 10 × file level` percent, at least 1 %. Success on files was never implemented.

## Decisions

Approved with the user on 2026-12-18, during the backlog grooming before Phase F. The user approved the changes made during its review on 2026-12-18 and 2026-12-19.

### Storage

- Personal files belong to a **Storage** (Italian: **Archivio**), not to the character directly. A character has one Storage in each network it has, so a double agent keeps each cover's files apart, and a breach of one network never reaches another network's files.
- A Storage exists for every network the character has, with no checkbox; it has no name or address.
  - It has its own random GUID, different on every network and never derived from the character's identifiers; it stays the same when the network is lost and regained. Phase G shows it to hackers when the character has no open inbox there ([SPEC-68](../../SPEC-68-network-breach.md)) (decided with the user on 2026-12-18).
  - The GUID is created and stored once, when the Storage is first needed: its owner first opens it, or its first folder or file is added.
  - Listing targets for hackers only reads GUIDs and never creates one, because a Storage shown by its GUID already holds something (SPEC-68).
  - Two first uses at the same time store one GUID.
  - This covers new characters, added networks, characters older than this row, and a PC's default network, which is not stored on the character (SPEC-48), also after Make default.
  - Losing a network closes its Storage and keeps its files; regaining the network reopens the same Storage.
- **Make default** ([MANAGER-11](../manager-tabs/MANAGER-11-networks.md)) never closes a Storage that holds folders or files that are not removed: in the same command, its character keeps the old default network, as [SPEC-48](../../SPEC-48-character-networks-inboxes.md) already does for an open inbox.
  - It applies only to a character that still has that network when the command runs: files in a closed Storage never bring back a network an administrator removed.
  - The confirmation counts each such character once.
  - Adding the first item to a Storage on the default network is guarded against a concurrent Make default, as opening an inbox there is.
  - The inbox guard writes to the one network-default record, so two openings at the same moment also conflict with each other. That is fine for a few administrators, not for players: a first item conflicts only with Make default, never with another character's first item. Row 68 chooses how.
- Storage and inbox are independent (decided with the user on 2026-12-18).
  - A character has a Storage on every network it has, but an inbox only where the Management application sets one.
  - A hack can reach a Storage on a network where the character has no inbox; it is one more choice in the same list as inboxes ([WEBFORM-11](WEBFORM-11-hacked-files.md)).
- A Storage opens only on its own network: a character signed in to a network sees only that network's Storage. Copies of messages (WEBFORM-33) go to the Storage of the network the message was read on.

### Content

- A file has a title and a body in content Markdown, written with the editor of [WEBFORM-34](WEBFORM-34-contacts.md). The body follows the datapad file body rules of [MANAGER-08](../manager-tabs/MANAGER-08-datapads-files.md): required, up to 20,000 characters, so every datapad file and message fits in a Storage file (decided with the user on 2026-12-18).
- Players cannot upload pictures or videos.
- A copy keeps the pictures and videos placed in its source by game masters (**Copies** below).
  - Copies are editable; existing pictures and videos stay, and no new ones can be added: the server refuses a player-written file body that places any picture or video the file did not already have, with `errors.playerMediaNotAllowed`.
- Personal files take part in the media in-use check of [SPEC-35](../../SPEC-35-shared-media-library.md): a picture or video placed in a personal file that is not removed cannot be removed from the library.
  - A removed personal file no longer counts as using its media.
  - Many players can save the same picture at the same moment, so a save that places a media item never fails because another save places it too; only the removal of that item conflicts. This holds for every feature that places media, and row 68 makes the change in the shared in-use check.
- Personal files use media but are never an upload origin.
  - Today one list names both the origins and the features that use media; row 68 separates them, so the history records personal files as the user of an item, while uploads and the Management origin filter keep News, Datapads and Messages ([SPEC-35](../../SPEC-35-shared-media-library.md)).
- **Player media access**. This row adds a read-only player route for the content of library pictures and videos, used by every player screen that shows content Markdown.
  - It needs a character session.
  - Any signed-in character can load an item by its identifier; players get no list or search of the library, and receive identifiers only inside content they may read.
  - The administrator media endpoint does not change.
- The owner can edit title and body, move, and remove files and folders by the shared tree rules; removing asks for confirmation and the history keeps the item.
  - As in MANAGER-08, a removed folder or file stays in the Storage record, marked, so its identifier is never used again; a removed file keeps no body and no media there, and only the event history keeps them.
  - When a move would lower the effective level (the highest level on the path) of the moved file or folder, or of anything inside the folder, the player is shown the old and new level of the moved item and must confirm. Built with row 86.
  - Every move carries the effective levels the client compared, and the server works them out again when it saves. If they differ, for example because a folder was encrypted on another device, nothing is saved and the new comparison is shown.
- A character can be signed in on two devices. An edit, move or removal of a folder or file that changed since it was read is refused with its own code, `errors.changedOnAnotherDevice`, and overwrites nothing, as in MANAGER-08.
  - `errors.concurrentChange` keeps its shared text, which tells people to save again and would be wrong here.
  - The typed text stays on screen with “This was changed on another device. Copy your text, then reload.” (Italian “È stato modificato su un altro dispositivo. Copia il tuo testo, poi ricarica.”) and a **Reload** button (Italian: **Ricarica**), which reloads only the changed item or list inside the app and keeps message drafts; a browser refresh would lose them.
  - A refused move or removal has no typed text, so it says only “This was changed on another device. Reload it and try again.” (Italian “È stato modificato su un altro dispositivo. Ricaricalo e riprova.”), with the same button.
  - A change to another item never refuses it.
  - Every edit, move and removal carries a client request id, recognised before the version and the levels are compared. By the client request id rules of the [event-sourced domain](../../../architecture/event-sourced-domain.md) document, the player's own saved change never counts as made on another device.
- A full Storage refuses any new file, folder or copy with `errors.storageFull`: "Your Storage is full. Remove something to make room." / "Il tuo Archivio è pieno. Elimina qualcosa per fare spazio.".

### Copies

**Save to Storage** on a message, an attachment ([WEBFORM-33](WEBFORM-33-messages.md)) or a datapad file ([WEBFORM-17](WEBFORM-17-manual-datapad-reader.md)) follows these rules:

- The copy goes to the top folder of the Storage of the signed-in network.
- When its title is already used there, the copy takes the first free suffix ` (2)`, ` (3)` and so on, shortening the title so it stays within 128 characters.
  - Each save carries a client request id ([event-sourced domain](../../../architecture/event-sourced-domain.md)). A tap after an answered save is a new request and makes a new copy, so saving the same thing twice on purpose makes two copies.
  - A tap on the same source after a save with no answer repeats that request with its id and returns the first copy.
- The copy has no level of its own, so only the Storage's level protects it. When the source's effective level is above the level of the Storage, the player is first warned that hackers could read the copy more easily, and must confirm ([SPEC-69](../../SPEC-69-inbox-and-storage-protection.md)).
- The copy keeps the pictures and videos of its source: a message, an attachment or a datapad file.
- A full Storage refuses the copy with `errors.storageFull`.

### Encryption

- Built with row 86 ([WEBFORM-22 Computer](WEBFORM-22-computer-console.md)); row 68 builds personal files without **Encrypt**.
- **Encrypt** on a folder or a file opens a pop-over that creates an **encryption request** and shows its request code (WEBFORM-22).
  - A helper approves it on their own signed-in session, on the **Computer** screen. The helper's password and access card never reach the owner's device.
  - An owner who has **Access Cybersecurity** can be their own helper: the pop-over offers **Approve it myself**, which runs the minigame in place and takes the level from the owner's skills on the server, with no credentials.
  - Any other helper needs their own signed-in device; signing in on the owner's device would end the owner's session and the request.
- The helper must own a skill with **Access Cybersecurity** and be signed in on the same network, so the [SPEC-43](../../SPEC-43-network-sign-in.md) sign-in rules already hold.
- The new level is the helper's **encryption level**: 1 plus the number of the helper's skills with **Improves Cybersecurity** (each additional purchase of a multi-purchase skill counts).
  - The new level replaces the old one.
  - There is no decrypt button: a level is lowered only by encrypting again with another helper, and never below 1, the lowest helper level; once encrypted, an item is not set back to 0.
- The helper plays the typing minigame on their own device (WEBFORM-22). It is for show only and decides nothing.
- The approval saves nothing on the item: the server records the level on the request.
  - While the pop-over is open it checks the request every few seconds; once approved, it says what the new level does: it compares the item's effective level (the highest level on its path, as for a move) before and after.
  - Higher **raises** it from X to Y, lower **lowers** it from X to Y, and equal has no effect.
  - Lowering and no effect ask for confirmation.
  - The confirmation carries the version of the item and the effective levels the owner was shown. If the item changed or the levels are now different, nothing is saved, the approval stays, and the pop-over shows the new comparison to confirm again.
  - If the item was removed meanwhile, the answer is `errors.notFound` and the request is cancelled.
  - Only the owner's accepted confirmation uses up the request and saves the level; the levels sent by the client are only compared, and the saved level always comes from the request.
  - An expired, used, cancelled or foreign request is refused with `errors.encryptionProofInvalid`: "This check is no longer valid. Ask your helper to check again." / "Questa verifica non è più valida. Chiedi a chi ti aiuta di verificare di nuovo."
  - Closing the pop-over cancels the request.
- When a check finds that the request has expired, before or after its approval, the pop-over removes the code and says “This code has expired.” (Italian “Questo codice è scaduto.”) with a **New code** button (Italian **Nuovo codice**).
  - It creates a new request for the same item, or the same message with its draft kept (WEBFORM-33).
- The pop-over and the move warning count the Storage's own level as the top of the tree, together with the folders above the item ([SPEC-69](../../SPEC-69-inbox-and-storage-protection.md)).
- The owner's confirmation carries a client request id, checked before the encryption request: repeating a successful confirmation returns the first result instead of `errors.encryptionProofInvalid`.
- The usual gate rule applies; the confirmation above covers a level with no effect.
- Every encryption records the helper, the time and the level. The Management view ([SPEC-39](../../SPEC-39-management-personal-files.md)) shows it.
- This lets a cybersecurity expert play a real role for their group. The levels make gates only for hackers, in Phase G; the owner always sees everything.

### How row 68 builds it

Decided while building SPEC-22 row 68, on 2026-12-22:

- A Storage is one event stream. Its stream identifier is worked out from the character and the network, so two first uses meet on the same stream and only one commits; its own random GUID is a field of the stream's first event, so it never reveals the character.
- The first folder or file of an empty Storage on the default network, and Make default, both take the row lock of the network-default stream before they decide. Make default therefore always sees that first item, or the first item sees the new default and that the character no longer has the network. First items of different characters wait their turn on that lock instead of failing on each other. First items on other networks never take it, since Make default never takes those networks away.
- A save that places a media item takes that item's row lock, so many saves of one picture at the same moment all succeed; a removal of the picture conflicts only with them. This holds for news, datapads, messages and personal files.
- Uses of media are listed apart from upload origins: `personalFiles` is a user of media, never an origin.
- The server creates the identifiers of folders and files; the client request id makes a repeat safe. Moves have their own endpoints, for folders and for files.
- Every folder and file starts at encryption level 0; row 86 added **Encrypt**, which raises or lowers it.

## Acceptance criteria

- Every criterion below about encryption was built with row 86, not row 68: **Encrypt**, its request, approval, confirmation and retry, the warning about a less protected copy, and the warning when a move lowers protection.
- Row 68 builds the copy rules on the server and tests them there. The **Save to Storage** buttons that use them come with row 71 (messages) and row 75 (datapad files).
- A character can list, create, and read only the personal files in their Storage on the signed-in network; Storage ownership is enforced server-side for every operation.
- Every Storage has its own random GUID, different for one character's Storages on two networks and unchanged when a network is lost and regained. It is stored at first use and never changes after, with tests for a PC's Storage on the default network, for one after Make default, and for two first uses at the same time.
- A character can create, rename, move and remove folders, and move files between them, by the shared tree rules above.
- A stale edit, move or removal is refused with `errors.changedOnAnotherDevice`, overwrites nothing and keeps the typed text on screen, with an API test and a web client test that checks the exact text of an edit and of a move or removal.
- **Reload** keeps an unsent message draft, with a web client test (built with row 71, which adds drafts).
- Creation validates title/content, preserves formatted text safely, and records fictional encryption levels without claiming cryptographic protection.
- **Encrypt** creates an encryption request that a helper with Access Cybersecurity approves on their own session (WEBFORM-22); no helper password or access card is entered on the owner's device.
- An owner with Access Cybersecurity approves their own request with **Approve it myself** on the same device, tested.
- Moving a level-0 file out of an encrypted folder shows the old and new level and moves nothing until confirmed, and a move that lowers nothing asks nothing, with web client tests.
- A move sent after the level of the destination folder changed saves nothing and shows the new comparison, with an API test.
- In row 86 a first level on an item at the top of the Storage is announced as raising it, and an item inside a folder is compared with the folders above it, each with a test.
- An item encrypted again, or moved, on another device between the approval and the confirmation saves nothing and shows the new comparison; a removed item answers `errors.notFound` and cancels the request, each with an API test.
- A request that expires while the pop-over is open shows that the code has expired and offers **New code**, which keeps the item or the draft, with web client tests for a file and for a message.
- The approval saves nothing; the level is saved only when the owner confirms an approved, unexpired request.
- Lowering a level and a level with no effect are announced by the effective level and need confirmation: for a level-3 file in a level-2 folder, a level-2 helper's pop-over says it lowers from 3 to 2, with a test; an expired, used, cancelled or foreign request is refused with `errors.encryptionProofInvalid`.
- Make default keeps the old default network for a character whose Storage there holds at least one folder or file that is not removed, even with no inbox, and counts that character in the confirmation; a character with an empty Storage and no inbox loses the network as before.
  - Tests cover a Storage with only a folder, one with a file, an empty one, a concurrent first item, and an NPC whose default network was removed and whose closed Storage holds files: it does not get the network back and is not counted.
- When 30 player characters with empty Storages on the default network save their first item at the same moment, all 30 are saved, with an integration test.
- File display handles empty/long content and renders user-authored text safely, without interpreting it as HTML or script.
- The owner always sees their own files whatever their levels. Locked gates and decryption by other characters are Phase G ([WEBFORM-11](WEBFORM-11-hacked-files.md)), not this row.
- Media placed in a personal file that is not removed cannot be removed from the library; removing the file frees it.
- A first use by a personal file is recorded as personal files; an upload that names personal files as its origin is refused, and the list of origins does not offer it, each with an API test.
- After a removal the current record of the file holds no body and no media identifiers, with an integration test.
- The saved request data of a removed file holds none of its title or body, with an integration test.
- A new file whose reply is lost, then saved with a changed title and body, ends as one file with the changed text, with a web client test.
- A removal that never arrived, followed by an edit of the same file, leaves the file in place with the edit saved, with a web client test.
- A second tap on **Save to Storage** after an answered save makes a second copy; after a save with no answer it ends as one copy. Web client tests cover both, built with the buttons of rows 71 and 75.
- When 30 characters save a copy with the same picture at the same moment, all 30 copies are saved, with an integration test; the existing race test of a removal against a first use still passes.
- The player media route serves a library item to a signed-in character, refuses anonymous requests, and offers no list; a character session is still refused by the administrator media endpoint. Each is an API test.
- A video placed without options reaches the web client as a video, and a picture as a picture, by the content tree of [WEBFORM-34](WEBFORM-34-contacts.md), with an API test and a web client test.
- A file body that places a picture or video the file did not already have is refused with `errors.playerMediaNotAllowed`.
- A copy into a top folder that already has its title takes the first free numbered suffix within 128 characters; every Storage file body, written or copied, holds up to 20,000 characters; a copy keeps the pictures and videos of its source, with a server test of the copy rule in row 68, an API test for a message and one for an attachment (built with row 71), and one for a datapad file (built with row 75); copying a source whose effective level is above the level of the Storage warns and needs confirmation ([SPEC-69](../../SPEC-69-inbox-and-storage-protection.md)); a Storage with 200 items refuses new files, folders and copies with `errors.storageFull`.
- Save, retry, and error states do not lose the user's draft or create duplicate files after repeated submission: every create, copy, edit, move, removal and level confirmation is idempotent per request id, with API tests that repeat a successful edit, move, removal and confirmation.
- Players upload no media. If player uploads are added later, they are stored in their own subfolder of the media folder and use the shared media library, as decided in [SPEC-30](../../SPEC-30-uploaded-file-storage-review.md).
