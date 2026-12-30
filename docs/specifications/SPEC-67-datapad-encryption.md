# SPEC-67: Encrypting datapads

> **Changed by [SPEC-73](SPEC-73-encryption-effort.md) (2026-12-30):** the time grows with what is encrypted, and the server checks that it has passed. Where the two differ, SPEC-73 holds.

## Purpose and scope

A character with cybersecurity skills can encrypt a datapad, or a folder or file on it, from the **Computer** screen ([WEBFORM-22](legacy-features/webforms/WEBFORM-22-computer-console.md)). Until now only game masters set these levels ([MANAGER-08](legacy-features/manager-tabs/MANAGER-08-datapads-files.md)).

Unlike personal files and messages, there is no request code from another player: whoever holds the datapad scans it or types its code.

Requested by the user on 2026-12-26, during the backlog grooming before Phase G.

## Dependencies

- The gates and openings of [SPEC-37](SPEC-37-datapad-hacking.md), and its tree on the Computer screen.
- The read-write setting of [SPEC-66](SPEC-66-datapads-as-drives.md).
- The encryption minigame and level choice of [CROSSCUT-04](CROSSCUT-04-hacking-simulation-rules-update.md).

## Product model

Approved with the user on 2026-12-26.

### On the Computer screen

- A character with **Access Cybersecurity** gets the section **Encrypt a datapad** (Italian: **Cifra un datapad**).
- They scan or type the datapad, as in **Hack a datapad**, and go through its folders and files. Only names and padlocks are shown, never the text of a file; the **Datapads** screen is there for reading.
- They can encrypt the datapad itself, a folder, or a file, when it is open for them. Something locked must be hacked first, on the same screen, by the same character, who therefore also needs Access Hacking. A hack by someone else does not open it for them (SPEC-37).
- A read-only datapad shows its mark and offers no **Encrypt**.

### The level

- The character chooses the level, from 1 to their own encryption level, but always **higher than the item's effective level now**: the highest level on its path, the datapad included. The screen offers only those levels.
- When none is left, it says “You can't protect this any better.” (Italian “Non puoi proteggerlo meglio di così.”).
- Players can only raise a level. Otherwise a weak helper could turn a level 5 into a level 1 and skip the hack. Only game masters lower one, in the Management application.
- Encrypting the datapad sets its hacking difficulty. Encrypting a folder covers everything inside it, by the gate rule.

### The game and saving

- The answer that lists the levels offered for the chosen item also carries the keystroke cap and the seconds per level. The client keeps them for that game, so a change to the settings applies to the next one.
- The character plays the show-only minigame. When the server accepts the result, the new level is saved at once and the screen shows **ENCRYPTED**. There is no owner to confirm.
- The saving carries a client request id, by the WEBFORM-22 rules, with **Try again** after a lost answer.
- The server checks again when it saves: the flag, the character's own level, that the item is still open for them, that the datapad is read-write, and that the level is still higher than the effective one. When the item was changed or removed meanwhile, nothing is saved, the server answers `errors.changedOnAnotherDevice`, and the screen says “This was changed meanwhile. Close this and choose it again.” (Italian “Nel frattempo è stato modificato. Chiudi e sceglilo di nuovo.”).

### Who can read it afterwards

- Only the character who encrypted it. Everyone else must hack it, friends included, and everyone who had it open loses it at once. Copies they saved stay theirs.
- That character keeps this access with no time limit, on every device, after scanning or typing the datapad as always. It covers the item and everything inside it that was open for them when they encrypted.
- What was locked for them inside it stays locked for them, also when the new level is as high or higher and it is no longer a gate for others. They open it by a challenge at its own level, which SPEC-37 allows for them though the item is no gate. A success opens it and what is inside it by the gate rule, worked out as if the new level above were not there. So encrypting never takes the place of a hack.
- What arrives inside it later, because a game master adds, moves in or restores it, follows the gate rule: it opens with its parent for that character too, unless it is a gate, which needs its own challenge.
- The access needs the way to the item to be open. While the datapad or a folder above it is locked for that character, for example because another character encrypted it or a hack of it ended with the game day, the access waits. Once that lock is opened, the item needs no hack of its own.
- The access ends when someone else raises the item's level or encrypts it again, or when a game master moves it, as for a hacked item (SPEC-37). A game master who lowers the level does not end it. A deleted item that is restored to its own folder gives the access back; one restored to the top, because its folder is gone, counts as moved (SPEC-66).
- The same holds for each thing inside the item. When someone else raises its level or encrypts it, or a game master moves it, also within the same datapad, the lasting access to that thing ends, and it follows the gate rule from then on.
- One datapad can have many printed cards. Encrypting it locks all of them.
- An encrypted datapad no longer takes stolen copies, because only one at level 0 does ([SPEC-68](SPEC-68-network-breach.md)). A datapad with only some encrypted folders or files still does.

