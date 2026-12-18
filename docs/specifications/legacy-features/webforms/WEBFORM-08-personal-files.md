# Web feature: Personal files

**Legacy route:** `CartellaPersonale\FilePersonali.aspx`.

This feature precedes WEBFORM-33 because messaging can copy messages into the authenticated character's personal files.

## Observed behavior

For the signed-in character, lists saved files, allows creating a title/body file, stores line breaks and an optional encryption level, and displays a selected file. The legacy decryption-success callback is unimplemented.

## Product additions

Approved with the user on 2026-12-02. Personal files work like datapad files ([MANAGER-08](../manager-tabs/MANAGER-08-datapads-files.md)) and reuse its shared tree part:

- A character's personal files can be organized in folders, with the MANAGER-08 rules for names, uniqueness within a folder, moving, removing only empty folders, and the 200-item limit (per Storage, as MANAGER-08 sets it per datapad), and no limit on depth.
- They are shown as a tree that expands and collapses and sorts by name or by creation date, folders first, with the MANAGER-08 defaults.
- Folders and files have an encryption level that works as a gate from the parent down, by the rule of [SPEC-37](../../SPEC-37-datapad-hacking.md). The owner always sees their own files; gates apply to other characters, after a breach. The top of the tree inherits the level of the breached account ([WEBFORM-13](WEBFORM-13-hack-network-account.md)) when the character has an inbox on that network; the level for a Storage on a network with no inbox is an open decision for the Phase G grooming (WEBFORM-11), and [WEBFORM-11](WEBFORM-11-hacked-files.md) applies the gates.
- Administrators read them in the Management application through [SPEC-39](../../SPEC-39-management-personal-files.md).

## Legacy encryption

Analysed in the Holonet3 repository on 2026-12-18 (`Informatica\Criptazione.ascx.cs`, `Informatica\Decriptazione.ascx.cs`, `Utilities\Encryption.cs`, `CartellaPersonale\FilePersonali.aspx.cs`):

- The new-file form had an **Encrypt** box. It asked for a character number and that character's password, so another character could encrypt the file. That character needed the skill CRITTOGRAFIA I; the level was 2 with it, 3 with CRITTOGRAFIA II as well, and 4 with CRITTOGRAFIA III as well. There was no choice of level.
- A fake progress bar (33 %, 66 %, 99 %) ran before the file was saved with that level, faster at higher levels.
- On a hacked account, an encrypted body showed as random capital letters of the same length. A decrypter with CRITTOGRAFIA II or III had a chance of `10 + 20 × decrypter level − 10 × file level` percent, at least 1 %. Success on files was never implemented.

## Decisions

Approved with the user on 2026-12-18, during the backlog grooming before Phase F.

### Storage

- Personal files belong to a **Storage** (Italian: **Archivio**), not to the character directly. A character has one Storage in each network it has, so a double agent keeps each cover's files apart, and a breach of one network never reaches another network's files.
- A Storage exists for every network the character has, with no checkbox; it has no name or address. Losing a network closes its Storage and keeps its files; regaining the network reopens the same Storage.
- Storage and inbox are independent (decided with the user on 2026-12-18). A character has a Storage on every network it has, but an inbox only where the Management application sets one. A hack can reach a Storage on a network where the character has no inbox; Phase G ([WEBFORM-11](WEBFORM-11-hacked-files.md)) defines how such a target is chosen.
- A Storage opens only on its own network: a character signed in to a network sees only that network's Storage. Copies of messages (WEBFORM-33) go to the Storage of the network the message was read on.

### Content

- A file has a title and a body in content Markdown, written with the editor of [WEBFORM-34](WEBFORM-34-contacts.md). The body follows the datapad file body rules of [MANAGER-08](../manager-tabs/MANAGER-08-datapads-files.md): required, up to 20,000 characters, so every datapad file and message fits in a Storage file (decided with the user on 2026-12-18).
- Players cannot upload pictures or videos.
- A copy of a message or a datapad file keeps the pictures and videos placed in it by game masters. Copies are editable; existing pictures and videos stay, and no new ones can be added: the server refuses a player-written file body that places any picture or video the file did not already have, with `errors.playerMediaNotAllowed`.
- Personal files take part in the media in-use check of [SPEC-35](../../SPEC-35-shared-media-library.md): a picture or video placed in a personal file that is not removed cannot be removed from the library. A removed personal file no longer counts as using its media.
- The owner can edit title and body, move, and remove files and folders by the shared tree rules; removing asks for confirmation and the history keeps the item.
- A full Storage refuses any new file, folder or copy with `errors.storageFull`: "Your Storage is full. Remove something to make room." / "Il tuo Archivio è pieno. Elimina qualcosa per fare spazio." (found in review on 2026-12-18).

### Copies

Found in review on 2026-12-18. **Save to Storage** on a message, an attachment ([WEBFORM-33](WEBFORM-33-messages.md)) or a datapad file ([WEBFORM-17](WEBFORM-17-manual-datapad-reader.md)) follows these rules:

