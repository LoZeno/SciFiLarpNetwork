# Web feature: Nodes of a breached network

> **Merged on 2026-12-26 (Phase G grooming, approved by the user).** This page now covers the list of nodes, breaking into one, and moving around in it. [WEBFORM-13](WEBFORM-13-hack-network-account.md) and [WEBFORM-09](WEBFORM-09-hacked-account-menu.md) are merged into it, because the three were steps of one flow. An inbox and a Storage are separate nodes, each with its own level.

**Legacy routes:** `Hacking\NewHackedNetwork.aspx`, `Hacking\HackedNetwork.aspx`, `Hacking\HackedAccount.aspx`.

## Observed behavior

- Two pages listed the living characters of the breached network, with paging or by typing a character number, and started a challenge at the target's protection level. Failures were recorded and returned to the list.
- After a success, a menu showed the target's owner and offered news, incoming and outgoing messages, contacts and files. Each category had its own difficulty, and some took an override code. Contacts did nothing.

## Dependencies

- The breach, its node rules, its labels and what a hacker never sees: [SPEC-68](../../SPEC-68-network-breach.md).
- The levels of inboxes and Storages: [SPEC-69](../../SPEC-69-inbox-and-storage-protection.md).
- The challenge and its screen: [CROSSCUT-03](../../CROSSCUT-03-server-authoritative-hacking-challenges.md), [SPEC-64](../../SPEC-64-hacking-challenge-screen.md).

## Decisions

Approved with the user on 2026-12-26.

### The list

- The breached network's page shows **Nodes** (Italian: **Nodi**): each breachable inbox and Storage by the rules of SPEC-68, with its address, its kind (**Inbox** or **Storage**), and a padlock when its level is 1 or more.
- An inbox and a Storage with the same address stand next to each other, the inbox first.
- The list is sorted by address, 20 per page, with a search on the address.
- A node opened in this breach is marked **Open** (Italian: **Aperto**).
- The list is read again when the hacker comes back to it, so a new inbox, or a level raised meanwhile, shows.

### Breaking in

- Pressing a node at level 0 opens it at once.
- Pressing a node with a padlock starts the challenge at its level. A plug can be used. The node is its own cooldown target.
- After a failure the hacker is back at the list. The node shows the time until the next try.
- There is no challenge for a category: the open node opens everything in it but the locked messages, folders and files.

### Inside a node

- An open inbox offers **Inbox** and **Sent** (Italian: **In arrivo** and **Inviati**), built by [WEBFORM-12](WEBFORM-12-hacked-inbox.md). An open Storage shows its files, built by [WEBFORM-11](WEBFORM-11-hacked-files.md). Until those rows, this row shows the open node with the text “Nothing to show yet.” in its place.
- The title shows the node's address and kind. **Back to nodes** (Italian: **Torna ai nodi**) and **Leave** are always there.
- Contacts are not offered: they are out of scope ([WEBFORM-10](WEBFORM-10-hacked-contacts.md)).

### Recorded

- Opening a node, by a challenge or at level 0, is recorded with the hacker, the node and the time, for the Hacking log and for tracking ([SPEC-70](../../SPEC-70-breach-alerts-and-tracking.md)).

## Decided when it was built

- The hacker sees that they won in the challenge's panel, and the open node when they close it.
- A Storage whose character has no open inbox shows its own identifier in the address, and is found by it too.
- A node closes again when its level is raised, also one that was opened at level 0. A lowered level closes nothing.
- The answer about an open node, like the list, never says whose it is. The Hacking log does.
- Opening a node a second time in a breach is not recorded again.
- The page of the list, the search and the open node are in the page's address, so a browser reload keeps them. A new breach starts at the list.

## Acceptance criteria

- The list holds exactly the nodes SPEC-68 allows, page by page and by search, for this network only, with an API test for each node rule of SPEC-68.
- Changing the identifier in a request never reaches a node of another network, a node not listed, or a locked one.
- The level comes from the server. Without **Show levels to hackers**, no answer holds a number, only whether there is a padlock; with it on, the list shows the number. Each has an API test.
- A level 0 inbox opens at once, and a level 2 Storage of the same character still needs its challenge.
- A Storage emptied, an inbox closed, a network taken from the character, or a character retired after the list was shown is refused with the text for a node that does not exist.
- An opened node stays open for the rest of the breach and is closed in the next one. It closes when its level is raised.
- A failure returns to the list with the cooldown, and other nodes can still be tried.
- An ended breach leads to the SPEC-68 text from every page.
- Openings are in the Hacking log.
- All labels and messages are in English and Italian.

## Verification

- Integration and API tests cover the rules above.
- Web client tests cover the list, paging, search, both ways to open, the cooldown, the way back, and English and Italian. Storybook gets stories for the list and an open node ([SPEC-52](../../SPEC-52-storybook.md)).
