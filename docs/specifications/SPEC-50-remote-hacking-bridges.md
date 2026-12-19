# SPEC-50: Remote hacking through bridges

## Purpose and scope

Normally a hacker who breaches a network reaches the inboxes in that network. This specification adds **remote hacking**: a very skilled hacker can use the breached network as a **bridge** to a second network, as if routing the attack through a terminal that is registered for both. Every challenge made through a bridge is harder.

The mechanic is optional for a LARP: it needs a skill with the new **Gives Remote Hacking** game flag, and organizers who give no character that flag never see it.

It also sets the breach rules that the account, inbox, and outbox breach features follow, now that messages live in inboxes ([SPEC-48](SPEC-48-character-networks-inboxes.md), [SPEC-49](SPEC-49-messages-between-inboxes.md)).

Requested by the user on 2026-12-06, during the backlog grooming after Phase D.

## Dependencies

- Game flags of [MANAGER-02](legacy-features/manager-tabs/MANAGER-02-skills.md), hacking rules and settings of [SPEC-26](SPEC-26-hacking-game-settings.md), and challenges of [CROSSCUT-03](CROSSCUT-03-server-authoritative-hacking-challenges.md).
- Device registration of [SPEC-41](SPEC-41-device-registration.md), inboxes of [SPEC-48](SPEC-48-character-networks-inboxes.md), messages of [SPEC-49](SPEC-49-messages-between-inboxes.md), and game days of [SPEC-43](SPEC-43-network-sign-in.md).
- The breach features [WEBFORM-16](legacy-features/webforms/WEBFORM-16-network-account-list.md), [WEBFORM-13](legacy-features/webforms/WEBFORM-13-hack-network-account.md), [WEBFORM-09](legacy-features/webforms/WEBFORM-09-hacked-account-menu.md), [WEBFORM-11](legacy-features/webforms/WEBFORM-11-hacked-files.md), [WEBFORM-12](legacy-features/webforms/WEBFORM-12-hacked-inbox.md), [WEBFORM-14](legacy-features/webforms/WEBFORM-14-hacked-news.md), and [WEBFORM-15](legacy-features/webforms/WEBFORM-15-hacked-outbox.md).

## Observed legacy behavior

The legacy breach listed the living characters whose faction matched the breached network: a breach of the default network listed only characters with no faction. Player characters were listed only when registered for an event day in the last year; non-player characters always. There was no remote hacking.

## Product model

Approved with the user on 2026-12-06.

### Breach targets (all breaches)

> **Changed by [WEBFORM-08 Personal files](legacy-features/webforms/WEBFORM-08-personal-files.md) on 2026-12-18:** Storage and inbox are independent, so a personal-file breach ([WEBFORM-11](legacy-features/webforms/WEBFORM-11-hacked-files.md)) targets a character's Storage on a network (a character and a network), not only an inbox. Decided with the user on 2026-12-18: a character's inbox and Storage on a network are one target in the target list, its character must be Active and registered for the current game day, and its top follows the same protection rule as an inbox.

- A breach reaches an **account**: what one character has on one network, its Storage and, when it has one, its open inbox.
  - They are one target, never two.
  - The breachable accounts of a network are those whose character is **Active** and is registered for the current game day ([SPEC-43](SPEC-43-network-sign-in.md)).
- An account with no open inbox is breachable only while its Storage holds at least one folder or file that is not removed (approved by the user on 2026-12-19).
  - An empty one is never listed and cannot be chosen by its GUID: the server answers as for a GUID that does not exist.
  - An account with an open inbox is always listed, even with no messages and no files.
- The target list never shows a character's name, and the player API never sends it to the hacker: a target is shown by the address of its open inbox (`#<inbox name>@<network code>`), so a breach cannot give away a double agent.
  - A target with no open inbox there is shown by its Storage's own identifier, a GUID, as `#<guid>@<network code>`, for example `#3f2b8c1e-7a4d-4e19-9c55-0d6a1b7e2f84@core-planets` (decided with the user on 2026-12-18).
  - The GUID is random and different on every network ([WEBFORM-08](legacy-features/webforms/WEBFORM-08-personal-files.md)), so it cannot link a double agent's covers.
  - At 36 characters it is never a valid inbox name, so the two kinds of label cannot clash.
- One successful breach opens the account at its protection level. The hacker can then try both its messages and its personal files.
  - The gates of [SPEC-37](SPEC-37-datapad-hacking.md) stay: a message, folder or file with a higher level than the account needs its own challenge at its own level (decided with the user on 2026-12-18).
- So a character that is not at the event, such as an off-world high command NPC, cannot be breached; the messages it sent can still be found in the inboxes that received them.
- A breached account's incoming messages ([WEBFORM-12](legacy-features/webforms/WEBFORM-12-hacked-inbox.md)) are those delivered to that inbox; its outgoing messages ([WEBFORM-15](legacy-features/webforms/WEBFORM-15-hacked-outbox.md)) are those sent from it.

### Remote hacking flag

- [MANAGER-02](legacy-features/manager-tabs/MANAGER-02-skills.md) gains the game flag **Gives Remote Hacking** (Italian **Consente hacking remoto**), in the Simulated hacking area. Like the other flags, it counts only when the character also owns a skill with Access Hacking.

### Bridges

- A network A is a **bridge** to another enabled network B when at least one registered device ([SPEC-41](SPEC-41-device-registration.md)) is registered for both A and B. Organizers create and remove bridges through device registrations.
- After breaching network A, a hacker with the flag chooses a target network: A itself, or one of the networks A bridges to. A hacker without the flag goes straight to A, as before.
- Through a bridge to B, the hacker reaches the breachable accounts of B (Active characters registered for the current game day, by the rule above), and everything a breach of B would reach: messages, personal files, and news.
- The bridge is checked again whenever a challenge starts. If it no longer exists, the challenge is refused with a stable, localized error.

