# SPEC-68: Breaching a network

## Purpose and scope

A hacker breaks into a network from its own sign-in screen, before anyone signs in, as in the legacy application. This specification gives each network a level, adds the **hacking access** to the sign-in screen, and defines the breach: how it starts, how long it lasts, what it can reach, what a hacker may see, and where stolen copies go.

Every feature that works inside a breached network follows the rules here: [WEBFORM-16](legacy-features/webforms/WEBFORM-16-network-account-list.md), [WEBFORM-11](legacy-features/webforms/WEBFORM-11-hacked-files.md), [WEBFORM-12](legacy-features/webforms/WEBFORM-12-hacked-inbox.md), [WEBFORM-14](legacy-features/webforms/WEBFORM-14-hacked-news.md), [SPEC-70](SPEC-70-breach-alerts-and-tracking.md), [SPEC-56](SPEC-56-planting-fake-news.md) and [SPEC-50](SPEC-50-remote-hacking-bridges.md).

Decided with the user on 2026-12-26, during the backlog grooming before Phase G. The rules on who can be breached and what a hacker sees were approved between 2026-12-06 and 2026-12-19 and moved here from SPEC-50, because they are needed long before bridges.

Like every hacking feature, this is a game-only simulation ([domain language](../architecture/domain-language-and-scope.md)).

## Dependencies

- Networks ([MANAGER-11](legacy-features/manager-tabs/MANAGER-11-networks.md)), device registration ([SPEC-41](SPEC-41-device-registration.md)), sign-in ([SPEC-43](SPEC-43-network-sign-in.md)), access cards ([SPEC-44](SPEC-44-network-access-cards.md)) and sign-in credentials ([SPEC-45](SPEC-45-sign-in-credentials.md)).
- Inboxes ([SPEC-48](SPEC-48-character-networks-inboxes.md)) and Storages ([WEBFORM-08](legacy-features/webforms/WEBFORM-08-personal-files.md)).
- The challenge ([CROSSCUT-03](CROSSCUT-03-server-authoritative-hacking-challenges.md), [SPEC-64](SPEC-64-hacking-challenge-screen.md)), the Hacking log ([SPEC-65](SPEC-65-hacking-log.md)) and read-write datapads ([SPEC-66](SPEC-66-datapads-as-drives.md)).

## Observed legacy behavior

- Every sign-in page had a link **Accesso per tentativo di hacking**. It asked for the hacker's character number and password. The hacker did not need to belong to that network.
- The network itself had hacking level 0 and took no plug. A success opened the list of its accounts; a failure ended the session.
- The breach listed the living characters whose faction matched the network. Player characters were listed only when registered for an event day in the last year; non-player characters always.

## Product model

### The network's level

- A network has a **protection level**: a whole number of 0 or more, with no maximum. It is 1 by default, also for networks that already exist.
- Administrators set it in the network's dialog on the Management **Networks** screen (label **Protection level**, Italian **Livello di protezione**). It is shown in the network's details.
- When the field holds 0, the dialog shows a yellow warning and still saves: “With level 0, hackers have free entry to this network.” (Italian “Con il livello 0 gli hacker hanno libero accesso a questa rete.”).
- Characters can never change it, whatever their skills.

### Hacking access

- Every network sign-in screen has a small link **Hacking access** (Italian: **Accesso per hacking**). It opens `/networks/{code}/hacking-access`, in the network's look.
- The hacker says who they are, in one of the ways of the sign-in screen:

  | With | Works on |
  |---|---|
  | Access card's QR code, or its access code typed | Any network the device is registered for |
  | Username and password | Only networks the character has |

- The server then checks, in this order: the device check of SPEC-41; the card or credentials are recognised; the character and its player are Active; the character is registered for the current game day; with a username, the character has the network; the character has Access Hacking.
- A refusal looks like a sign-in refusal, with the same heading, texts and codes, plus `errors.hackingNotAllowed` ([SPEC-26](SPEC-26-hacking-game-settings.md)) for the last check. Attempts share the limit of sign-in attempts.
- An access card therefore opens the hacking access of an enemy network, though it never signs its owner in there.

### Hacking session

- An accepted hacker gets a **hacking session**, bound to the device and the network. It is not a character session: it opens no home, mailbox or other player page.
- Starting one ends any session on the device, and opening a sign-in screen ends the hacking session.
- **Level 0:** the breach starts at once, with no challenge.
- **Level 1 or more:** the hacker plays a challenge at the network's level. A plug is not accepted. A failure keeps the session, so the hacker can wait for the cooldown there. The cooldown's target is the network.
- **Its end.** A hacking session ends with its breach. Before the breach starts, it ends in the same ways: **Leave**, the end of the game day, 2 minutes without contact from the page, a sign-in screen or a new hacking access opened on the device, or a sign-in rule that stops holding, which is checked on every request. The open page keeps in contact by itself, so the hacker can wait there for a cooldown of any length. After the end, the next person on that device must say who they are.

