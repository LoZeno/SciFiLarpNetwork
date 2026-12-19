# Web feature: Contacts

> **Changed by [SPEC-49 Messages between inboxes](../../SPEC-49-messages-between-inboxes.md) on 2026-12-06:** messages go from an inbox to inboxes, fire and forget, and only between characters that share a network. Where this page differs, SPEC-49 applies.

**Legacy route:** `Messaggi\NewRubrica.aspx`.

## Observed behavior

Lists a character's contacts with paging, supports adding a contact by character number and display name, and deleting selected entries.

## Decisions

Approved with the user on 2026-12-18, during the backlog grooming before Phase F. Everything here is approved, except the rules under **Not yet approved by the user**.

### Adding contacts

- A player adds a contact by hand on the Contacts screen: a name, an address and notes.
- A player can also add the sender of a received message with **Add to contacts**, which fills in the address, and the inbox name as the name, never the character's name.
  - The mailbox ([WEBFORM-33](WEBFORM-33-messages.md), row 68) adds this button; this row builds only the by-hand path.
- A contact added from a received message keeps the inbox it came from, so a later rename shows the new name (SPEC-49).
  - The server takes that inbox from the received message, never from the client.
  - Changing the address, before or after saving, drops the link: the contact becomes one added by hand and sends to the address as typed.
  - Changing only the name or notes keeps the link.
  - An address counts as changed only when the player edited it: the client sends an address only then, and the server never compares it with the inbox's current one. So an inbox renamed while a contact form, or the **Add to contacts** form, is open never drops the link.
- When **Add to contacts** meets a contact added by hand with the sender's address, it offers to link that contact instead of refusing: the name and the notes stay, and the contact then follows the inbox as one added from a message.
  - The player already has the address from the message, so this reveals nothing.
  - Built with row 68.
- An edit or removal of a contact that changed since it was read, for example on another device, is refused with `errors.changedOnAnotherDevice` and the texts and **Reload** button of [WEBFORM-08](WEBFORM-08-personal-files.md).
  - It overwrites nothing and keeps the typed values.
  - This row, the first to need it, adds the code, its texts and the button; `errors.concurrentChange` keeps its own.
- Adding, editing and removing a contact each carry a client request id, recognised before the version, the duplicate address and the limit are checked.
  - A retry after a lost reply returns the first result, by the client request id rules of the [event-sourced domain](../../../architecture/event-sourced-domain.md) document, which this row builds.
  - The same id with different content is refused with `errors.requestIdInUse`: “This was already saved with different content. Your text is kept: check it and try again.” (Italian “È già stato salvato con un contenuto diverso. Il tuo testo è conservato: controllalo e riprova.”). The client rules of that document make this rare, and no browser reload is needed.
- Adding a contact never reveals whether the address exists. The legacy rule that a target must be a valid character is dropped, because it would leak that.

### Rules

| Field or rule | Decision |
|---|---|
| Name | Required, 1–64 characters after trimming, any text, such as an alias. |
| Address | Required, `#<inbox name>@<network code>`, with the same format check and automatic `#` as the mailbox address field (SPEC-49). |
| Notes | Optional, content Markdown (below), up to 2,000 characters. |
| Same address twice | Refused with `errors.contactAlreadyExists`: “This address is already in your contacts.” (Italian “Questo indirizzo è già tra i tuoi contatti.”). The player edits the existing contact instead. It checks only the player's own list, so it reveals nothing. The check compares the addresses the contacts show now. It runs only when an address is added or edited, so a change to the name or the notes is never refused. |
| Same name twice | Allowed. |
| Limit | 200 contacts per inbox. One more is refused with `errors.tooManyContacts`: “You already have 200 contacts. Remove one to add another.” (Italian “Hai già 200 contatti. Eliminane uno per aggiungerne un altro.”). |
| List | Sorted by name, with a search on name, address and notes. No paging. Each row shows the first line of the notes as plain text. |
| Remove | Asks for confirmation, and removes only the contact. |

### Notes in content Markdown

- Notes use the shared content Markdown of [SPEC-35](../../SPEC-35-shared-media-library.md), as news, datapad files and messages: raw HTML and links are shown as text.
  - Pictures and videos are **not** allowed in notes: the server refuses notes containing any `media:` picture or video with `errors.playerMediaNotAllowed`.
  - This row adds its web client text in English and Italian: “Pictures and videos can't be added here.” (“Qui non si possono aggiungere immagini e video.”), and a test that every error code the player API can return has a web client text.
