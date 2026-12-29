# Manager tab: Datapads and files

> **Changed on 2026-12-26 (Phase G grooming):** a datapad is **read-only** (the default) or **read-write**; players can delete from and copy to a read-write one, and administrators can restore what was deleted ([SPEC-66](../../SPEC-66-datapads-as-drives.md)). Cybersecurity characters can raise the levels of a datapad, a folder or a file ([SPEC-67](../../SPEC-67-datapad-encryption.md)). The first is built with row 96, the second with row 98.

**Legacy entry:** `HolonetManager` → “DataPad & Holodisk” (`HolonetWinControls\Holodischi\ControlHolodischi`, `CreaDatapad`, `AggiungiFile`; data access in `CommonBusiness\HoloDischi\HoloDischiManager`; cards in `Reports\CartelliniDatapad`).

## Observed behavior

Lists searchable/paged datapads (legacy holodisks), displays files belonging to a selected datapad, and supports creating/editing datapads, adding/editing files, and printing QR datapad cards. A single selected datapad is repeated for multiple copies in the print flow.

In detail, the legacy tab:

- Stored for each datapad a required, trimmed, unique name, an optional description, a whole-number hacking level, and one QR code (a GUID) made at creation.
- Stored for each file a name (required, unique within its datapad), a required content of raw text or HTML, an encryption level (0 or more), and a running number within the datapad.
- Listed datapads 50 at a time, newest first, and searched the datapad name and description and the file names and contents.
- Never deleted datapads or files.
- Printed a card with “DATAPAD”, the name, the QR code and a logo on the front, and a nearly empty back. Printing one datapad printed ten cards with the same QR code.
- The manual web reader typed the datapad's **name** as its access code; the QR reader used the GUID. Neither reader checked the hacking or encryption level.

## Product model

Approved 2026-12-01. The player screens that read datapads are [WEBFORM-17](../webforms/WEBFORM-17-manual-datapad-reader.md) (manual access code) and [WEBFORM-18](../webforms/WEBFORM-18-qr-datapad-reader.md) (QR). The hacking and encryption game rules are [SPEC-37](../../SPEC-37-datapad-hacking.md). Event printing is [MANAGER-10](MANAGER-10-event-printing.md). Uploading a datapad-card template is [SPEC-36](../../SPEC-36-datapad-card-templates.md). The shared media library is [SPEC-35](../../SPEC-35-shared-media-library.md).

A datapad is a definition, like an item ([MANAGER-06](MANAGER-06-items-components.md)): it says what files a prop holds. The physical props are its **copies**. Each printed card is one copy with its own QR code, and a copy can be deactivated.

### Datapads