### How long a breach lasts

A breach starts when the network opens and ends at the first of these:

- the hacker presses **Leave** (Italian: **Esci**), which is always on screen. It asks nothing, except during a challenge (the question of SPEC-64) or with unsaved text in a form (the question of [SPEC-58](SPEC-58-web-client-layout-and-navigation.md));
- the current game day ends;
- the server has heard nothing from the page for 2 minutes, for example because the tab was closed. A reload within that time goes on where it was;
- a sign-in screen or a new hacking access is opened on the device;
- a sign-in rule stops holding: the character is no longer Active or registered for the day, its access card was printed again, its credentials were replaced, the device lost the network, or the network was disabled.

**One breach at a time.** A character has at most one breach of a network, local or remote. Starting a second one, on any device, ends the first.

A new breach starts from nothing: what was open before must be opened again. An ended breach shows “The connection was closed.” (Italian “La connessione è stata chiusa.”) and leads to the sign-in screen, or to the Computer screen for a remote one (SPEC-50). A challenge still running inside the breach when it ends, in any way, has failed, with its cooldown.

### What can be reached

- **News** of the network ([WEBFORM-14](legacy-features/webforms/WEBFORM-14-hacked-news.md)).
- **Nodes**: the inboxes and the Storages of the network. Each is its own node with its own level, also when both belong to one character (changed on 2026-12-26; before, they were one target).
  - Its character must be **Active** and registered for the current game day.
  - An inbox is a node while it is open, even with no messages.
  - A Storage is a node only while it is open, so its character still has the network ([WEBFORM-08](legacy-features/webforms/WEBFORM-08-personal-files.md)), and holds a folder or file that is not removed.
  - The hacker's own inbox and Storage are not listed.
- So a character that is not at the event, such as an off-world commander, cannot be breached; messages it sent can still be found in the inboxes that received them.
- A node that is not listed answers a direct request like one that does not exist.

### Opening things

- A node at level 0 opens with no challenge. A higher one needs a challenge at its level.
- An open node opens everything in it, except messages, folders and files with a higher level, which need their own challenge. Folders and files follow the gate rule of [SPEC-37](SPEC-37-datapad-hacking.md), with the Storage's level as the top.
- What is open stays open until the breach ends. It closes earlier when its level is raised or it is moved, and it cannot be reached while something above it is locked, as in SPEC-37. Lowering a level closes nothing, by the rule of SPEC-37, also when something inside becomes a gate.
- **Pictures and videos** come from a route of the breach itself, the same for a local and a remote one. It serves only media placed in something open in that breach, or in an active news story of the network. The players' own media route stays closed to a hacking session.
- Plugs work on nodes, messages, folders and files ([SPEC-27](SPEC-27-hacking-plugs.md)).
- Levels show as a padlock only, unless **Show levels to hackers** is on (SPEC-26).

### What a hacker never sees

- **No character names.** A node is shown by the address of the character's open inbox (`#<inbox name>@<network code>`) and marked **Inbox** or **Storage** (Italian: **Casella** or **Archivio**), so a breach cannot give away a double agent.
  - The Storage of a character with no open inbox there is shown by its own GUID, as `#<guid>@<network code>`. The GUID differs on every network, so it links no covers.
- No answer to a hacker holds a character's name, running number, identifier or QR identifier: not the target's, a sender's or a recipient's. The one exception is a news story, which shows its display author as every reader of that network sees it ([WEBFORM-36](legacy-features/webforms/WEBFORM-36-news-feed.md)): that name is already public there.
- A received message shows its sender by inbox address, and neither its other recipients nor their number. A sent message lists its recipients as the Sent view does, with no delivery state ([WEBFORM-33](legacy-features/webforms/WEBFORM-33-messages.md)).
- A locked message shows its sender or recipients, its time and a padlock. Its title, body and attachments are not sent before it is open.

### Stolen copies

- A hacker cannot save to a Storage during a breach. They copy to a **datapad**: **Copy to datapad** (Italian: **Copia su datapad**).
- The first time, they scan the datapad or type its access code, by the rules of [WEBFORM-17](legacy-features/webforms/WEBFORM-17-manual-datapad-reader.md). The breach remembers it, shows its name, and lets them change it.
- The datapad must be read-write, at level 0, and not full. It is checked at every copy. The breach also keeps the card or the access code the datapad was chosen with, and every copy checks that it still works, by the WEBFORM-17 rule. The refusals are `errors.datapadNoLongerWorks` (WEBFORM-17), `errors.datapadReadOnly` and `errors.datapadFull` (SPEC-66), and `errors.datapadEncrypted`: “This datapad is encrypted. Use one that is not.” (Italian “Questo datapad è cifrato. Usane uno che non lo è.”).
- A copy goes to the top folder, at level 0, with its pictures and videos and the free numbered suffix, by the copy rules of WEBFORM-08. It holds the title and the text only.
- A copy carries a client request id, so a lost answer never makes two copies.
- Later, the hacker can open the datapad on their own network and use **Save to Storage**.
- A remote hacker follows the same rule, though their own Storage is near (SPEC-50).

