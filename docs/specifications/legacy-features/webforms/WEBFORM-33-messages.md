# Web feature: Mailbox and messaging

> **Changed by [SPEC-73](../../SPEC-73-encryption-effort.md) (2026-12-30):** the sender has 30 minutes to send after an approval, and an approval that comes too early is refused. Where the two differ, SPEC-73 holds.

> **Changed by [SPEC-49 Messages between inboxes](../../SPEC-49-messages-between-inboxes.md) on 2026-12-06:** messages go from an inbox to inboxes, fire and forget, and only between characters that share a network. Where this page differs, SPEC-49 applies.

> **Changed on 2026-12-26 (Phase G grooming):** an inbox has its own protection level, shown on this page, and **Save to Storage** warns only when the copy ends up less protected than the original ([SPEC-69](../../SPEC-69-inbox-and-storage-protection.md)). The helper chooses the level to give ([CROSSCUT-04](../../CROSSCUT-04-hacking-simulation-rules-update.md)). A hacker can also find **hidden** messages, one level higher than they would be otherwise; [WEBFORM-12](WEBFORM-12-hacked-inbox.md) covers received and sent messages.

**Legacy route:** `Messaggi\NewMessaggi.aspx`.

## Observed behavior

Displays paged incoming/outgoing message lists, marks a selected message read, shows sender/title/date/body and sent-message recipients, supports composing to saved contacts or entered names/IDs, replying to an incoming message, saving to personal files, soft-deleting a mailbox copy, and sending with optional fictional encryption.

## Decisions

Approved with the user on 2026-12-18, during the backlog grooming before Phase F. The user approved the changes made during its review on 2026-12-18 and 2026-12-19.

### Mailbox

- The mailbox shows the inbox of the signed-in network (SPEC-49), in two views, **Inbox** and **Sent**, newest first, 20 per page.
- Home shows the mailbox tile only when the character has an open inbox on the signed-in network, as for **Contacts** (WEBFORM-34).
  - When there is none, or an administrator closes it while the player is signed in, every mailbox and message encryption request is refused with the existing `errors.noSenderInbox` (“This character has no inbox on this network.”), and the screen shows that text.
  - Contact requests follow the same rule in WEBFORM-34.
  - Closing or reopening the inbox sends the “inbox changed” signal.
  - An unsent draft stays on screen while the session lasts.
- Opening a received message marks it read for that inbox. Home's mailbox tile shows the unread count, which leaves out hidden messages, as “Messages: 3 unread” or “Messages: no unread” ([WEBFORM-38](WEBFORM-38-character-home.md)).
- New messages appear without reloading.
  - The player live-update contract: the connection authenticates with the character session and the server closes it when that session ends for any reason of [SPEC-43](../../SPEC-43-network-sign-in.md), not only on sign-out: it checks the session again before each signal and at least once a minute.
  - When the connection closes, the client checks its session: an ended one shows the ended-session screen and wipes drafts, while a lost connection with a valid session only reconnects and keeps them.
  - After every reconnect the client reloads the current view and the unread count once, because signals sent meanwhile are lost, as in MANAGER-04.
  - The connection carries only events for the signed-in character's own inbox and network; each event is a bare “inbox changed” or “feed changed” signal with no message, sender or recipient identifiers, and the client reloads through the normal authorized query. It is not the administrator hub.
  - One connection serves every page of the signed-in character, also for the notice of new messages and news in the top bar ([SPEC-61](../../SPEC-61-new-message-notice.md)).
- A reload keeps the current view, page, open message and its details, as in MANAGER-04; it never closes the message being read.
- The Sent view shows each address as typed, or as the picked contact showed it, when the message was sent. It never follows a rename and gives no delivery information (fire and forget).
- **Hide** removes a message from this inbox's Inbox or Sent view only, after a confirmation, with no undo. The message itself never changes; administrators still see it.
- A received message shows its sender only as the inbox's current address. The player API never sends the sender's character name in mailbox or contact responses, so a double agent keeps a separate name in each network (SPEC-48).
- A received message never shows its other recipients, or how many there were; only the Sent view lists recipients. Who else was written to could expose a double agent or a plot, and the legacy page showed recipients on sent messages only.
- A received message offers **Add to contacts** on its sender, which opens the contact form of [WEBFORM-34](WEBFORM-34-contacts.md) with the address filled in, and the inbox name (for example `shadow`) as the name. The contact keeps the sender's inbox unless the player changes the address (WEBFORM-34).
  - In that form the address is fixed text, not a field, so the form always adds a contact linked to the sender's inbox. A player who wants another address saves first, then changes it in Contacts, which drops the link. Decided with the user on 2026-12-24, during the review of row 71.

