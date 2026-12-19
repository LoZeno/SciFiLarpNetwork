# SPEC-49: Messages between inboxes

## Purpose and scope

With [SPEC-48](SPEC-48-character-networks-inboxes.md), characters receive messages in inboxes, one per network. This specification moves messages from characters to inboxes, makes sending "fire and forget", and lets messages cross networks only between characters that share a network.

It changes [MANAGER-04](legacy-features/manager-tabs/MANAGER-04-messages.md) in the backend and the Management application, and sets the rules that the player mailbox ([WEBFORM-33](legacy-features/webforms/WEBFORM-33-messages.md)) and contacts ([WEBFORM-34](legacy-features/webforms/WEBFORM-34-contacts.md)) follow when they are built.

Galactic messages in most science-fiction settings are fire and forget: a copy of real email delivery reports would cost too much energy. So a sender never learns whether an address exists; only a reply proves it.

Requested by the user on 2026-12-06, during the backlog grooming after Phase D.

## Dependencies

- Inboxes, inbox names, and character networks of [SPEC-48](SPEC-48-character-networks-inboxes.md).
- Messages of [MANAGER-04](legacy-features/manager-tabs/MANAGER-04-messages.md) and message content of [SPEC-38](SPEC-38-message-content-markdown.md).
- Development databases are recreated for this change ([SPEC-08](SPEC-08-event-sourced-domain.md), pre-release rule).

## Product model

Approved with the user on 2026-12-06.

### Addresses

- Players see and type an inbox as `#<inbox name>@<network code>`, for example `#vex-tarn@core-republic`. The `#` sets galactic messages apart from planet-bound email.
- An address field adds the `#` on the first key press, never doubles it when pasted text already starts with one, and shows the placeholder `#account@network` (Italian `#account@rete`). Input is not case-sensitive.
- The Management application shows an inbox as `<running number> - <character name> [<address>]`, for example `12 - Vex Tarn [#vex-tarn@core-planets]`, followed by the archived tag when the character is archived (decided 2026-12-08).
- Messages store inboxes, not names, so renaming an inbox changes the sender shown on a received message and every place in the Management application. A player's Sent view keeps each address as it was when the message was sent, because following a rename would reveal that the address exists.

### Messages

- A message has a sender inbox, one or more recipients, a title, a body, the time it was sent, and, for a reply, the message it replies to. A sent message never changes and is never deleted, as before.
- A player who receives a message never sees its other recipients or their number ([WEBFORM-33](legacy-features/webforms/WEBFORM-33-messages.md), 2026-12-18).
- Each recipient keeps the address as given and the inbox it reached, if any. A message holds at most 200 recipients; a recipient given twice is kept once.
- The sender inbox must be open, and its character must not be archived, as before. Otherwise character status does not matter: an administrator can send from a character that is Retired, Dead, or not registered for any event.

### Delivery

- Delivery is decided once, at send time, for each recipient on its own. A recipient is reached when:
  - the address names an existing, open inbox;
  - the inbox's character is not archived; and
  - the sender's character and the recipient's character have at least one network in common (the networks they have under SPEC-48, inboxes not counted). A disabled network still counts (decided 2026-12-08).
- An inbox created or reopened later never receives earlier messages.
- A message that reaches none of its recipients is still sent and stored, so game masters see the addresses that were tried (decided 2026-12-08).
- Example: A has the default network and an inbox in `core-planets`; B has the default network and an inbox in `outer-rim-federation`. They share the default network, so each can write to the other's inbox. If both also had `spice-trade`, that would be enough as well.

### Fire and forget (players)

- A player always sees "sent". An unknown inbox name, an unknown network code, and an existing inbox with no common network all look the same to the sender.
- Only malformed addresses are refused, with a clear message: a missing `#name` or `@code`, spaces, or characters outside the inbox-name and network-code rules.
- The backend service for player sends is built with this specification; its HTTP route comes with WEBFORM-33 (decided 2026-12-08). It takes the signed-in character and network, never an inbox id, and sends from that character's inbox there; without one it answers `errors.noSenderInbox`. A player's reply must answer a message delivered to that inbox; any other source answers `errors.unknownReplySource`, as an unknown one does.