- A datapad has a generated identifier, a name, an optional description, an access code, a hacking difficulty, and its files.
- Names are required, 1–64 characters after trimming, without control characters, and unique among all datapads, archived ones included (case- and Unicode-normalization–insensitive).
- The description is up to 4,000 characters after trimming, without U+0000. Line breaks are kept. Blank means not set.
- The hacking difficulty is a whole number of 0 or more, with no maximum, and defaults to 0. 0 means the datapad is not protected. This tab only stores it and shows the gates it makes (see [Gates](#gates)); [SPEC-37](../../SPEC-37-datapad-hacking.md) makes it a game rule.
- Names and descriptions are user content and are not translated.
- Datapads can be archived and unarchived. Nothing is deleted. An archived datapad cannot be printed and keeps its files and copies. Its cards and access code still open it for players ([WEBFORM-17](../webforms/WEBFORM-17-manual-datapad-reader.md), 2026-12-18).

### Access code

- The access code lets the manual reader ([WEBFORM-17](../webforms/WEBFORM-17-manual-datapad-reader.md)) open a datapad without scanning.
- It is 6–16 characters, letters A–Z and digits only, stored in upper case, and unique among all datapads, archived ones included.
- A new datapad gets a random 8-character code. Administrators can change it.
- It is printed on the card. It is not a secret and never authenticates anyone.

### Folders

- A datapad's files can be organized in folders. A folder has a generated identifier, a name, a parent folder, and an encryption level.
- The parent folder is optional: a folder without one sits at the top of the datapad. Folders can hold files and other folders, to any depth.
- Names follow the file title rules below, and share their uniqueness: within one folder (or the top of the datapad), no two folders or files that are not removed have the same name or title.
- The encryption level is a whole number of 0 or more, with no maximum, and defaults to 0, like a file's (see [Gates](#gates)).
- Names are user content and are not translated.
- A folder or a file can be moved to another folder, or to the top of the datapad, by choosing its **Folder** in its dialog. A folder cannot be moved into itself or into a folder inside it.
- A folder can be removed only when it holds no folders or files that are not removed, after a confirmation. A removed folder is hidden from lists and readers; the history keeps it, and it can be restored like a file.
- A datapad holds at most 200 folders and files together that are not removed. There is no other limit on depth or count. Code that walks the tree uses loops, not call-stack recursion, so a deep tree cannot exhaust the stack.

### Files

- A file has a generated identifier, a title, a parent folder, a body, and an encryption level.
- The parent folder is optional: a file without one sits at the top of the datapad.
- Titles are required, 1–128 characters after trimming, without control characters, and unique within their folder (see [Folders](#folders); case- and Unicode-normalization–insensitive).
- The body is content Markdown ([SPEC-35](../../SPEC-35-shared-media-library.md)), with the news body rules of [MANAGER-05](MANAGER-05-news.md) except its length: required, up to 20,000 characters, not only whitespace, without U+0000; raw HTML and links shown as text; at most 10 pictures and videos, placed with `![text](media:<media id>)` from the shared media library.
- The encryption level is a whole number of 0 or more, with no maximum, and defaults to 0. 0 means the file is not encrypted. It is fictional; this tab only stores it and shows the gates it makes, and [SPEC-37](../../SPEC-37-datapad-hacking.md) makes it a game rule.
- Titles and bodies are user content and are not translated.
- A file can be removed, after a confirmation. A removed file is hidden from lists and readers; the history keeps it, and administrators can restore it with **Show deleted** ([SPEC-66](../../SPEC-66-datapads-as-drives.md)). A removed file's media no longer counts as in use.

### Gates

The datapad's hacking difficulty and the folders' and files' encryption levels form gates. The rule is defined by [SPEC-37](../../SPEC-37-datapad-hacking.md); in short:

- The datapad's difficulty is the level of the top of the datapad. Each folder and file inherits the level of its parent.
- A folder or file is a **gate** (it needs its own hack) only when its encryption level is **higher** than the level it inherits. Its own level then becomes the level its contents inherit.
- A folder or file whose level is equal to or lower than the inherited level opens with its parent. Such a level is allowed and has no effect.
- Gates are worked out from the tree when read; they are never stored. Moving a folder or file changes its gates at once.

### File tree

- The folders and files of the selected datapad are shown as a tree. Folders can be expanded and collapsed to show the folders and files inside them. Folders start collapsed; the folders a user opened stay open after a save or a refresh.
- The tree can be sorted **by name** (A to Z, case-insensitive, in the current UI culture) or **by creation date** (oldest first). In each folder, folders come before files, each sorted the same way. The default is by name. The choice lasts while the application runs and is not saved on the server.
- Each folder and file shows its encryption level when it is not 0, and a gate mark when it is a gate. A level that has no effect is shown as opened by its parent.
- The tree rules (names and their uniqueness, moving, the 200-item limit, gates, and sorting) are one shared part, used again by personal files ([WEBFORM-08](../webforms/WEBFORM-08-personal-files.md), [SPEC-39](../../SPEC-39-management-personal-files.md)).

### Media

- Pictures and videos uploaded from the Datapads screen record the origin **Datapads** (Italian: **Datapad**) and are kept in the `Datapads/` subfolder of the media folder ([SPEC-35](../../SPEC-35-shared-media-library.md)).
- A datapad file can use any media item of the library, whatever its origin. Removing a media item is refused while a current datapad file uses it.

### Creating and editing

- The client gives every new datapad, folder and file an identifier before saving. Saving the same identifier again with the same content returns the record already saved and creates nothing new; with different content it is refused.
- Every field can be edited. An edit made from an older version than the stored one is refused with `errors.concurrentChange`, and nothing is overwritten; the dialog keeps the typed values.

### Copies and QR codes

- Copies use the shared copies part of [SPEC-34](../../SPEC-34-shared-copies-and-printing.md), with the subject kind `Datapad`. Every copy rule of MANAGER-06 applies: a datapad gets no QR code when it is created; each printed card is a new copy with a new random QR code of 32 lower-case hexadecimal digits, which is the copy's public identifier and never an authentication credential.
- A copy records its datapad, the print it belongs to, who printed it and when, and whether it is active or deactivated. Administrators can deactivate a copy and turn it back on, with a confirmation. Since [WEBFORM-17](../webforms/WEBFORM-17-manual-datapad-reader.md) (2026-12-18), deactivation stops only the copy's QR code, and the confirmation says that the access code printed on the card still opens the datapad until the access code is changed, and that other active cards still open it by QR code until each one is deactivated. Row 75 builds this confirmation text.
- A copy always shows its datapad's current files, not what was there when its card was printed.
- Copies are never deleted.

### Printing

- **Print cards** takes one or more datapads and a number of copies from 1 to 50, used for every selected datapad, up to 200 cards per print. It creates the copies and returns one PDF. Archived datapads cannot be printed.
- The client gives every print an identifier, with the MANAGER-06 repeated-request rules.
- **Reprint** prints existing copies again, one by one or as a whole earlier print, with the same QR codes, and creates nothing new. It works for archived datapads and deactivated copies.
- **Preview cards** shows the selected datapads with a sample QR code and saves nothing.
- The cards are rendered by Typst and printed on one side of the paper: four cards per A4 page, each row one card with the front on the left and the back on the right. The backend ships the default template `datapad-cards.typ`; administrators can replace it as defined in [SPEC-36](../../SPEC-36-datapad-card-templates.md).
- **Datapad card.** Front: the label “Datapad”, the name, the copy's QR code, and the access code. Back: the description, when set.
- Folders, files, hacking difficulty, encryption levels and the read-only or read-write setting are not printed. Labels are localized; user content is printed as entered.

### Lists and rights

- The list shows datapads 50 at a time, ordered by name, and searched by text in the name, the description, the names of folders not removed, and the titles and bodies of files not removed (case-insensitive). Lists can show or hide archived datapads. Changing the search starts again from the first page.
- Selecting a datapad shows its fields, its file tree, and its copies grouped by print, each with its QR code, its state, who printed it and when. Selecting a folder shows its name, encryption level and gate state. Selecting a file shows its title, encryption level, gate state, and body as players will see it.
- Readers and administrators can list and view everything, including what sits behind gates, and preview cards. Only administrators can create, edit and archive datapads, add, edit, move and remove folders and files, upload and remove media, print, reprint, and deactivate or turn on copies.
- Every change is an authorized, validated, auditable event-sourced command.

## Decisions

Approved with the user on 2026-12-01:

- The shared media library is split out as [SPEC-35](../../SPEC-35-shared-media-library.md) and done first. Datapad-card template uploads are split out as [SPEC-36](../../SPEC-36-datapad-card-templates.md).
- The datapad hacking level is kept, as the hacking difficulty above (0 means not protected, because a SPEC-26 difficulty starts at 1; file encryption levels work the same way), and the hacking minigame for datapads and files is its own specification, [SPEC-37](../../SPEC-37-datapad-hacking.md). Message bodies move to content Markdown in [SPEC-38](../../SPEC-38-message-content-markdown.md).
- The API paths are `/api/v1/datapads` (with the folders and files under each datapad), `/api/v1/datapad-copies`, and `/api/v1/datapad-cards/{print,reprint,reprint-print,preview}`.
- The Management application has a **Datapads** screen (Italian: **Datapad**) after Substances, laid out like the Items screen. The file dialog reuses the news editor: its toolbar, the media library dialog, and the preview.
- The card data labels are `documentTitle`, `datapad`, `accessCode` and `description`. The file is `datapad-cards.pdf`.

Approved with the user on 2026-12-02:

- Files can be organized in folders, shown as a tree that expands and collapses and sorts by name or by creation date. Folders and files can be moved; a folder is removed only when empty.
- There is no limit on folder depth and no separate folder limit. One limit of 200 folders and files together per datapad keeps each datapad's event stream small, since every edit loads the whole datapad.
- Levels are gates from the parent down: a folder or file needs its own hack only when its level is higher than the level that opened its parent. [SPEC-37](../../SPEC-37-datapad-hacking.md) owns the rule.
- The tree rules are one shared part, reused by personal files ([WEBFORM-08](../webforms/WEBFORM-08-personal-files.md), [SPEC-39](../../SPEC-39-management-personal-files.md)).

Build choices approved with the user on 2026-12-02:

- Each datapad is one event stream, holding its folders and files. The events are `DatapadCreated`, `DatapadDetailsChanged`, `DatapadArchived`, `DatapadUnarchived`, `DatapadFolderAdded`, `DatapadFolderEdited`, `DatapadFolderRemoved`, `DatapadFileAdded`, `DatapadFileEdited` and `DatapadFileRemoved`, and since [SPEC-66](../../SPEC-66-datapads-as-drives.md) also `DatapadFolderRestored` and `DatapadFileRestored`, and since [SPEC-67](../../SPEC-67-datapad-encryption.md) `DatapadItemEncrypted`. An edit event carries every value, the parent folder included, so a move is an edit. A restore event carries every value too, and brings a removed item back, so a removal is not final. `DatapadItemEncrypted` changes only the level of the datapad, a folder or a file, and carries the items that stay open to the character who encrypted it, and which of them that character got past without the help of a level they gave themselves.
- Each folder and file records the datapad version of its last change. An edit is refused as `errors.concurrentChange` only when that folder or file changed since it was read; the tree rules are still checked against the whole datapad. When another command on the same datapad is saved at the same moment, the server runs the losing command again on the new datapad, so saving another item never refuses it.
- The backend tree rules live in `Domain/ContentTrees`, and the Management tree view, its sorting and its open-folder memory in `ViewModels/ContentTrees`, for personal files to reuse.
- `GET /api/v1/datapads/{id}` returns the whole tree without file bodies; each folder and file carries its level, the level it inherits, and whether it is a gate, worked out by the server. A file body is read from `GET /api/v1/datapads/{id}/files/{fileId}`. Folders and files are added with `POST`, edited with `PUT` and removed with `DELETE` under `/folders` and `/files`.
- A new folder's or file's identifier is checked within its own datapad.
- A create request without an access code gets a random 8-character code from the server; repeating that request matches the saved datapad.
- An archived datapad's fields, folders and files can still be edited; only printing is refused.
- Media uploaded from the Datapads screen has the origin `datapads` (`MediaOrigin.Datapads = 2`). The datapad document keeps the list of media its current files use, which the media-in-use check reads.
- Until [SPEC-36](../../SPEC-36-datapad-card-templates.md), cards are printed with the bundled `datapad-cards.typ`.
- The news editor's toolbar, media insertion and preview become one shared part, used by the news dialog and the datapad file dialog.
- The list reads only each datapad's name, access code, hacking difficulty and archived state, 50 per page, never the folders and files.
- A removed folder or file stays in the datapad document, marked, so its identifier is never used again; a removed file keeps no body and no media. The event stream keeps the history.

## Acceptance criteria

- Administrators can browse/search datapads and inspect their folders and files in a tree that expands, collapses, and sorts by name or by creation date.
- Create/edit workflows manage datapad identity, access code/QR identifier, and associated folder and file names/content using the approved generic domain vocabulary.
- Administrators can add, edit, move and remove folders and files on the selected datapad; changes remain scoped to that datapad and show clear validation and persistence status.
- The tree shows each level and which folders and files are gates, by the rule of [SPEC-37](../../SPEC-37-datapad-hacking.md).
- Printable datapad cards contain the correct identity/QR data; repeated print copies do not create extra datapads.
- Empty results, missing files, long content, and save failures are handled without stale or misleading detail views.
- Pictures and videos used by datapad files are stored in their own subfolder of the media folder and come from the shared media library of [SPEC-35](../../SPEC-35-shared-media-library.md); removal is refused while a current datapad file uses an item.

## Verification

- xUnit tests cover the name, description, access-code, difficulty, folder name, title, body and encryption-level rules; unique names, access codes, and folder names and titles within a folder; the 200-item limit; moving, including the refusal to move a folder into itself or below itself; folder and file removal, including the refusal to remove a folder that is not empty; gates; sorting; a very deep tree; copy creation, repeated print requests, reprint, deactivation and reactivation; authorization; event emission; and concurrency conflicts.
- Integration tests render real datapad-card PDFs with the bundled Typst and check their text and page count, and cover media uploaded with the Datapads origin and the media-in-use check for datapad files.
- API tests verify discovery, the actions offered to readers and administrators, and stable error codes.
- Management-client tests cover search, paging and selection, the file tree (expand, collapse, both sorts, kept open state, level and gate marks), the datapad, folder and file dialogs (create, edit, move, remove, media insertion, preview), the copy actions with their confirmations, printing and preview, and English and Italian labels.