### Compose and reply

- Recipients are typed as addresses or picked from the inbox's contacts, up to 200 (SPEC-49).
  - One message can mix typed addresses, picked contacts and the unedited recipient of a reply.
  - An inbox reached by more than one of them gets the message once.
- For a picked contact that keeps its inbox (WEBFORM-34), the client sends the contact; for one added by hand, it sends the address shown.
  - When a contact sent this way was removed, or lost its inbox link, before the send, the whole send is refused with `errors.contactNotFound`: “A chosen contact has changed or no longer exists. Remove it and choose again.” (Italian “Un contatto scelto è cambiato o non esiste più. Rimuovilo e scegli di nuovo.”). The draft stays, with that contact marked.
- A retry is recognised by its request id before any recipient is resolved.
  - Recipients are compared as the client sent them: the typed address, the contact, or “the sender of the answered message”, never the address an inbox has now. So a rename, or a contact removed after a successful send, never refuses the retry.
- Row 71 moves player sends to the shared client request ids.
  - The client chooses only the request id, and the server chooses the message identifier.
  - The send and the closing of its id use the same saved record, each in one transaction, so a late copy can never pass after its id was closed.
  - This replaces today's check in the player send service, which recognises a repeat by a client-chosen message identifier and compares the stored addresses.
  - A player's reused id with different content answers `errors.requestIdInUse`, never `errors.messageIdInUse`.
  - Management sends are unchanged.
- After a send with no answer, the next **Send** of that draft always closes the old request id first, whether or not anything changed (the client request id rules of the [event-sourced domain](../../../architecture/event-sourced-domain.md) document).
  - If the first message had not arrived, its id is cancelled, a late copy of it is refused, and the draft is sent as it is now, with a new id.
  - If it was sent, nothing else is sent yet: the screen says “Your message was already sent. Send this one too?” (Italian “Il tuo messaggio è già stato inviato. Vuoi inviare anche questo?”) and keeps the draft until the player decides.
  - If closing gets no answer either, nothing is sent and the player can try again.
  - So the client never has to find out whether the text, an attached file or a contact changed meanwhile.
- In these rules, “sent” and “arrived” mean only that the server accepted the player's request, never that a recipient got the message.
  - An address that does not exist, a closed inbox and a reached inbox all give the same answers and the same texts, also after a lost reply.
  - The player still never learns whether an inbox or a character exists (SPEC-49).
- With a picked contact that keeps its inbox, the client also sends the link version the draft showed: an opaque value that changes only when the contact is linked to an inbox or loses its link, never on an inbox rename.
  - When it differs, or the contact has no link any more, the send is refused with `errors.contactNotFound`, so a message never goes to an address the draft did not show. It names no inbox.
- **Encrypt and send** follows the same rule: after a confirmation with no answer, the next **Encrypt and send** or **Send** closes the old request id first.
  - The pop-over offers **Back to message**, which keeps the encryption request.
  - If the first message had not arrived, the approval stays valid until it expires and confirms the draft as it is now.
  - If it was sent, the screen asks first; on yes, **Encrypt and send** starts a new encryption request.
  - The draft is never sent without encryption unless the player presses **Send**.
  - Built with row 86.