### Management application

- Sender and recipients are chosen as inboxes: the character, then its inbox when it has more than one. The inbox choice lists addresses, with closed inboxes marked "(closed)"; a character with one inbox has it chosen at once, and a character without inboxes is said to have none. Only an open inbox can be the sender; any inbox can be a recipient (decided 2026-12-08).
- Before sending, the dialog shows each recipient that would not be reached and why (archived character, closed inbox, or no network in common; an inbox that no longer exists fails the check instead), updated as the sender and recipients change. Sending needs no extra confirmation and still delivers to the others. Administrators are not players, so they are told.
- The list and details show the sender and recipients as inboxes. A recipient that was not reached shows the address as given, marked **Not delivered** (Italian **Non recapitato**).
- A filter lists messages with undelivered addresses, so game masters notice addresses that players tried, such as `#high-council@evronian-empire`, and can create that inbox to reply. It works alone or with the incoming filter. The list shows how many addresses each message did not reach.
- The incoming filter chooses a character and then one of its inboxes, or all of them. A new message started from a filtered list has the chosen inbox, or the character's only inbox, as recipient.
- A reply starts from the inbox being viewed, or else the viewed character's first reached inbox, or else the source's first reached recipient, as sender (only when that inbox is open), and the source's sender inbox as recipient.

### Player mailbox and contacts (rules for WEBFORM-33 and WEBFORM-34)

- An inbox opens only on its own network: a character signed in to a network sees, and sends from, its inbox in that network only. Without an inbox there, the mailbox says so.
- Contacts belong to an inbox, so a double agent keeps separate contact lists in each network.
- A contact has a name (any text the player chooses, such as an alias), an address, and notes. Adding a contact never reveals whether the address exists. A contact added from a received message shows that inbox's current name after a rename. A contact added by hand stays the address as typed, unless the player links it to the sender of a received message with **Add to contacts**, whose address the player already has; without a link, following a rename would reveal that the address exists (changed by [WEBFORM-34](legacy-features/webforms/WEBFORM-34-contacts.md) on 2026-12-18).

## Acceptance criteria

- Messages are sent from an open inbox to addresses or inboxes, with delivery decided at send time by the rules above, and stored with each recipient's address and reached inbox.
- Players are never told whether an address exists or was reached; only malformed addresses are refused.
- In the Management application, administrators pick inboxes, see unreached recipients and their reasons before sending, see **Not delivered** addresses, and can filter messages with undelivered addresses.
- Renaming an inbox changes how existing messages show it in the Management application and as the sender of a received message, never in a player's Sent view.
- Live updates, replies, and repeated submissions keep working as in MANAGER-04.
- All labels and messages are in English and Italian.

## Verification

- xUnit tests cover address parsing and formats, the common-network rule (default and non-default), closed and unknown inboxes, per-recipient delivery, no late delivery, duplicate recipients, the 200 limit, and replies.
- Service tests verify that player sends reveal nothing about delivery and refuse only malformed addresses; API tests verify that administrators get the reasons and the undelivered filter. API tests for the player route belong to WEBFORM-33.
- Management-client tests cover choosing inboxes, the pre-send warnings, **Not delivered** marks, the undelivered filter, the inbox filter, replies, and English and Italian labels.
- Web client tests for the address field (the automatic `#`, the placeholder, pasting) belong to WEBFORM-33 and WEBFORM-34.

## Not yet approved by the user

Chosen during the review of the Phase F grooming (PR #103), after the user last approved the review changes. Each point names a rule stated above.

- A player's Sent view keeps each address as it was at send time.
- A player who receives a message never sees its other recipients or their number.
