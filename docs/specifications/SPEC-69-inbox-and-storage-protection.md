# SPEC-69: Protecting an inbox and a Storage

> **Changed by [SPEC-73](SPEC-73-encryption-effort.md) (2026-12-30):** the time for a whole inbox or Storage grows with its contents. Where the two differ, SPEC-73 holds.

## Purpose and scope

In a breached network every inbox and every Storage is a node with its own level ([SPEC-68](SPEC-68-network-breach.md)). The level is 0 until someone raises it, so a hacker walks in. This specification lets a player have their own inbox or Storage encrypted, warns them while it is not, and lets game masters set these levels, which non-playing characters need.

Requested by the user on 2026-12-26, during the backlog grooming before Phase G.

## Dependencies

- The encryption request of [WEBFORM-08](legacy-features/webforms/WEBFORM-08-personal-files.md) and [WEBFORM-22](legacy-features/webforms/WEBFORM-22-computer-console.md), with the level choice of [CROSSCUT-04](CROSSCUT-04-hacking-simulation-rules-update.md).
- Inboxes ([SPEC-48](SPEC-48-character-networks-inboxes.md)), the mailbox ([WEBFORM-33](legacy-features/webforms/WEBFORM-33-messages.md)), and the Management Personal files screen ([SPEC-39](SPEC-39-management-personal-files.md)).

## Product model

Approved with the user on 2026-12-26.

### Levels

- An inbox and a Storage each have a **protection level**, a whole number of 0 or more, 0 at first. They are independent, also when they belong to the same character on the same network.
- A level changes only when a character with Access Cybersecurity gives one through **Encrypt**, or when a game master sets one, in the Management application or by playing an NPC.
- Closing and reopening an inbox, or losing and regaining a network, keeps the level.

### For the player

- The **Messages** and **Storage** pages show the state beside the title:
  - at level 0, a mark **Not protected** (Italian: **Non protetto**), with the explanation “A hacker who enters this network can open this freely.” (Italian “Un hacker che entra in questa rete può aprire tutto questo liberamente.”). Single files, folders and messages with their own level still stay locked;
  - at 1 or more, a padlock with the level.
- **Encrypt** beside it opens the encryption request of WEBFORM-08, with two new kinds, **inbox** (Italian: **casella**) and **Storage** (Italian: **archivio**). A helper approves it on their own Computer screen, or the owner uses **Approve it myself**.
- The owner confirms the new level, as for a personal file. Lowering is announced and must be confirmed, and players never bring a level back to 0.
- The request is bound to that inbox or Storage, and all other rules of the request stay: its code, its time, one use, retries and errors.
- The mark and the level change without reloading when a game master sets the level.

### Comparisons with the level of the Storage

- Until now, the Encrypt pop-over and the warning about a move counted the top of a Storage as 0. Both now use the Storage's level.
- So a move from an encrypted folder to the top of a Storage with the same or a higher level warns about nothing, and a level at or below the Storage's has no effect and says so.
- **Save to Storage** warned about every source above level 0, because the copy starts at level 0. Now it warns only when the source's effective level is higher than the level of the Storage it goes to, and shows both levels. This holds for messages, attachments and datapad files. The effective level of a message and its attachments is the higher of the message's own level and the level of the inbox it is read in; that of a datapad file is the highest level on its path, the datapad included. For a datapad file the warning says only that the copy will be less protected, and holds the numbers only when **Show levels to hackers** is on ([SPEC-26](SPEC-26-hacking-game-settings.md)).
- The warning about an attachment above the message's level still leaves the Storage's level out, as WEBFORM-33 says on purpose.

### For game masters

- Administrators set the level of an inbox where they edit the character's inboxes (SPEC-48), and the level of a Storage on the Personal files screen (SPEC-39). They can set any level, 0 included, up or down.
- Setting the level of a Storage nobody has used yet creates it, with its GUID, by the first-use rule of WEBFORM-08.
- The folders and files inside a Storage stay read-only there.
- Readers see both levels.

## Decided when it was built

- On both pages the state and **Encrypt** are the first row under the title, so that they fit on a phone.
- The Hacking log has one kind of entry, **Level given** (Italian: **Livello assegnato**), for a helper and for a game master. It names the inbox as `#name@code (character)` and the Storage as `#<guid>@code (character)`, and no device.
- A game master's change of a Storage's level is checked only against other changes of that level. A player who edits a file meanwhile does not make it out of date.
- The level of an inbox is saved with the character. When a player encrypts the inbox while a game master has the character's dialog open, saving the dialog says that the character changed, and loads it again with the new level. The same happens to the networks and inboxes when the character changed before **Talents and skills** was saved from the dialog.
- Readers cannot open the character dialog, so they see the level of each inbox under the character's name in the character list.
- The server decides whether a copy would be less protected, at the moment it is saved. It refuses such a copy and saves nothing, until the request says that the player accepts it. So a level that changed while the web client did not notice can never skip the warning. After a refusal the client reads the message or file again for the levels to show, and asks.

## Acceptance criteria

- An inbox and a Storage of one character take different levels, and encrypting one leaves the other as it was.
- **Not protected** shows at level 0 only, on both pages, to the owner only.
- A helper approves a request for an inbox and for a Storage; the helper sees the kind and the inbox name, never a character name (WEBFORM-22).
- The pop-over for a level 2 file in a level 3 Storage says that level 2 has no effect. Moving a file out of a level 2 folder to the top of a level 3 Storage asks nothing. Saving a level 3 message from a level 0 inbox to a level 5 Storage warns about nothing, and to a level 2 Storage it warns from 3 to 2. Saving a level 0 message from a level 5 inbox to a level 0 Storage warns from 5 to 0. Each has a test.
- Saving a hacked level 5 datapad file to a level 0 Storage warns with no number in the text or in any answer while **Show levels to hackers** is off, and with both numbers while it is on, each with an API test.
- An administrator sets, raises, lowers and clears both levels for a PC and an NPC; a reader cannot.
- Levels survive a closed inbox and a lost network, each with a test.
- A level set by a player or a game master while the other changes it follows the usual rule for changes at the same moment: nothing is overwritten unseen.
- Every change is in the event history and in the Hacking log, with who made it, the old and the new level.
- All labels and messages are in English and Italian.

## Verification

- Domain, integration and API tests cover the rules above and the two new kinds of request.
- Management-client tests cover both level fields and read-only mode.
- Web client tests cover the marks, **Encrypt** on both pages, the comparisons and the live change. Storybook gets stories for both states of both pages ([SPEC-52](SPEC-52-storybook.md)).