- The body is written with the content Markdown editor of WEBFORM-34. Players place no pictures or videos: the server refuses a player-written body containing any `media:` picture or video with `errors.playerMediaNotAllowed`, whatever the editor shows.
- Received and sent messages show the formatted body, as the news feed does, drawn from the server-parsed content of WEBFORM-34 with the content Markdown rules (SPEC-38).
- **Reply** fills in the sender as recipient and `Re: <title>`, all editable.
  - As in the Management application, the prefix is left out when the title already starts with it, ignoring case, and the result is cut to 128 characters.
  - There is no reply-all: a reply to every recipient would tell each one who else got the message, which a received message never shows (confirmed with the user on 2026-12-23).
  - While the player has not edited the filled-in recipient, the client sends no address for it, and the server takes the sender's inbox from the message being answered. So a reply still arrives when that inbox was renamed meanwhile, and never reaches another inbox that took the old name.
  - An edited recipient goes to the address as typed.
  - The Sent view keeps the address that inbox had when the reply was sent; this reveals nothing, as the received message already shows its current name.
  - Row 71 extends the player send service for this.
- An unsent draft is kept while the character stays signed in, so the next player on a shared device never sees it.
  - Drafts live only in the page's memory, never in browser storage, and are wiped whenever the character session ends for any reason: sign-out, the ended-session screen, opening sign-in, end of the game day, or a refused session check.

### Encryption

Approved with the user on 2026-12-18. The legacy page had **Cripta e invia** (Encrypt and send), with the same encryption control as personal files.

- Compose offers **Encrypt and send** beside **Send**.
  - It opens the encryption request pop-over of [WEBFORM-08](WEBFORM-08-personal-files.md); a helper approves the request on their own **Computer** screen ([WEBFORM-22](WEBFORM-22-computer-console.md)), or a sender with Access Cybersecurity approves it in the pop-over with **Approve it myself**.
  - Once approved, the pop-over shows the message's level and names every attachment whose effective level is higher, and the message is sent only when the sender confirms.
  - Closing the pop-over cancels the request and keeps the draft.
  - Built with row 86; row 71 builds messages without **Encrypt and send**.
- Before it creates the request, the server checks the recipients' format, the title, the body and the attachments.
  - It stores none of them, and refuses with the normal send errors, so no helper works on a message that cannot be sent.
  - Addresses are checked for format only, never for whether they exist.
- A send refused at confirmation does not use up the approved request.
  - The pop-over shows the error with **Back to message** (Italian **Torna al messaggio**), which keeps the approval until it expires.
  - After fixing the draft, **Encrypt and send** goes straight back to the confirmation with the same level.
- The approved request holds the level the server computed and is bound to the owner, the inbox and the device, for the time WEBFORM-22 sets.
  - **Encrypt and send** uses it up; the server never takes the message's level from the client, and an expired, used, cancelled or foreign request is refused with `errors.encryptionProofInvalid` (WEBFORM-08).
- A retry is recognised before the encryption request is checked: the same client request id with the same content returns the first result, so a lost reply never shows `errors.encryptionProofInvalid` for a message that was sent. Only a different send is refused as used.
- The message's encryption level is the helper's encryption level, fixed for good, because messages never change. `MessageSent` records it; development databases are recreated (SPEC-08 pre-release rule).
- It covers the title, the body and the attachments, not the sender, the recipients or the time. It protects against hackers reading an outbox or inbox in Phase G ([WEBFORM-12](WEBFORM-12-hacked-inbox.md)); real recipients and the sender always read it.
- The sender and recipients see a lock mark with the level. The Management application shows the level in the message details; administrators cannot set it when they send.

### Attachments

- A message can carry up to 5 files from the sender's Storage on this network (WEBFORM-08). Folders cannot be attached.
- The message keeps a copy of each file made at send time; later edits or removal of the original change nothing. Until then a draft only points to the file, so the file is sent as it is at send time.
- When an attached file was removed before the send, the whole send is refused with `errors.attachmentNotFound`: “An attached file no longer exists. Remove it and send again.” (Italian “Un file allegato non esiste più. Rimuovilo e invia di nuovo.”).
  - The draft stays, with that file marked.