### This row's screen

- After a success the hacker sees the breached network's page, in its look, with **Leave**, and with places for **News**, **Nodes** and **Datapad for copies** that later rows fill. Until then the page says that nothing can be reached yet.
- This row builds the choice of the datapad, and the copy rule on the server with a test source. WEBFORM-11 and WEBFORM-12 add the buttons.
- It also builds the node rules on the server, as a query with no route or page, and the breach's media route with a test source. WEBFORM-16 adds the routes and the list of nodes; WEBFORM-11, WEBFORM-12 and WEBFORM-14 add what the media route serves.
- Until later rows bring real ones, tests use a test target for a challenge inside the breach, and a test form for unsaved text.

## Decided when it was built

- Without a chosen datapad, a copy is refused with `errors.datapadNoLongerWorks`.
- Choosing a datapad checks only its code. Whether it is read-write, not encrypted and not full is checked at each copy, because all three can change meanwhile.
- A character who loses Access Hacking during a breach keeps it until it ends: it is no sign-in rule.
- A node needs an Active character. The state of its player does not count.
- A breach that ran out of contact has ended 2 minutes after the last contact, also when the server noticed it later.
- **Show levels to hackers** also shows the level of the network, before its challenge.
- The hacker presses **Start hacking** on the network's page, and then **Start** in the challenge panel, as for a datapad. The panel stays after a success until it is closed; the breached network is already behind it.
- An ended breach shows its message with the link **Back to sign in**. The sign-in screen does not open by itself, because it would sign out a character who signed in on the device meanwhile, in another tab.
- The bar of the hacked network has no **About** link: leaving the page would close the connection after 2 minutes.
- When a hacker enters another network in a second tab of the same browser, the first tab follows there.

## Acceptance criteria

- A new and an existing network have level 1. Administrators can set 0, with the warning, and any higher number; readers only see it.
- The link is on every sign-in screen. An access card opens the hacking access of a network its character does not have, while the same card is still refused by sign-in there. A username is refused there with the sign-in text. Each has an API test.
- Every refusal of the list, in its order, has an API test, and leaves no session behind.
- Level 0 starts the breach at once and level 1 only after a won challenge; the cooldown blocks the same character on that network on every device.
- A hacking session is refused by every player page and route outside hacking.
- The breach routes serve only a session with an open breach of that network: a hacking session here, or a character session with a remote breach (SPEC-50). Every other session is refused, with API tests for a character session with no breach and a hacking session whose breach has not started.
- Each way a hacking session ends before its breach has an API test, a tab closed for more than 2 minutes included. After the end, and after a breach that ended, a challenge or a breach from that device is refused until a hacker identifies again. A page left open through a cooldown longer than 2 minutes keeps its session.
- Each way a breach ends has a test; a reload within 2 minutes goes on, one after 2 minutes does not. A challenge running when the breach ends fails and starts its cooldown.
- **Leave** asks first during a challenge and with unsaved text, and at once ends the breach otherwise, with a web client test for each.
- A second breach of the same network by the same character, on another device, ends the first, with an API test. A breach of another network does not.
- The breach's media route serves a picture of an open test source, and refuses one of a locked test source, one that is only in the library, and every one after the breach has ended, each with an API test. WEBFORM-11, WEBFORM-12 and WEBFORM-14 test it with files, messages and stories.
- The node rules above each have an integration test on the query: Active, registered today, open inbox with no messages, empty Storage, a Storage with files whose character lost the network, own nodes, both labels, and asking for an unlisted node. WEBFORM-16 adds the API tests.
- No answer to a hacker holds a character's name, running number or identifier, the display author of a news story excepted, with a test for characters whose inbox names differ from their names.
- A copy to a read-only, an encrypted and a full datapad is refused, as is one after the chosen card was deactivated or the access code used was changed, and a good one arrives in the top folder, with API tests that use the test source.
- Breach start and end are in the Hacking log.
- All labels and messages are in English and Italian.

## Verification

- xUnit and integration tests cover the level, the session, each end of a breach also after a server restart, the node rules and the copy rule.
- Management-client tests cover the level field and its warning.
- Web client tests cover the link, each way to identify, the refusals, the challenge, the breached page, **Leave**, the ended breach, and the choice of a datapad, in English and Italian. Storybook gets stories for these screens ([SPEC-52](SPEC-52-storybook.md)).
