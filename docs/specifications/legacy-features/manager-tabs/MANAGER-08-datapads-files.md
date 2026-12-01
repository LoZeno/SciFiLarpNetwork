# Manager tab: Datapads and files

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
- The hacking difficulty is a whole number of 0 or more, with no maximum, and defaults to 0. 0 means the datapad is not protected. Nothing in this tab uses it; [SPEC-37](../../SPEC-37-datapad-hacking.md) makes it a game rule.
- Names and descriptions are user content and are not translated.
- Datapads can be archived and unarchived. Nothing is deleted. An archived datapad cannot be printed and keeps its files and copies.

### Access code

- The access code lets the manual reader ([WEBFORM-17](../webforms/WEBFORM-17-manual-datapad-reader.md)) open a datapad without scanning.
- It is 6–16 characters, letters A–Z and digits only, stored in upper case, and unique among all datapads, archived ones included.
- A new datapad gets a random 8-character code. Administrators can change it.
- It is printed on the card. It is not a secret and never authenticates anyone.

### Files

- A file has a generated identifier, a title, a body, and an encryption level.
- Titles are required, 1–128 characters after trimming, without control characters, and unique among the datapad's files that are not removed (case- and Unicode-normalization–insensitive).
- The body is content Markdown ([SPEC-35](../../SPEC-35-shared-media-library.md)), with the news body rules of [MANAGER-05](MANAGER-05-news.md) except its length: required, up to 20,000 characters, not only whitespace, without U+0000; raw HTML and links shown as text; at most 10 pictures and videos, placed with `![text](media:<media id>)` from the shared media library.
- The encryption level is a whole number of 0 or more, with no maximum, and defaults to 0. 0 means the file is not encrypted. It is fictional and only stored here; [SPEC-37](../../SPEC-37-datapad-hacking.md) makes it a game rule.
- Titles and bodies are user content and are not translated.
- Files are listed in the order they were created. A datapad holds at most 100 files that are not removed.
- A file can be removed, after a confirmation. A removed file is hidden from lists and readers; the history keeps it. A removed file's media no longer counts as in use.

### Media

- Pictures and videos uploaded from the Datapads screen record the origin **Datapads** (Italian: **Datapad**) and are kept in the `Datapads/` subfolder of the media folder ([SPEC-35](../../SPEC-35-shared-media-library.md)).
- A datapad file can use any media item of the library, whatever its origin. Removing a media item is refused while a current datapad file uses it.

### Creating and editing

- The client gives every new datapad and file an identifier before saving. Saving the same identifier again with the same content returns the record already saved and creates nothing new; with different content it is refused.
- Every field can be edited. An edit made from an older version than the stored one is refused with `errors.concurrentChange`, and nothing is overwritten; the dialog keeps the typed values.

### Copies and QR codes

- Copies use the shared copies part of [SPEC-34](../../SPEC-34-shared-copies-and-printing.md), with the subject kind `Datapad`. Every copy rule of MANAGER-06 applies: a datapad gets no QR code when it is created; each printed card is a new copy with a new random QR code of 32 lower-case hexadecimal digits, which is the copy's public identifier and never an authentication credential.
- A copy records its datapad, the print it belongs to, who printed it and when, and whether it is active or deactivated. Administrators can deactivate a copy and turn it back on, with a confirmation.
- A copy always shows its datapad's current files, not what was there when its card was printed.
- Copies are never deleted.

### Printing

- **Print cards** takes one or more datapads and a number of copies from 1 to 50, used for every selected datapad, up to 200 cards per print. It creates the copies and returns one PDF. Archived datapads cannot be printed.
- The client gives every print an identifier, with the MANAGER-06 repeated-request rules.
- **Reprint** prints existing copies again, one by one or as a whole earlier print, with the same QR codes, and creates nothing new. It works for archived datapads and deactivated copies.
- **Preview cards** shows the selected datapads with a sample QR code and saves nothing.
- The cards are rendered by Typst like item cards: four cards per A4 page, each row one card with the front on the left and the back on the right. The backend ships the default template `datapad-cards.typ`; administrators can replace it as defined in [SPEC-36](../../SPEC-36-datapad-card-templates.md).
- **Datapad card.** Front: the label “Datapad”, the name, the copy's QR code, and the access code. Back: the description, when set.
- Files, hacking difficulty and encryption levels are not printed. Labels are localized; user content is printed as entered.

### Lists and rights

- The list shows datapads 50 at a time, ordered by name, and searched by text in the name, the description, and the titles and bodies of files not removed (case-insensitive). Lists can show or hide archived datapads. Changing the search starts again from the first page.
- Selecting a datapad shows its fields, its files in order, and its copies grouped by print, each with its QR code, its state, who printed it and when. Selecting a file shows its title, encryption level, and body as players will see it.
- Readers and administrators can list and view everything and preview cards. Only administrators can create, edit, archive, add, edit and remove files, upload and remove media, print, reprint, and deactivate or turn on copies.
- Every change is an authorized, validated, auditable event-sourced command.

## Decisions

Approved with the user on 2026-12-01:

- The shared media library is split out as [SPEC-35](../../SPEC-35-shared-media-library.md) and done first. Datapad-card template uploads are split out as [SPEC-36](../../SPEC-36-datapad-card-templates.md).
- The datapad hacking level is kept, as the hacking difficulty above (0 means not protected, because a SPEC-26 difficulty starts at 1; file encryption levels work the same way), and the hacking minigame for datapads and files is its own specification, [SPEC-37](../../SPEC-37-datapad-hacking.md). Message bodies move to content Markdown in [SPEC-38](../../SPEC-38-message-content-markdown.md).
- The API paths are `/api/v1/datapads` (with the files under each datapad), `/api/v1/datapad-copies`, and `/api/v1/datapad-cards/{print,reprint,reprint-print,preview}`.
- The Management application has a **Datapads** screen (Italian: **Datapad**) after Substances, laid out like the Items screen. The file dialog reuses the news editor: its toolbar, the media library dialog, and the preview.
- The card data labels are `documentTitle`, `datapad`, `accessCode` and `description`. The file is `datapad-cards.pdf`.

## Acceptance criteria

- Administrators can browse/search datapads and inspect their files.
- Create/edit workflows manage datapad identity, access code/QR identifier, and associated file title/content using the approved generic domain vocabulary.
- Administrators can add and edit files on the selected datapad; changes remain scoped to that datapad and show clear validation and persistence status.
- Printable datapad cards contain the correct identity/QR data; repeated print copies do not create extra datapads.
- Empty results, missing files, long content, and save failures are handled without stale or misleading detail views.
- Pictures and videos used by datapad files are stored in their own subfolder of the media folder and come from the shared media library of [SPEC-35](../../SPEC-35-shared-media-library.md); removal is refused while a current datapad file uses an item.

## Verification

- xUnit tests cover the name, description, access-code, difficulty, title, body and encryption-level rules; unique names, access codes and titles; the 100-file limit; file removal; copy creation, repeated print requests, reprint, deactivation and reactivation; authorization; event emission; and concurrency conflicts.
- Integration tests render real datapad-card PDFs with the bundled Typst and check their text and page count, and cover media uploaded with the Datapads origin and the media-in-use check for datapad files.
- API tests verify discovery, the actions offered to readers and administrators, and stable error codes.
- Management-client tests cover search, paging and selection, the datapad and file dialogs (create, edit, remove, media insertion, preview), the copy actions with their confirmations, printing and preview, and English and Italian labels.
