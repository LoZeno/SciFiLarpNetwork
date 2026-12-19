# SPEC-48: Character networks, inboxes, and PC/NPC

## Purpose and scope

Messages, contacts, and simulated hacking become network-based: a character receives messages in an **inbox** that lives in one network, and a breach of a network reaches the inboxes in it. This specification changes the character model of [MANAGER-01](legacy-features/manager-tabs/MANAGER-01-players-characters.md) to give characters several networks, inboxes with their own names, and a **PC/NPC** choice. Messages between inboxes are [SPEC-49](SPEC-49-messages-between-inboxes.md).

It covers the backend and the Management application. Player-facing use of inboxes comes with the web client rows that use them.

Requested by the user on 2026-12-06, during the backlog grooming after Phase D.

## Dependencies

- Characters and players of [MANAGER-01](legacy-features/manager-tabs/MANAGER-01-players-characters.md), and networks and the default network of [MANAGER-11](legacy-features/manager-tabs/MANAGER-11-networks.md).
- Development databases may be recreated for this change ([SPEC-08](SPEC-08-event-sourced-domain.md), pre-release rule).

## Product model

Approved with the user on 2026-12-06.

### PC and NPC

- A character is a **PC** (playing character; Italian **PG**, personaggio giocante) or an **NPC** (non-playing character; Italian **PNG**, personaggio non giocante). The character dialog shows it as **PC or NPC** (Italian **PG o PNG**). It is separate from the free-text Type field and from the player's type.
- A new character is a PC when its player's type is Player, and an NPC for every other type: Non-player, Game master, and Senior (changed on 2026-12-17; before, only Non-player gave an NPC). Administrators can change it.

### Networks of a character

- A PC always has the default network, as before. It is not stored on the character, so moving the default (MANAGER-11) applies to every PC.
- An NPC has the default network unless an administrator removes it, for NPCs that must not reach the galaxy-wide network. The removal is stored on the character, so it also applies after the default moves.
- A character may have any number of non-default networks, each an enabled network that is not the current default. A network that later becomes the default or is disabled stays on the character, marked as such, as before.
- Adding a second non-default network shows a clear warning in the dialog: "Use more than one group network only if your setting really plays on it." (Italian: "Usa più di una rete di gruppo solo se la tua ambientazione ci gioca davvero.") Saving is still allowed.
- A character may end up with no network (an NPC without the default and without other networks). It then has no inbox and cannot sign in.

### Inboxes

- Beside each of the character's networks the dialog shows an **Inbox** checkbox (Italian **Casella**). When ticked, the character has an inbox in that network.
- Defaults when a network is added to the dialog:
  - the default network's inbox is unticked, unless the default network is the character's only network, in which case it is ticked;
  - the first non-default network's inbox is ticked;
  - every later network's inbox is unticked;
  - adding the first non-default network unticks the default network's inbox when that inbox is not saved yet and the administrator has not changed its checkbox (decided 2026-12-07). A saved inbox never changes by itself.
- Ticking a second inbox shows the same kind of warning: "Use more than one inbox only if your setting really plays on it." (Italian: "Usa più di una casella solo se la tua ambientazione ci gioca davvero.") Saving is still allowed.
- An inbox is open only while the character has its network. Unticking an inbox, or removing its network, closes it: it receives nothing more, and its messages are kept. Ticking it again reopens the same inbox with its messages.
- An inbox belongs to its real network. **Make default** (MANAGER-11) never closes an inbox: in the same command, every character with an open inbox in the old default network keeps that network as one of its non-default networks, so its inbox, address, and messages stay as they are. Game masters can move such characters by hand afterwards. The **Make default** confirmation says how many characters keep the old default network this way. Since [WEBFORM-08](legacy-features/webforms/WEBFORM-08-personal-files.md) (2026-12-18, built with row 66), a character whose Storage in the old default network holds at least one folder or file that is not removed keeps that network too, and is counted, but only when the character still has that network when the command runs: files in a closed Storage never bring back a removed network.
- Default-network inboxes are normal inboxes, for example for unaffiliated characters and NPCs, as in the legacy application where they lived on the default network.

### Inbox names