- The copy goes to the top folder of the Storage of the signed-in network.
- When its title is already used there, the copy takes the first free suffix ` (2)`, ` (3)` and so on, shortening the title so it stays within 128 characters. Each Save to Storage tap carries a client-generated request id: a retry with the same id returns the first copy, and a new tap makes a new copy, so saving the same thing twice on purpose makes two copies.
- The copy starts at encryption level 0. When the source has a level above 0 (an encrypted message or its attachment), the player is first warned that hackers could read the copy more easily, and must confirm.
- A full Storage refuses the copy with `errors.storageFull`.

### Encryption

- **Encrypt** on a folder or a file opens a pop-over. A helper character proves who they are with their username and password ([SPEC-45](../../SPEC-45-sign-in-credentials.md)) or by scanning their network access card ([SPEC-44](../../SPEC-44-network-access-cards.md)). This does not change who is signed in. The owner can be the helper.
- The helper must be a character the network sign-in ([SPEC-43](../../SPEC-43-network-sign-in.md)) would accept on this network: Active, registered for the current game day, and having this network. The helper must own a skill with **Access Cybersecurity**.
- The new level is the helper's **encryption level**: 1 plus the number of the helper's skills with **Improves Cybersecurity** (each additional purchase of a multi-purchase skill counts). The new level replaces the old one. There is no decrypt button: a level is lowered only by encrypting again with another helper, and never below 1, the lowest helper level; once encrypted, an item is not set back to 0.
- After the check, a typing minigame runs with the theatrical presentation of [CROSSCUT-02](../../CROSSCUT-02-cinematic-hacking.md): the helper types until they hit as many hidden keys as the new level. It is for show and immersion only; it replaces the legacy progress bar and decides nothing.
- A successful helper check saves nothing: it returns the level the server computed in a single-use proof, valid for 5 minutes and bound to the owner, the item and the device, as for messages (WEBFORM-33). The pop-over then says what the new level does: raises the item's level, has no effect (not higher than the level the item inherits), or **lowers** it from X to Y. Lowering and no effect ask for confirmation. Only the confirmed action uses up the proof and saves the level; the server never reads a level from the client, and a replayed, expired or foreign proof is refused with `errors.encryptionProofInvalid`: "This check is no longer valid. Ask your helper to check again." / "Questa verifica non è più valida. Chiedi a chi ti aiuta di verificare di nuovo." (found in review on 2026-12-18).
- The helper check must never help guess another player's password (found in review on 2026-12-18). It shares the SPEC-43 limit of sign-in attempts per device (`errors.tooManySignInAttempts`), but does not end the owner's session. Its refusals use the SPEC-43 reasons in the SPEC-43 order and the SPEC-45 wording ("This username or password is not recognised."), so it reveals nothing more than sign-in does. The pop-over clears the password after every attempt and when it closes, and never keeps it on the device. Every failed check is recorded with the owner, the device, the time, and the matched character when the username or access code belongs to one, or else only an “unknown” marker. The text typed as a username is never stored, because players sometimes type their password there.
- The usual gate rule applies; the confirmation above covers a level with no effect.
- Every encryption records the helper, the time and the level. The Management view ([SPEC-39](../../SPEC-39-management-personal-files.md)) shows it.
- This lets a cybersecurity expert play a real role for their group. The levels make gates only for hackers, in Phase G; the owner always sees everything.

## Acceptance criteria

- A character can list, create, and read only the personal files in their Storage on the signed-in network; Storage ownership is enforced server-side for every operation.
- A character can create, rename, move and remove folders, and move files between them, by the shared tree rules above.
- Creation validates title/content, preserves formatted text safely, and records fictional encryption levels without claiming cryptographic protection.
- Encryption checks the helper's credentials or access card, the sign-in rules and the cybersecurity skills on the server, and refuses with the sign-in reasons otherwise; the check shares the per-device attempt limit, clears the password after every attempt, and records every failure without the typed username text.
- The check saves nothing; the level is saved only when the owner confirms with a valid proof. Lowering a level and a level with no effect are announced and need confirmation; a replayed, expired or foreign proof is refused with `errors.encryptionProofInvalid`.
- File display handles empty/long content and renders user-authored text safely, without interpreting it as HTML or script.
- The owner always sees their own files whatever their levels. Locked gates and decryption by other characters are Phase G ([WEBFORM-11](WEBFORM-11-hacked-files.md)), not this row.
- Media placed in a personal file that is not removed cannot be removed from the library; removing the file frees it.
- A file body that places a picture or video the file did not already have is refused with `errors.playerMediaNotAllowed`.
- A copy into a top folder that already has its title takes the first free numbered suffix within 128 characters; every Storage file body, written or copied, holds up to 20,000 characters; copying a source above level 0 warns and needs confirmation; a Storage with 200 items refuses new files, folders and copies with `errors.storageFull`.
- Save, retry, and error states do not lose the user's draft or create duplicate files after repeated submission: every create and copy is idempotent per request id.
- Players upload no media. If player uploads are added later, they are stored in their own subfolder of the media folder and use the shared media library, as decided in [SPEC-30](../../SPEC-30-uploaded-file-storage-review.md).