- A retry is recognised by its request id before any attachment is read, with or without encryption. Attachments are compared by file identifier, not by their current content, so editing or removing the original after a successful send never refuses the retry or sends twice.
- Pictures and videos in an attached file are kept, and like message media can then never be removed from the library (SPEC-38). `MessageSent` records the distinct media of the body and of every attachment, and the in-use check covers both.
- An attached copy carries no encryption level of its own: the message's encryption covers it.
  - Attaching a file whose effective level (the highest level on its path: its own and every folder above it) is above 0 to a message sent without encryption, or at a lower level than that, shows a warning that hackers could read it more easily.
  - This warning leaves out the Storage's own protection level of Phase G on purpose: with it, a protected character would be warned about every file they attach.
- A file can be encrypted, or moved into an encrypted folder, after it was attached. So **Send** and the **Encrypt and send** confirmation carry the attachment levels the client last showed, and the server works them out again.
  - When a level is now higher than both the message's level and the level shown, nothing is sent, the draft and any approval stay, and the warning is shown again with the new levels to confirm.
  - The levels the client sends are only compared.
  - A repeated request is recognised first.
  - Built with row 86.
- Received and sent messages list their attachments. A recipient reads each one and can **Save to Storage**.
- Administrators cannot attach files. The Management application shows attachments in the message details, read-only.

### Save to Storage

- **Save to Storage** copies a message's title and body, or an attachment, to the top folder of the Storage of the signed-in network.
  - The copy follows the copy rules of WEBFORM-08.
- Saving a message, or one of its attachments, first warns that hackers could read the copy more easily, and asks for confirmation, but only when the copy would be less protected than the message ([SPEC-69](../../SPEC-69-inbox-and-storage-protection.md)).

### Implementation choices

Approved with the user on 2026-12-23, when row 71 started.

- Player live updates use their own SignalR hub, apart from the administrator hub; the web client adds the `@microsoft/signalr` package (MIT).
- Read and hidden are events on a stream for each inbox, with one read-model row for each inbox and message, because a sent message never changes.
- `MessageSent` keeps each attachment's copy (title, body and the file identifier it came from), made at send time.
- Opening a received message marks it read with a plain request and no client request id: marking it read again changes nothing.
- Row 71 left out the encryption parts; row 86 built them, as the acceptance criteria say.

## Acceptance criteria