- Every inbox has an **inbox name**, so a double agent can use a different name in each network.
- Inbox names are 3–32 characters of lower-case letters `a`–`z`, digits, `-`, `.`, and `_`, with no spaces. Input is trimmed and lower-cased. They are unique within a network; the same name can exist in different networks.
- A new character's first inbox name is suggested from the character name (`Vex Tarn` → `vex-tarn`, letters with accents reduced to plain letters, other characters dropped). A later inbox starts with the character's first inbox name. Administrators can change every suggestion before saving.
- Administrators can rename an inbox at any time, for example when a player dislikes the name or it is offensive. A closed inbox keeps its name reserved.
- Players see addresses as `#<inbox name>@<network code>`; the Management application shows an inbox as `<running number> - <character name> [<address>]`, for example `12 - Vex Tarn [#vex-tarn@core-planets]` (changed by SPEC-49 on 2026-12-08). Messages, and contacts added from a received message, store the inbox itself, never the name, so a rename changes the sender shown on a received message, those contacts, and every place in the Management application. A player's Sent view always shows each address as it was when the message was sent ([WEBFORM-33](legacy-features/webforms/WEBFORM-33-messages.md), 2026-12-18). A contact added by hand stores only the address as typed and never follows a rename, because that would reveal that the address exists ([SPEC-49](SPEC-49-messages-between-inboxes.md), [WEBFORM-34](legacy-features/webforms/WEBFORM-34-contacts.md), 2026-12-18). **Add to contacts** on a message from that address can link such a contact to the sender's inbox; from then on it follows renames (2026-12-19).

### Management dialog

Decided with the user on 2026-12-07.

- **PC or NPC** is a drop-down under the Type row.
- The networks section lists one row per network: its name (marked default or disabled), the Inbox checkbox, the inbox name, and **Remove**. The default network's row offers Remove for NPCs only. An **Add network** list and button add a network; an NPC can add the default network back from it.
- The warnings show under the network list and do not block saving.
- The inbox name can be edited while its Inbox checkbox is ticked or the inbox already exists.
- A suggested inbox name follows the character name until the administrator types in it. A suggestion that breaks the format is left for the administrator to fix.
- The character list has no PC/NPC column.

### Storage

- Each inbox is its own event stream, with at most one inbox per character and network. A database unique index on the network and the normalized name enforces uniqueness. Saving a character writes its inbox changes in the same commit.
- An inbox change also records an event on the character stream, so the character version moves and a stale dialog that changes inboxes is rejected.
- Opening an inbox in the current default network when the character does not store that network also records an event on the default-network stream, so it conflicts with a concurrent Make default instead of leaving an inbox in a network the character lost.

### Sign-in rule

- The [SPEC-43](SPEC-43-network-sign-in.md) rule becomes: the default network accepts every allowed character that has it; any other network accepts only allowed characters that have that network. Inboxes do not affect sign-in.

## Acceptance criteria

- Administrators can set PC or NPC, give a character several non-default networks, remove the default network from an NPC only, tick inboxes, and name and rename them, with the defaults and warnings above in English and Italian.
- Readers see every value and change nothing.
- Validation enforces the network rules, the inbox name format, and uniqueness within a network.
- Closing and reopening an inbox keeps its messages; a closed inbox keeps its name.
- Make default never closes an inbox: characters with an open inbox in the old default keep that network, and the confirmation reports how many.
- Every change is an authorized, validated, auditable event-sourced command with optimistic concurrency.

## Verification

- xUnit tests cover PC/NPC defaults, the default network for PCs and NPCs after it moves, characters keeping the old default network and its inbox after Make default, several networks, inbox defaults, open and closed inboxes, name suggestion, format, uniqueness per network, renaming, and concurrency conflicts.
- API tests verify discovery, the new fields and actions for readers and administrators, and validation errors.
- Management-client tests cover the dialog with the PC/NPC choice, the network list, the Inbox checkboxes and their defaults, both warnings, inbox names, renaming, the Make default confirmation count of characters keeping the old default, and English and Italian labels.
- The wiki explains that several group networks or several inboxes are meant only for settings that play on them.

## Not yet approved by the user

Chosen during the review of the Phase F grooming (PR #103), after the user last approved the review changes. Each point names a rule stated above.

- Files in a closed Storage never bring back a network that was removed (**Make default**).
- A player's Sent view never follows a rename.