- The contact's details show the formatted notes by those rules.
- This row builds the web client's first content Markdown display and editor. The mailbox (row 68), personal files (row 66) and the news feed (row 70) reuse them.
- There is one parser.
  - The backend parses content Markdown with the shared Markdig pipeline of `SciFiLarpNetwork.ContentMarkdown`, the same one its checks use, and sends the web client a constrained block tree.
  - This row moves the block model and its builder from the Management application into the shared `SciFiLarpNetwork.ContentMarkdown` project (leaving out the Management-only media details and translation), so the Management preview and the player tree come from one builder with one set of tree tests.
  - The web client draws that tree with its own components and never parses Markdown or inserts an HTML string, so nothing the checks never saw can appear.
  - Raw HTML and links come as text; pictures and videos come only as media library identifiers, loaded through the player media access of [WEBFORM-08](WEBFORM-08-personal-files.md) (row 66), because today's media endpoint is for administrators only.
  - The Markdown does not say whether an item is a picture or a video, so the shared builder takes a lookup from identifier to kind: the backend fills it from the media library, the Management application from the items it has loaded. Each media block in the player tree carries the identifier, the kind, the text and, for a video, its options (autoplay, loop, controls), so the web client never guesses.
- The editor's preview asks the backend for the tree of the text being written, through an authorized preview action that saves nothing.
  - It asks 400 ms after typing stops, keeps one request in flight, and drops an answer for text that has since changed, so the preview always ends on the latest text.
- The editor has a toolbar with bold, italic, heading, bullet list and numbered list, like the Management editor without pictures. The preview sits beside the editor on wide screens, and behind **Write** and **Preview** tabs on phones.

### Who sees contacts

- Contacts belong to an inbox (SPEC-49).
  - Home shows the **Contacts** tile only when the character has an open inbox on the signed-in network.
  - With no open inbox there, or when an administrator closes it during the session, every contact request is refused with the existing `errors.noSenderInbox` (“This character has no inbox on this network.”), and the screen shows that text.
- A closed inbox keeps its contacts; they come back when it reopens.
- The Management application has no contacts view.
- Breached contacts stay omitted ([domain language](../../../architecture/domain-language-and-scope.md)).

## Acceptance criteria

- The preview sends no request while the player is typing and never more than one at a time, and a late answer never replaces a newer preview, with web client tests.
- A character can list, search, add, rename, and remove only their own contacts, in the inbox of the signed-in network.
- With no open inbox there, every contact request answers `errors.noSenderInbox`, with API tests for a character with no inbox and for one closed during the session, and a web client test of the text.
- Adding a contact never reveals whether its address exists; a duplicate address in the same inbox's contacts is refused. A contact added by hand looks the same after an inbox with its address is created, renamed or closed, with an API test.
- Changing the address of a contact added from a received message drops its inbox link, and a message to it goes to the new address, with an API test (built with row 68, WEBFORM-33).
- Renaming the inbox between opening a linked contact, or the **Add to contacts** form, and saving it without touching the address keeps the link, with an API test for each (built with row 68, WEBFORM-33).
- Deletion is confirmed and removes only the contact association, never the target character.
- Message composition can select a contact: one added from a received message sends to its inbox (shown by its current name), one added by hand sends to its address as typed. Neither reveals whether the address exists (built with row 68, WEBFORM-33).
- A stale edit or removal of a contact is refused with `errors.changedOnAnotherDevice`, overwrites nothing and keeps the typed values, with an API test and a web client test that checks the exact text.
- Repeating a successful add, edit or removal with the same request id returns the first result and changes nothing more, with an API test for each.
- The same request id with different content is refused with `errors.requestIdInUse`, and the same id sent by another character is a new request that never returns the first one's result, each with an API test.
- A save whose reply is lost, followed by a change of the text and another save, ends with the changed text saved once and no refusal, with web client tests for an edited contact and for a new one.
- The saved request data of an added, edited and then removed contact holds none of its text, and ids older than 7 days are deleted, each with an integration test.
- A removed contact keeps no name, address or notes in the current data, only in the event history, with an integration test.
- Invalid addresses, empty names, notes that break the content Markdown rules, the limit, and persistence failures have actionable feedback. A duplicate address answers `errors.contactAlreadyExists` and the limit `errors.tooManyContacts`, each with an API test.
- After a rename makes a linked contact and one added by hand show the same address, the name and the notes of both can still be edited, with an API test. **Add to contacts** on a message from an address already added by hand links that contact and keeps its name and notes, with an API test. Both are built with row 68.

## Not yet approved by the user

Chosen during the review of the Phase F grooming (PR #103), after the user last approved the review changes. Each point names a rule stated above.

- **Add to contacts** fills in the inbox name, never the character's name.
- An address counts as changed only when the player edited it.
- A contact linked by **Add to contacts** keeps its name and notes.
- A stale edit or removal answers `errors.changedOnAnotherDevice`.
- Client request ids on contacts, and the texts of `errors.requestIdInUse`.
- `errors.contactAlreadyExists` and `errors.tooManyContacts`, with their texts, and the duplicate check only when an address is added or edited.
- Each media block of the content tree carries its kind and its video options.
- With no open inbox every contact request answers `errors.noSenderInbox`.
- A removed contact keeps no text in the current data.