## Decided when it was built

- **Encrypt a datapad** and **Hack a datapad** each open their own datapad. When both have the same one open, a hack or an encryption in one section shows in the other at once.
- Pressing a file's row, or the button beside a folder, chooses it. A button under the tree chooses the datapad itself.
- The highest level the character can give is chosen at first, as for a request. When no level is left, the screen says so.
- The section never shows levels, also while **Show levels to hackers** is on. The offered levels hint at them only for an open item ([SPEC-26](SPEC-26-hacking-game-settings.md)).
- An item that is locked or unknown when the encryption is saved is refused with `errors.changedOnAnotherDevice`, so that the answer does not tell what is behind a lock. Asking for its levels answers `errors.notFound`.
- Encrypting a file does not make it decode on the **Datapads** screen; only a hack does. Saving a copy of it to a Storage with a lower level warns that the copy is less protected ([SPEC-69](SPEC-69-inbox-and-storage-protection.md)).
- A locked item inside the encrypted one stays locked for the character also when a game master raises it, or moves it within the encrypted item. The same holds when a game master raises the folder it is in, or moves it into a folder that is open for the character only because of the level they gave, and also after a hack of the datapad ends. When it is deleted and restored, it follows the gate rule.
- The Hacking log shows the item's own old and new level, not the effective one.

## Acceptance criteria

- Only a character with Access Cybersecurity sees the section, and the server checks it on every request.
- A character encrypts an open datapad, folder and file, each with a test. A locked item, a read-only datapad, and a level equal to or below the effective one are refused, also when the client asks for them directly.
- After a colleague hacks a locked datapad, a character with only Access Cybersecurity still finds it locked and cannot encrypt it, with an API test.
- In a datapad encrypted at level 4, a game master raises a level 0 file to 6: the encrypting character then needs a challenge at 6 for it. One moved to another folder that is open for them opens with that folder; one moved into a folder that is a gate locked for them does not. Each has a test.
- A level above the character's own is refused.
- The answer with the levels carries the cap and the seconds per level in force, with an API test after a change of the settings. A game already running keeps its own.
- A character who encrypts a level 0 datapad at level 4 still finds its level 3 folder locked, and opens it only by a challenge at level 3, which is not refused. A level 2 file in that folder opens with it. Another character who hacks the datapad at level 4 finds that folder open. Each has a test.
- An encrypted file that is deleted and restored is read again by the character who encrypted it when it is back in its folder, and not when it went to the top. Each has a test.
- A character who hacks a file and then encrypts it still reads it, also on the next game day, with a test.
- After it is saved, the encrypting character still reads the item on a second device and on the next game day, and a character who had it open before does not.
- When another character then encrypts the datapad or a folder above the item, the first one cannot reach the item until that lock is opened, and then reads it without a hack of its own. When a game master moves the item or raises its level, the access ends; when one lowers its level, the character still reads it. Each has a test.
- In a datapad encrypted at level 4, the encrypting character reads a level 0 file added or restored afterwards, and needs a challenge for a level 5 one. Each has a test.
- Two characters who encrypt the same item at the same moment: the first saved wins, and the second is refused with `errors.changedOnAnotherDevice`, also when its level is higher, because the item is no longer open for that character.
- No answer of this section holds the text of a file.
- Management shows the new level as any other, and administrators can still change it.
- Each encryption is in the Hacking log, with the character, the item, the old and the new level, and the time.
- All labels and messages are in English and Italian.

## Verification

- Domain and integration tests cover the level rule on nested folders, the access of the encrypting character, how it ends, and concurrent changes.
- API tests cover each refusal and a repeated saving.
- Web client tests cover the section, the level choice, the game, **Try again**, and a character with both hacking and cybersecurity. Storybook gets stories for the section ([SPEC-52](SPEC-52-storybook.md)).