### Harder through a bridge

- [SPEC-26](SPEC-26-hacking-game-settings.md) gains the setting **Remote difficulty bonus** (`remoteDifficultyBonus`): a whole number from 0 to 10, added to the difficulty of every challenge made through a bridge (accounts, messages, files, news). Through the SPEC-26 formulas it raises both the required hits and the cooldown after a failure.
- The setting is copied into the challenge's initiation event with the other settings, as SPEC-26 requires.
- **The default is provisional.** It starts at 2 and is set by playtesting before this row is marked done: remote hacking must be clearly harder than local hacking, but not impossible for a character with a high hacking level. The playtest result and the chosen default are recorded in this specification and in [hacking-system-comparison.md](../references/hacking-system-comparison.md).

## Acceptance criteria

- Breachable accounts are those of Active characters with that network registered for the current game day, in local and remote breaches alike. A character with an open inbox and a Storage is one target, shown by its inbox address; one with no open inbox is shown as `#<guid>@<network code>`, and the GUIDs of one character's Storages on two networks differ. An account with an empty Storage and no open inbox is not listed, and choosing it by its GUID answers as an unknown one; it appears once its Storage holds a folder or a file. An account with an open inbox and nothing in it is listed. Each has an API test.
- No answer to a hacker holds the character's running number, identifier or QR identifier.
- One breach of an account gives access to both its messages and its personal files, except each message, folder or file with a higher level, which needs its own challenge.
- No target list, breached-account screen or API answer to a hacker holds the target character's name, with an API test for a character whose inbox name differs from it and for one with a Storage and no inbox.
- A breach shows no more about other people than the owner of the account sees in the mailbox ([WEBFORM-33](legacy-features/webforms/WEBFORM-33-messages.md)).
  - A breached incoming message shows its sender only by inbox address, and neither its other recipients nor their number.
  - A breached outgoing message lists its recipients as the Sent view does, with no delivery state.
  - No list, message, copy or API answer holds the character's name of a sender or a recipient, with API tests for both where the inbox names differ from the characters' names, and for a message with two recipients.
- In a breached account, a message that still needs its own challenge shows its sender or recipients, its time and its lock with the level, because encryption covers only the title, the body and the attachments (WEBFORM-33).
  - Those three are not sent until the challenge succeeds: the list shows no title, with an API test for the inbox and one for the outbox.
- Breached incoming and outgoing messages are those of the breached inbox only.
- Only hackers whose skills give both Access Hacking and Gives Remote Hacking are offered bridged networks, and only networks that a registered device shares with the breached network.
- Every challenge through a bridge adds the remote difficulty bonus, copied into its initiation event; a bridge that disappears refuses new challenges.
- Administrators can set the remote difficulty bonus in the Hacking section of the Game settings screen ([SPEC-55](SPEC-55-game-settings.md)), with the SPEC-26 rules for validation, history, and preview.
- The playtested default is recorded before the row is marked done.
- All labels and errors are in English and Italian.

## Verification

- xUnit tests cover the breachable-account rule (one target for inbox and Storage, a character with a Storage and no inbox, both labels, higher-level gates after the breach, Active, game day), locally and through a bridge, the flag with and without Access Hacking, bridge detection from device registrations, the target network choice, the difficulty bonus in required hits and cooldown, and the bridge check at challenge start.
- API tests verify that bridged networks are offered only to flagged hackers, that a client cannot pick a network without a bridge or lower the bonus, and that the bonus is copied into the initiation event.
- Management-client tests cover the new flag in the skill dialog and the new setting in the Hacking section of the Game settings screen.
- A recorded playtest sets the default bonus.

## Open decisions

- **An account at level 0.** An account's protection is 0 unless raised through Cybersecurity ([WEBFORM-11](legacy-features/webforms/WEBFORM-11-hacked-files.md)), but a [SPEC-26](SPEC-26-hacking-game-settings.md) challenge needs a difficulty of at least 1. Either such an account opens without a challenge once the network is breached, as an unprotected datapad does (SPEC-37), or the lowest account difficulty is 1. Decided in the Phase G grooming, before row 87.
- **Where a network breach starts.** On the Computer screen ([WEBFORM-22](legacy-features/webforms/WEBFORM-22-computer-console.md)), on the sign-in screen (SPEC-43), or on both; and which networks the Computer screen can attack: only the signed-in one, or any network the device is registered for. Opening a sign-in screen ends the character session, so a breach started there needs another way to know the hacker. Also which roadmap row builds the network breach itself, with its criteria for success, failure, cooldown and expiry: row 87 builds only the account list and row 88 only the account challenge, so no row has it yet. Decided before row 87.
- **A network's own protection.** No specification gives a network a hacking difficulty of its own yet; [SPEC-43](SPEC-43-network-sign-in.md) only keeps a place on the sign-in screen for breaching the network. The network breach that comes before choosing a target (local or bridged) needs one, decided before the Phase G breach rows start.

## Not yet approved by the user

Chosen during the review of the Phase F grooming (PR #103), after the user last approved the review changes. Each point names a rule stated above.

- An empty account chosen by its GUID answers as an unknown one, and an account with an open inbox is always listed, even when empty.
- A hacker never receives a target's running number, identifier or QR identifier.
- A breached incoming message shows neither its other recipients nor their number, and a breached outgoing message shows no delivery state.
