# Web feature: Breached messages

> **Merged on 2026-12-26 (Phase G grooming, approved by the user).** This page now covers incoming and outgoing messages; [WEBFORM-15](WEBFORM-15-hacked-outbox.md) is merged into it. Hidden messages are listed with a mark and are one level harder. Stolen copies go to a datapad.

**Legacy routes:** `Hacking\HackedIncoming.aspx`, `Hacking\HackedOutgoing.aspx`.

## Observed behavior

Two pages list the target's incoming and outgoing messages, including entries deleted in the prior six months; deleted entries are harder to hack. Selecting a message shows its sender or recipients, title and body, supports simulated decryption, and allows copying after a successful challenge. Several legacy callbacks are not implemented.

## Dependencies

- An open inbox node: [WEBFORM-16](WEBFORM-16-network-account-list.md), and the breach rules of [SPEC-68](../../SPEC-68-network-breach.md), what a hacker never sees included.
- The mailbox: [WEBFORM-33](WEBFORM-33-messages.md). The decoding effect: [SPEC-37](../../SPEC-37-datapad-hacking.md). Datapads as drives: [SPEC-66](../../SPEC-66-datapads-as-drives.md).

## Decisions

### Lists

- An open inbox has two views, **Inbox** and **Sent**, newest first, 20 per page, with the messages delivered to and sent from that inbox only.
- An open message's row shows the sender or recipients, the title and the time. A locked one shows a padlock in place of the title.

### Hidden messages

- A message the owner hid from a view still shows there to a hacker, with the mark **Hidden** (Italian: **Nascosto**). Hidden messages are never dropped with age.
- Hiding makes it harder: its level becomes **the higher of its own level and the inbox's level, plus 1**. So it always needs a challenge.

  | Message | Inbox | Not hidden | Hidden |
  |---:|---:|---|---|
  | 0 | 0 | Open | Challenge at 1 |
  | 0 | 3 | Open with the inbox | Challenge at 4 |
  | 5 | 3 | Challenge at 5 | Challenge at 6 |

- It counts for each view and inbox apart: a message the sender hid is not harder in the inboxes that received it.

### Locked messages

- A message with a higher level than the inbox needs its own challenge at its own level. A plug can be used.
- **One message in several places.** The same message can show in the Sent view of its sender and in the inbox of each recipient.
  - A success opens it only in the view and inbox where it was played. So a hidden copy keeps its own challenge.
  - The cooldown belongs to the message, and holds for all its copies. So a failure cannot be tried again at once from another inbox.
  - For tracking (SPEC-70) each copy is a thing of its own, because a finding names the inbox.
- Before that, the hacker sees only the sender or recipients, the time and the padlock.
- The challenge opens the title, the body and the attachments together. The first time, the text decodes on screen.

### Reading and copying

- Reading never marks a message as read and changes no unread count. The owner sees no sign.
- The hacker cannot reply, hide or add a contact.
- **Copy to datapad** copies an open message, title and body, by the SPEC-68 rules. Each attachment is copied on its own.
- Opening and copying are each recorded with the hacker, the message and the time, for the Hacking log and for tracking ([SPEC-70](../../SPEC-70-breach-alerts-and-tracking.md)). A level 0 message counts as opened when the hacker reads it, not when the list shows it.
- Copying an attachment is recorded as its own action on the message. The Hacking log shows the attachment's title, as for any file; a tracking finding never does.

## Acceptance criteria

- Both views hold the messages of the breached inbox only, hidden ones included and marked.
- The three rows of the hidden table each have a test for both views, and one test shows that the other side of the same message is not harder.
- With one message in two open inboxes, hidden in one of them: a success in the other leaves the hidden copy locked, and a failure in either starts the cooldown in both. Each has a test.
- No answer holds the title, body or attachment names of a locked message, in the lists or in its details, with an API test for each view. The breach's media route (SPEC-68) serves a picture of an open message and of its attachment, and refuses one of a locked message, each with an API test.
- Without **Show levels to hackers** (SPEC-26), no answer holds the level number of a locked message, only that there is a padlock; with it on, both views show the number. Each has an API test.
- A received message shows no other recipient and not how many there were; a sent one shows its recipients and no delivery state.
- The unread count and read state of the owner are the same after a breach.
- A message hidden, or an inbox whose level is raised, during the breach follows its new state at the next request.
- Message and attachment copies arrive on the datapad with their media. Refusals and repeats behave as in [WEBFORM-11](WEBFORM-11-hacked-files.md).
- Paging, an empty view, a long message and an ended breach are clear and accessible.
- Openings and copies are in the Hacking log. A copied attachment is there with its title and its message, with a test.
- All labels and messages are in English and Italian.

## Verification

- Integration and API tests cover the rules above.
- Web client tests cover both views, the marks, the challenge, reading, copying, and English and Italian. Storybook gets stories for both views and an open message ([SPEC-52](../../SPEC-52-storybook.md)).
