# Web feature: Mailbox and messaging

> **Changed by [SPEC-49 Messages between inboxes](../../SPEC-49-messages-between-inboxes.md) on 2026-12-06:** messages go from an inbox to inboxes, fire and forget, and only between characters that share a network. Where this page differs, SPEC-49 applies.

**Legacy route:** `Messaggi\NewMessaggi.aspx`.

## Observed behavior

Displays paged incoming/outgoing message lists, marks a selected message read, shows sender/title/date/body and sent-message recipients, supports composing to saved contacts or entered names/IDs, replying to an incoming message, saving to personal files, soft-deleting a mailbox copy, and sending with optional fictional encryption.

## Decisions

Approved with the user on 2026-12-18, during the backlog grooming before Phase F. The user also approved, on the same day, the changes marked “found in review” or “review round 12”.

### Mailbox

- The mailbox shows the inbox of the signed-in network (SPEC-49), in two views, **Inbox** and **Sent**, newest first, 20 per page.
- Opening a received message marks it read for that inbox. Home's mailbox tile shows the unread count, which leaves out hidden messages (review round 14, 2026-12-18).
- New messages appear without reloading. The player live-update contract (found in review on 2026-12-18): the connection authenticates with the character session and the server closes it when that session ends for any reason of [SPEC-43](../../SPEC-43-network-sign-in.md), not only on sign-out: it checks the session again before each signal and at least once a minute. When the connection closes, the client checks its session: an ended one shows the ended-session screen and wipes drafts, while a lost connection with a valid session only reconnects and keeps them (review round 14, 2026-12-18). After every reconnect the client reloads the current view and the unread count once, because signals sent meanwhile are lost, as in MANAGER-04 (review round 17, 2026-12-18). The connection carries only events for the signed-in character's own inbox and network; each event is a bare “inbox changed” or “feed changed” signal with no message, sender or recipient identifiers, and the client reloads through the normal authorized query. It is not the administrator hub.
- A reload keeps the current view, page, open message and its details, as in MANAGER-04; it never closes the message being read (found in review on 2026-12-18).
- The Sent view shows each address as typed, or as the picked contact showed it, when the message was sent. It never follows a rename and gives no delivery information (fire and forget) (review round 18, 2026-12-18).
- **Hide** removes a message from this inbox's Inbox or Sent view only, after a confirmation, with no undo. The message itself never changes; administrators still see it.
- A received message shows its sender only as the inbox's current address. The player API never sends the sender's character name in mailbox or contact responses, so a double agent keeps a separate name in each network (SPEC-48) (review round 13, 2026-12-18).
- A received message never shows its other recipients, or how many there were; only the Sent view lists recipients. Who else was written to could expose a double agent or a plot, and the legacy page showed recipients on sent messages only (review round 19, 2026-12-18).
- A received message offers **Add to contacts** on its sender, which opens the contact form of [WEBFORM-34](WEBFORM-34-contacts.md) with the address filled in, and the inbox name (for example `shadow`) as the name. The contact keeps the sender's inbox unless the player changes the address (WEBFORM-34).

### Compose and reply

- Recipients are typed as addresses or picked from the inbox's contacts, up to 200 (SPEC-49).
- The body is written with the content Markdown editor of WEBFORM-34. Players place no pictures or videos: the server refuses a player-written body containing any `media:` picture or video with `errors.playerMediaNotAllowed`, whatever the editor shows.
- Received and sent messages show the formatted body, as the news feed does, drawn from the server-parsed content of WEBFORM-34 with the content Markdown rules (SPEC-38).
- **Reply** fills in the sender as recipient and `Re: <title>`, all editable. As in the Management application, the prefix is left out when the title already starts with it, ignoring case, and the result is cut to 128 characters. There is no reply-all. While the player has not edited the filled-in recipient, the client sends no address for it, and the server takes the sender's inbox from the message being answered. So a reply still arrives when that inbox was renamed meanwhile, and never reaches another inbox that took the old name. An edited recipient goes to the address as typed. The Sent view keeps the address that inbox had when the reply was sent; this reveals nothing, as the received message already shows its current name. Row 68 extends the player send service for this (review round 24, 2026-12-19).
- An unsent draft is kept while the character stays signed in, so the next player on a shared device never sees it. Drafts live only in the page's memory, never in browser storage, and are wiped whenever the character session ends for any reason: sign-out, the ended-session screen, opening sign-in, end of the game day, or a refused session check (found in review on 2026-12-18).

