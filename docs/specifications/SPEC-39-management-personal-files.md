# SPEC-39: Personal files in the Management application


## Purpose and scope

[WEBFORM-08](legacy-features/webforms/WEBFORM-08-personal-files.md) lets a character keep personal files in the web client, but no specification lets administrators see them. This specification adds a read-only view of a character's personal files to the Management application, so organizers can follow what characters store.

Requested by the user on 2026-12-02.

Personal files are fictional game content. Fictional encryption never protects real data ([domain language](../architecture/domain-language-and-scope.md)).


## Dependencies

- The personal files of [WEBFORM-08](legacy-features/webforms/WEBFORM-08-personal-files.md), with their folders and the shared tree part of [MANAGER-08](legacy-features/manager-tabs/MANAGER-08-datapads-files.md).
- The Characters screen of [MANAGER-01](legacy-features/manager-tabs/MANAGER-01-players-characters.md), and administrator authorization of [SPEC-25](SPEC-25-administrator-authentication-authorization.md).
- The gate rule of [SPEC-37](SPEC-37-datapad-hacking.md), for showing levels and gates.


## Product model

Approved with the user on 2026-12-02:

- The Characters screen offers **Personal files** (Italian: **File personali**) for the selected character.
- It shows the character's folders and files as a tree, with the MANAGER-08 tree behaviour: expand and collapse, sort by name or by creation date, folders first, the same defaults, and open folders kept after a refresh.
- Each folder and file shows its encryption level when it is not 0, and a gate mark when it is a gate by the SPEC-37 rule.
- Selecting a folder shows its name, level and gate state. Selecting a file shows its title, level, gate state, and body as the character sees it, with its pictures and videos from the shared media library.
- Administrators see every folder and file, including what sits behind gates. Removed folders and files are not shown.
- Personal files live in one **Storage** per network of the character (WEBFORM-08, decided 2026-12-18). The view first chooses the Storage by network; a character with one Storage has it chosen at once, and a closed Storage is marked "(closed)".
- Each Storage shows its label, `#<guid>@<network code>`, the one hackers see for an account with no open inbox ([SPEC-50](SPEC-50-remote-hacking-bridges.md)).
  - The Characters search also finds a character by that label or by the GUID alone, so a game master can tell whose account a player means.
  - Row 87 ([WEBFORM-16](legacy-features/webforms/WEBFORM-16-network-account-list.md)), which first shows the label to hackers, adds both with their tests; row 67 builds the view without them.
  - A Storage that nobody has used has no GUID yet (WEBFORM-08): it shows **Not used yet** (Italian: **Non ancora usato**) instead, as no hacker can have seen a label for it. Opening this view never creates one.
- Selecting an encrypted folder or file also shows its encryption history: helper, time and level, newest first. Encryption arrives with row 82 (WEBFORM-22), which adds the history to this view with its tests; row 67 builds the view without it.
- The view is read-only: administrators cannot create, edit, move or remove personal files here.


## Acceptance criteria

- Readers and administrators can open the personal files of any character, choose one of its Storages (chosen at once when there is one, closed ones marked), and browse the tree, sort it, and read every file.
- An encrypted folder or file shows its encryption history: helper, time and level, newest first (built with row 82).
- Each Storage that has a GUID shows its `#<guid>@<network code>` label, and the Characters search finds its character by it; one without a GUID shows **Not used yet**, and opening the view stores nothing (built with row 87, with Management and API tests).
- The view changes nothing and offers no edit action.
- Empty trees, missing or removed files, very long bodies, and load failures are shown clearly, without stale details from another character.
- The backend exposes the view as authorized, read-only MVC/Siren resources under the character; each request is authenticated and authorized independently.
- All labels are localized in English and Italian; user content is shown as entered.


## Verification

- API tests cover discovery, authorization for readers and administrators, a missing character, the Storages of a character (open and closed), removed items, the encryption history, and that no write action is offered.
- Management-client tests cover opening the view from the Characters screen, the tree (expand, collapse, both sorts, level and gate marks), the Storage choice, file display with the encryption history, empty and error states, switching characters, and English and Italian labels.

## Not yet approved by the user

Chosen during the review of the Phase F grooming (PR #103), after the user last approved the review changes. Each point names a rule stated above.

- The Storage label in the view, the Characters search by it, and **Not used yet** for a Storage with no GUID.
