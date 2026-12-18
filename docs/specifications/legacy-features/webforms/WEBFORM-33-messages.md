# Web feature: Mailbox and messaging

> **Changed by [SPEC-49 Messages between inboxes](../../SPEC-49-messages-between-inboxes.md) on 2026-12-06:** messages go from an inbox to inboxes, fire and forget, and only between characters that share a network. Where this page differs, SPEC-49 applies.

**Legacy route:** `Messaggi\NewMessaggi.aspx`.

## Observed behavior

Displays paged incoming/outgoing message lists, marks a selected message read, shows sender/title/date/body and sent-message recipients, supports composing to saved contacts or entered names/IDs, replying to an incoming message, saving to personal files, soft-deleting a mailbox copy, and sending with optional fictional encryption.

## Decisions

Approved with the user on 2026-12-18, during the backlog grooming before Phase F.

### Mailbox

- The mailbox shows the inbox of the signed-in network (SPEC-49), in two views, **Inbox** and **Sent**, newest first, 20 per page.
- Opening a received message marks it read for that inbox. Home's mailbox tile shows the unread count.
- New messages appear without reloading, as the Management live updates do.
- The Sent view shows the addresses as typed, with no delivery information (fire and forget).
- **Hide** removes a message from this inbox's Inbox or Sent view only, after a confirmation, with no undo. The message itself never changes; administrators still see it.
- A received message offers **Add to contacts** on its sender, which opens the contact form of [WEBFORM-34](WEBFORM-34-contacts.md) with the name and address filled in. The contact keeps the sender's inbox.

### Compose and reply

- Recipients are typed as addresses or picked from the inbox's contacts, up to 200 (SPEC-49).
- The body is written with the content Markdown editor of WEBFORM-34. Players place no pictures or videos.
- Received and sent messages render the body as HTML, as the news feed does, with the content Markdown rules (SPEC-38).
- **Reply** fills in the sender as recipient and `Re: <title>`, all editable. There is no reply-all.
- An unsent draft is kept while the character stays signed in and is wiped on sign-out, so the next player on a shared device never sees it.

### Encryption

Approved with the user on 2026-12-18. The legacy page had **Cripta e invia** (Encrypt and send), with the same encryption control as personal files.

- Compose offers **Encrypt and send** beside **Send**. It opens the helper pop-over of [WEBFORM-08](WEBFORM-08-personal-files.md): helper credentials or access card, the same helper rules (including the attempt limit, sign-in reasons, cleared password and recorded failures), the typing minigame, then the send.
- The message's encryption level is the helper's encryption level, fixed for good, because messages never change. `MessageSent` records it; development databases are recreated (SPEC-08 pre-release rule).
- It covers the title, the body and the attachments, not the sender, the recipients or the time. It protects against hackers reading an outbox or inbox in Phase G ([WEBFORM-12](WEBFORM-12-hacked-inbox.md), [WEBFORM-15](WEBFORM-15-hacked-outbox.md)); real recipients and the sender always read it.
- The sender and recipients see a lock mark with the level. The Management application shows the level in the message details; administrators cannot set it when they send.

### Attachments

- A message can carry up to 5 files from the sender's Storage on this network (WEBFORM-08). Folders cannot be attached.
- The message keeps a copy of each file made at send time; later edits or removal of the original change nothing.
- Pictures and videos in an attached file are kept, and like message media can then never be removed from the library (SPEC-38).
- An attached copy carries no encryption level of its own: the message's encryption covers it. Attaching a file whose level is above 0 to a message sent without encryption shows a warning that hackers could read it.
- Received and sent messages list their attachments. A recipient reads each one and can **Save to Storage**.
- Administrators cannot attach files. The Management application shows attachments in the message details, read-only.

### Save to Storage

- **Save to Storage** copies a message's title and body, or an attachment, to the top folder of the Storage of the signed-in network. The copy starts at encryption level 0 and keeps its pictures and videos (WEBFORM-08).

## Acceptance criteria

- An authenticated character can switch between inbox and sent messages, page results, and read a selected message with accurate sender/recipient/time/read state.
- Compose supports one or more validated recipients (including contact selection), a title, and a content Markdown body; sending follows the SPEC-49 delivery and fire-and-forget rules.
- **Encrypt and send** checks the helper with the rules of WEBFORM-08 (attempt limit, sign-in reasons, password cleared, failures recorded) and stores the message's level; sender and recipients see the lock mark.
- Up to 5 Storage files can be attached; the message keeps copies made at send time; attaching an encrypted file to a message sent without encryption shows the warning; recipients read attachments and can save them to Storage.
- Reply pre-fills the source sender and subject context but remains editable before send.
- **Save to Storage** creates one owned copy at level 0; **Hide** affects only the current inbox's view, asks for confirmation, and gives clear success/error feedback.
- Sending, replying, saving, and deleting are idempotent on retry, and all operations enforce ownership and recipient rules server-side.
- Message body is rendered safely; encrypted display is explicitly fictional unless independently secured cryptography is implemented.
- Inbox/outbox empty states, invalid recipients, long messages, refresh, and navigation are accessible and preserve unsent drafts.