### Encryption

Approved with the user on 2026-12-18. The legacy page had **Cripta e invia** (Encrypt and send), with the same encryption control as personal files.

- Compose offers **Encrypt and send** beside **Send**. It opens the encryption request pop-over of [WEBFORM-08](WEBFORM-08-personal-files.md); a helper approves the request on their own **Computer** screen ([WEBFORM-22](WEBFORM-22-computer-console.md)), or a sender with Access Cybersecurity approves it in the pop-over with **Approve it myself**. Once approved, the pop-over shows the message's level and names every attachment whose effective level is higher, and the message is sent only when the sender confirms. Closing the pop-over cancels the request and keeps the draft (review round 12, 2026-12-18). Built with row 82; row 68 builds messages without **Encrypt and send**.
- Before it creates the request, the server checks the recipients' format, the title, the body and the attachments. It stores none of them, and refuses with the normal send errors, so no helper works on a message that cannot be sent. Addresses are checked for format only, never for whether they exist (review round 22, 2026-12-19).
- A send refused at confirmation does not use up the approved request. The pop-over shows the error with **Back to message** (Italian **Torna al messaggio**), which keeps the approval until it expires. After fixing the draft, **Encrypt and send** goes straight back to the confirmation with the same level (review round 22, 2026-12-19).
- The approved request holds the level the server computed and is bound to the owner, the inbox and the device, for the time WEBFORM-22 sets. **Encrypt and send** uses it up; the server never reads a level from the client, and an expired, used, cancelled or foreign request is refused with `errors.encryptionProofInvalid` (WEBFORM-08).
- A retry is recognised before the encryption request is checked: the same client request id with the same content returns the first result, so a lost reply never shows `errors.encryptionProofInvalid` for a message that was sent. Only a different send is refused as used (found in review on 2026-12-18).
- The message's encryption level is the helper's encryption level, fixed for good, because messages never change. `MessageSent` records it; development databases are recreated (SPEC-08 pre-release rule).
- It covers the title, the body and the attachments, not the sender, the recipients or the time. It protects against hackers reading an outbox or inbox in Phase G ([WEBFORM-12](WEBFORM-12-hacked-inbox.md), [WEBFORM-15](WEBFORM-15-hacked-outbox.md)); real recipients and the sender always read it.
- The sender and recipients see a lock mark with the level. The Management application shows the level in the message details; administrators cannot set it when they send.

### Attachments

- A message can carry up to 5 files from the sender's Storage on this network (WEBFORM-08). Folders cannot be attached.
- The message keeps a copy of each file made at send time; later edits or removal of the original change nothing. Until then a draft only points to the file, so the file is sent as it is at send time.
- When an attached file was removed before the send, the whole send is refused with `errors.attachmentNotFound`: “An attached file no longer exists. Remove it and send again.” (Italian “Un file allegato non esiste più. Rimuovilo e invia di nuovo.”). The draft stays, with that file marked (review round 21, 2026-12-18).
- A retry is recognised by its request id before any attachment is read, with or without encryption. Attachments are compared by file identifier, not by their current content, so editing or removing the original after a successful send never refuses the retry or sends twice (review round 21, 2026-12-18).
- Pictures and videos in an attached file are kept, and like message media can then never be removed from the library (SPEC-38). `MessageSent` records the distinct media of the body and of every attachment, and the in-use check covers both (review round 13, 2026-12-18).
- An attached copy carries no encryption level of its own: the message's encryption covers it. Attaching a file whose effective level (the highest level on its path: its own and every folder above it) is above 0 to a message sent without encryption, or at a lower level than that, shows a warning that hackers could read it more easily. This warning leaves out the account's own protection level of Phase G on purpose: with it, a protected character would be warned about every file they attach (review round 19, 2026-12-18).
- Received and sent messages list their attachments. A recipient reads each one and can **Save to Storage**.
- Administrators cannot attach files. The Management application shows attachments in the message details, read-only.

### Save to Storage

- **Save to Storage** copies a message's title and body, or an attachment, to the top folder of the Storage of the signed-in network. The copy starts at encryption level 0 and keeps its pictures and videos, by the copy rules of WEBFORM-08: a numbered title suffix on a clash, and `errors.storageFull` when the Storage is full.
- Saving an encrypted message, or one of its attachments, first warns that hackers could read the copy more easily, and asks for confirmation (found in review on 2026-12-18).