- Every criterion below about encryption was built with row 86, not row 71: **Encrypt and send**, its request, confirmation, retry and `errors.encryptionProofInvalid`, the lock mark, the attachment level warning, and the warning when saving an encrypted message.
- An authenticated character can switch between inbox and sent messages, page results, and read a selected message with accurate sender, time and read state, and its recipients in the Sent view only.
- With no open inbox on that network the tile is hidden and every mailbox request answers `errors.noSenderInbox`, with API tests for a character with no inbox and for one closed during the session, and a web client test that the draft stays.
- The player API never sends a recipient the other recipients or their number, with an API test that sends one message to two recipients.
- After a reached inbox is renamed or closed, the sender's Sent list and message details are unchanged, and no player response holds the reached inbox or its delivery state, with an API test.
- Compose supports one or more validated recipients (including contact selection), a title, and a content Markdown body; sending follows the SPEC-49 delivery and fire-and-forget rules.
- **Encrypt and send** sends only with a request approved by a helper on their own Computer screen, or by the sender with **Approve it myself** (WEBFORM-08, WEBFORM-22), and stores the message's level; a test covers a sender with Access Cybersecurity doing it all on one device; sender and recipients see the lock mark.
- Up to 5 Storage files can be attached; the message keeps copies made at send time; attaching a file whose effective level (its own or any folder above it) is above the message's level shows the warning, including a level-0 file from an encrypted folder; recipients read attachments and can save them to Storage.
- A picture that only a message attachment still uses cannot be removed from the library (`errors.mediaInUse`), with an integration test that removes the original Storage file first.
- **Add to contacts** on a received message fills in the sender's address and inbox name, never the character's name. The server takes the linked inbox from the message only, and refuses a request that names an inbox with 400 and adds nothing, and changing the address drops the link (WEBFORM-34). Composing can pick a contact. Each has an API test.
- A reply whose recipient was not edited reaches the sender's inbox after a rename while the reply was open, also when another inbox has taken the old name, with an API test for each.
- Repeating a successful unedited reply after a rename, or a send to a linked contact after a rename or after that contact was removed, returns the first result and sends nothing more. A send that names a removed contact is refused with `errors.contactNotFound` and keeps the draft. A message to a linked contact and to the typed address of the same inbox arrives once. Each has an API test.
- Reply pre-fills the source sender and the title, editable before send. A title that already starts with `Re: ` gets no second prefix, and a 128-character title is cut to fit, with web client tests.
- No mailbox or contact response contains the sender's character name, with an API test where the inbox name differs from it.
- A player-written body with a `media:` picture or video is refused with `errors.playerMediaNotAllowed`; an expired, used, cancelled or foreign encryption request is refused with `errors.encryptionProofInvalid`, and a message level supplied by the client is refused (attachment levels are only compared).
- Live updates authenticate with the character session, carry only bare signals for the own inbox and network, and stop when the session ends for any reason, with integration tests for the end of the game day and a replaced card, and a client test that a lost connection with a valid session keeps the draft, and one that a message sent while the connection is down appears after the reconnect; a reload keeps the view, page and open message with its details, proved by a UI-level test that reloads while a message is open.
- Drafts are held only in memory and are gone after every way a session ends (sign-out, ended-session screen, opening sign-in, expiry, refused session check), each covered by a client test.
- **Save to Storage** creates one owned copy, with no level of its own, by the WEBFORM-08 copy rules; a copy less protected than the message warns and needs confirmation ([SPEC-69](../../SPEC-69-inbox-and-storage-protection.md)); **Hide** affects only the current inbox's view, takes an unread message out of the unread count (with an API test), asks for confirmation, and gives clear success/error feedback.
- A message with a removed attachment or a malformed address gets no request code, and a send refused at confirmation leaves the approved request usable after the draft is fixed, with API tests.
- An approved request sends nothing until the sender confirms the level shown; closing the pop-over sends nothing and keeps the draft. A web client test covers an attachment above the approved level.
- A file encrypted after it was attached is not sent by **Send**, nor by an **Encrypt and send** with a lower level, until the sender confirms the new warning; the approval stays usable. Each has an API test.
- A send with a removed attachment is refused with `errors.attachmentNotFound`, sends nothing and keeps the draft. Repeating a successful send after the original file was edited or removed returns the first result. Each has an API test.
- When 30 characters send a message with the same picture in an attachment at the same moment, all 30 are sent, with an integration test (WEBFORM-08).
- The Management message details list each attachment with its title and formatted body, pictures and videos included, read-only for readers and administrators (row 71), and show the encryption level (row 86).
  - Sending from the Management application offers neither.
  - API and Management-client tests cover both, in English and Italian.
- Repeating a successful **Encrypt and send** with the same request id returns the first result and sends nothing more, with an API test.
- After a send with no answer, the next **Send** asks when the first message had been sent, and sends the draft once, as it is now, when it had never arrived.
  - Web client tests cover both outcomes with an unchanged draft, a changed text, an edited attached file and an edited contact address; in the last case a new send is refused until the player chooses the contact again.
  - A first request that arrives after its id was cancelled is refused, and of a late first request and a cancellation at the same moment exactly one succeeds, each with an API test.
- After an **Encrypt and send** confirmation with no answer: when the first message had never arrived, the same approval confirms the draft as it is now; when it had been sent, the screen asks and then needs a new approval. Each has a web client test, built with row 86.
- A send that names a contact since linked to another inbox, with the old link version, is refused with `errors.contactNotFound` and reaches nobody; after an inbox rename alone it is sent. Each has an API test.
- A send, its repeat and the closing of its request id answer the same for an address that exists, one that does not and one whose inbox is closed, with an API test.
- A **Hide** that never arrived is not repeated when the player does something else with the message, with a web client test.
- Sending, replying, saving, and hiding are idempotent per request (a retry of the same request changes nothing more), and all operations enforce ownership and recipient rules server-side.
- Message body is rendered safely; encrypted display is explicitly fictional unless independently secured cryptography is implemented.
- Inbox/outbox empty states, invalid recipients, long messages, refresh, and navigation are accessible; live reloads and in-app navigation preserve unsent drafts while the session lasts, and a browser reload discards them, with a client test that a browser reload leaves no draft.
