# SPEC-39: Personal files in the Management application

> **Changed on 2026-12-26 (Phase G grooming):** each Storage gets its own protection level, which administrators can set on this screen ([SPEC-69](SPEC-69-inbox-and-storage-protection.md)). Folders and files stay read-only here, their levels included.


## Purpose and scope

[WEBFORM-08](legacy-features/webforms/WEBFORM-08-personal-files.md) lets a character keep personal files in the web client, but no specification lets administrators see them. This specification adds a view of a character's personal files to the Management application, so organizers can follow what characters store. It is read-only, except for the level of the Storage itself ([SPEC-69](SPEC-69-inbox-and-storage-protection.md)).

Requested by the user on 2026-12-02.

Personal files are fictional game content. Fictional encryption never protects real data ([domain language](../architecture/domain-language-and-scope.md)).


## Dependencies

- The personal files of [WEBFORM-08](legacy-features/webforms/WEBFORM-08-personal-files.md), with their folders and the shared tree part of [MANAGER-08](legacy-features/manager-tabs/MANAGER-08-datapads-files.md).
- The character search of [MANAGER-01](legacy-features/manager-tabs/MANAGER-01-players-characters.md), and administrator authorization of [SPEC-25](SPEC-25-administrator-authentication-authorization.md).
- The gate rule of [SPEC-37](SPEC-37-datapad-hacking.md), for showing levels and gates.


## Product model

Approved with the user on 2026-12-02:

- **Personal files** (Italian: **File personali**) is its own navigation entry, after **Messages**, laid out like the Messages screen (changed with the user on 2026-12-23; it first was a window opened from the Characters column). A search finds a character by running number, by name, or by a Storage label (`#<guid>@<network code>`, or the GUID alone); **Show archived** includes archived characters, marked as such, whose files stay readable; the first 50 matches are listed, with a note when there are more; once a character is chosen, its Storages are offered, then the tree on the left and the selected item on the right.
- It shows the character's folders and files as a tree, with the MANAGER-08 tree behaviour: expand and collapse, sort by name or by creation date, folders first, the same defaults, and open folders kept after a refresh.
- Each folder and file shows its encryption level when it is not 0, and a gate mark when it is a gate by the SPEC-37 rule.
- Selecting a folder shows its name, creation and last change times, level and gate state. Selecting a file shows the same for its title, and its body as the character sees it, with its pictures and videos from the shared media library. The last change is the last addition, edit or rename; a move is no change (WEBFORM-08).
- Administrators see every folder and file, including what sits behind gates. Removed folders and files are not shown.
- Personal files live in one **Storage** per network of the character (WEBFORM-08, decided 2026-12-18). The screen chooses the Storage by network; a character with one Storage has it chosen at once and the choice is shown but cannot change, and a closed Storage is marked "(closed)".
- Each Storage shows its label, `#<guid>@<network code>`, the one hackers see for a Storage whose character has no open inbox there ([SPEC-68](SPEC-68-network-breach.md)), so a game master can tell whose Storage a player means.
  - The character search, shared with the Characters column, also finds a character by that label or by the GUID alone. A label whose network code is not the Storage's own finds nothing.
  - Row 70 builds the label and the search with the screen (moved from the WEBFORM-16 row with the user on 2026-12-23); row 101 ([WEBFORM-16](legacy-features/webforms/WEBFORM-16-network-account-list.md)) first shows the label to hackers.
  - A Storage that nobody has used has no GUID yet (WEBFORM-08): it shows **Not used yet** (Italian: **Non ancora usato**) instead, as no hacker can have seen a label for it. Opening this screen never creates one.
- Selecting an encrypted folder or file also shows its encryption history: helper, time and level, newest first. Encryption arrives with row 86 (WEBFORM-22), which adds the history to this view with its tests; row 70 builds the view without it.
- The view is read-only for folders and files: administrators cannot create, edit, move or remove them here. They can only set the protection level of the Storage itself ([SPEC-69](SPEC-69-inbox-and-storage-protection.md)).


## Acceptance criteria

- Readers and administrators can open **Personal files** from the navigation list, find any character by number, name or Storage label, choose one of its Storages (chosen at once when there is one, closed ones marked), and browse the tree, sort it, see each item's creation and last change times, and read every file.
- An encrypted folder or file shows its encryption history: helper, time and level, newest first (built with row 86).
- Each Storage that has a GUID shows its `#<guid>@<network code>` label, and the character search finds its character by it or by the GUID alone; one without a GUID shows **Not used yet**, and opening the screen stores nothing.
- The view changes no folder and no file, and offers no action to edit them. Game masters can set the level of the Storage itself ([SPEC-69](SPEC-69-inbox-and-storage-protection.md)).
- Empty trees, missing or removed files, very long bodies, and load failures are shown clearly, without stale details from another character.
- The backend exposes the view as authorized MVC/Siren resources under the character, read-only except for `set-storage-level`, which only administrators get; each request is authenticated and authorized independently.
- All labels are localized in English and Italian; user content is shown as entered.


## Verification

- API tests cover discovery, authorization for readers and administrators, a missing character, the Storages of a character (open and closed, with and without a GUID), the creation and last change times, the search by label and by GUID (also for an archived character), removed items, the encryption history, and that the level of the Storage is the only thing that can be changed, by administrators only.
- Management-client tests cover opening the screen from the navigation list, the character search with and without archived characters, the tree (expand, collapse, both sorts, level and gate marks), the Storage choice with its label or **Not used yet**, the times, file display with the encryption history, empty and error states, switching characters, and English and Italian labels.