## Acceptance criteria

- Every criterion below about encryption is built with row 82, not row 68: **Encrypt and send**, its request, confirmation, retry and `errors.encryptionProofInvalid`, the lock mark, the attachment level warning, and the warning when saving an encrypted message. Until then every message and attachment has level 0 (review round 16, 2026-12-18).
- An authenticated character can switch between inbox and sent messages, page results, and read a selected message with accurate sender, time and read state, and its recipients in the Sent view only. The player API never sends a recipient the other recipients or their number, with an API test that sends one message to two recipients.
- After a reached inbox is renamed or closed, the sender's Sent list and message details are unchanged, and no player response holds the reached inbox or its delivery state, with an API test.
- Compose supports one or more validated recipients (including contact selection), a title, and a content Markdown body; sending follows the SPEC-49 delivery and fire-and-forget rules.
- **Encrypt and send** sends only with a request approved by a helper on their own Computer screen, or by the sender with **Approve it myself** (WEBFORM-08, WEBFORM-22), and stores the message's level; a test covers a sender with Access Cybersecurity doing it all on one device; sender and recipients see the lock mark.
- Up to 5 Storage files can be attached; the message keeps copies made at send time; attaching a file whose effective level (its own or any folder above it) is above the message's level shows the warning, including a level-0 file from an encrypted folder; recipients read attachments and can save them to Storage.
- A picture that only a message attachment still uses cannot be removed from the library (`errors.mediaInUse`), with an integration test that removes the original Storage file first.
- **Add to contacts** on a received message fills in the sender's address and inbox name, never the character's name. The server takes the linked inbox from the message and ignores one sent by the client, and changing the address drops the link (WEBFORM-34). Composing can pick a contact. Each has an API test (review round 15, 2026-12-18).
- A reply whose recipient was not edited reaches the sender's inbox after a rename while the reply was open, also when another inbox has taken the old name, with an API test for each.
- Reply pre-fills the source sender and the title, editable before send. A title that already starts with `Re: ` gets no second prefix, and a 128-character title is cut to fit, with web client tests.
- No mailbox or contact response contains the sender's character name, with an API test where the inbox name differs from it.
- A player-written body with a `media:` picture or video is refused with `errors.playerMediaNotAllowed`; an expired, used, cancelled or foreign encryption request is refused with `errors.encryptionProofInvalid`, and a client-supplied level is refused.
- Live updates authenticate with the character session, carry only bare signals for the own inbox and network, and stop when the session ends for any reason, with integration tests for the end of the game day and a replaced card, and a client test that a lost connection with a valid session keeps the draft, and one that a message sent while the connection is down appears after the reconnect; a reload keeps the view, page and open message with its details, proved by a UI-level test that reloads while a message is open.
- Drafts are held only in memory and are gone after every way a session ends (sign-out, ended-session screen, opening sign-in, expiry, refused session check), each covered by a client test.
- **Save to Storage** creates one owned copy at level 0 by the WEBFORM-08 copy rules; saving an encrypted message or attachment warns and needs confirmation; **Hide** affects only the current inbox's view, takes an unread message out of the unread count (with an API test), asks for confirmation, and gives clear success/error feedback.
- A message with a removed attachment or a malformed address gets no request code, and a send refused at confirmation leaves the approved request usable after the draft is fixed, with API tests.
- An approved request sends nothing until the sender confirms the level shown; closing the pop-over sends nothing and keeps the draft. A web client test covers an attachment above the approved level.
- A send with a removed attachment is refused with `errors.attachmentNotFound`, sends nothing and keeps the draft. Repeating a successful send after the original file was edited or removed returns the first result. Each has an API test.
- Repeating a successful **Encrypt and send** with the same request id returns the first result and sends nothing more, with an API test.
- Sending, replying, saving, and hiding are idempotent per request (a retry of the same request changes nothing more), and all operations enforce ownership and recipient rules server-side.
- Message body is rendered safely; encrypted display is explicitly fictional unless independently secured cryptography is implemented.
- Inbox/outbox empty states, invalid recipients, long messages, refresh, and navigation are accessible; live reloads and in-app navigation preserve unsent drafts while the session lasts, and a browser reload discards them, with a client test that a browser reload leaves no draft.
