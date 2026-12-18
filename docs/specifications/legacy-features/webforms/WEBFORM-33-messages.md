# Web feature: Mailbox and messaging

> **Changed by [SPEC-49 Messages between inboxes](../../SPEC-49-messages-between-inboxes.md) on 2026-12-06:** messages go from an inbox to inboxes, fire and forget, and only between characters that share a network. Where this page differs, SPEC-49 applies.

**Legacy route:** `Messaggi\NewMessaggi.aspx`.

## Observed behavior

Displays paged incoming/outgoing message lists, marks a selected message read, shows sender/title/date/body and sent-message recipients, supports composing to saved contacts or entered names/IDs, replying to an incoming message, saving to personal files, soft-deleting a mailbox copy, and sending with optional fictional encryption.

## Decisions

Approved with the user on 2026-12-18, during the backlog grooming before Phase F.

- A received message offers **Add to contacts** on its sender, which opens the contact form of [WEBFORM-34](WEBFORM-34-contacts.md) with the name and address filled in. The contact keeps the sender's inbox.
- Message bodies are shown with the web client's content Markdown renderer built in WEBFORM-34.

## Acceptance criteria

- An authenticated character can switch between inbox and sent messages, page results, and read a selected message with accurate sender/recipient/time/read state.
- Compose supports one or more validated recipients (including contact selection), a title, body, and optional in-game encryption metadata; the sender receives an outgoing record and each recipient receives an incoming record.
- Reply pre-fills the source sender and subject context but remains editable before send.
- Save-to-files creates one owned copy; soft delete affects only the current mailbox entry and requires clear success/error feedback.
- Sending, replying, saving, and deleting are idempotent on retry, and all operations enforce ownership and recipient rules server-side.
- Message body is rendered safely; encrypted display is explicitly fictional unless independently secured cryptography is implemented.
- Inbox/outbox empty states, invalid recipients, long messages, refresh, and navigation are accessible and preserve unsent drafts.
