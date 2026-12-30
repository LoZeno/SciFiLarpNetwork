# SPEC-37: Hacking datapads and datapad files

> **Changed on 2026-12-26 (Phase G grooming, approved by the user):** datapads are hacked on the **Computer** screen, not in the datapad reader. The reader then shows what the character has opened. The former open decisions are settled.

## Purpose and scope

[MANAGER-08](legacy-features/manager-tabs/MANAGER-08-datapads-files.md) stores a **hacking difficulty** on each datapad and an **encryption level** on each datapad folder and file. This specification makes them game rules: a character with **Access Hacking** plays the hacking minigame on the **Computer** screen ([WEBFORM-22](legacy-features/webforms/WEBFORM-22-computer-console.md)) to open a protected datapad, folder or file, and then reads it on the **Datapads** screen ([WEBFORM-17](legacy-features/webforms/WEBFORM-17-manual-datapad-reader.md), [WEBFORM-18](legacy-features/webforms/WEBFORM-18-qr-datapad-reader.md)).

Requested by the user on 2026-12-01, when they chose to keep the datapad hacking level instead of dropping it.

Like every hacking feature, this is a game-only simulation. Fictional encryption never protects real data ([domain language](../architecture/domain-language-and-scope.md)).

## Dependencies

- The challenge: [SPEC-26](SPEC-26-hacking-game-settings.md), [SPEC-27](SPEC-27-hacking-plugs.md), [CROSSCUT-03](CROSSCUT-03-server-authoritative-hacking-challenges.md) and its screen [SPEC-64](SPEC-64-hacking-challenge-screen.md).
- The **Computer** screen of WEBFORM-22 and the **Datapads** screen of WEBFORM-17 and WEBFORM-18.
- The Hacking log of [SPEC-65](SPEC-65-hacking-log.md).

## Legacy behaviour

- The legacy datapad had a hacking level (`HoloDisk.Hacking`) and each file an encryption level (`HoloDiskFiles.LivelloCrypt`), both set in the manager (`HolonetWinControls\Holodischi\CreaDatapad`, `AggiungiFile`).
- `Holonet3\Utilities\HackingEngine` recorded datapad hacking attempts (`HoloDiskHacking`) and blocked a new attempt for 8 minutes after a failure. The legacy datapad readers never checked either level, and the file-attempt record (`RegistraHackingFile`) was empty.

## Product model

The values come from MANAGER-08:

- A datapad's hacking difficulty is a whole number of 0 or more. 0 means the datapad is not protected; 1 or more is the SPEC-26 difficulty of the challenge that opens it.
- A folder's or file's encryption level is a whole number of 0 or more. 0 means it is not encrypted; 1 or more is the difficulty of the challenge that decrypts it, when it is a gate (below).

### Gates

Approved with the user on 2026-12-02. Levels work as gates from the parent down:

- The datapad's difficulty is the level of the top of the datapad. Each folder and file **inherits** the level of its parent folder, or of the datapad at the top.
- A folder or file is a **gate** only when its own level is **higher** than the level it inherits. A gate needs its own successful challenge, at its own level, and its own level becomes the level its contents inherit.
- A folder or file whose level is equal to or lower than the inherited level is not a gate: it opens together with its parent.
- Opening the datapad opens everything in it except the gates. Opening a gate opens everything inside it except the gates further down, and so on.
- Gates are worked out from the current tree at read and command time; they are never stored. Moving a folder or file changes its gates at once.
- An opened gate stays open only while it is unchanged. When its level is raised, by an administrator or by a character ([SPEC-67](SPEC-67-datapad-encryption.md)), or when it is moved, it closes again for every character who opened it, and opening it needs a new challenge. The one exception is the character who raised it by encrypting it, who keeps the access SPEC-67 gives.
- An opened item can be reached only while everything above it is open for that character. While something above is locked, for example because another character encrypted the datapad, the access waits. Once that lock is opened, the item needs no second hack while its success lasts.
- Lowering a level never closes anything. What a success opened stays open for that character when a level above it is lowered, also when an item inside becomes a gate that way. For everyone else it is a gate.

Example:

| Item | Own level | Inherited | Gate? | Opened by |
|---|---:|---:|---|---|
| Datapad | 3 | — | Yes | Its own challenge at 3 |
| Folder A, at the top | 2 | 3 | No | The datapad |
| Folder B, at the top | 5 | 3 | Yes | Its own challenge at 5 |
| File in B | 4 | 5 | No | Folder B |
| File in B | 6 | 5 | Yes | Its own challenge at 6 |

### Hacking on the Computer screen

Approved with the user on 2026-12-26.

- The Computer tile and screen now also show for a character with **Access Hacking**. The screen gets a section **Hack a datapad** (Italian: **Hackera un datapad**), shown only with that flag.
- The character scans the datapad's QR code or types its access code, by the rules and errors of WEBFORM-17 and WEBFORM-18, the limit on wrong codes included.
- The section shows the datapad's name and, once it is open, its tree: names, folders and padlocks, never the text of a file.
  - A protected datapad shows its name and a padlock, with no tree.
  - A locked folder shows its name and a padlock. The names inside it are not sent until it is open. A locked file shows its title and a padlock.
- Pressing a padlock starts the challenge of SPEC-64 at the item's level. A plug can be used.
- A challenge can start only on an item that is locked for the character and whose parent is already open for them: a gate, or an item that stays locked for the character who encrypted something above it ([SPEC-67](SPEC-67-datapad-encryption.md)).
- After a success the tree shows the item open, with **Read in Datapads** (Italian: **Leggi in Datapad**), which opens the datapad there, on that file when it is a file.

### Reading what was opened

- The **Datapads** screen shows the tree and files the character has opened, and padlocks on the rest. For everybody else nothing changes: a protected datapad still shows its name and **Protected**.
- To open the datapad there again later, the character scans or types it as always.
- **Save to Storage** works on files behind an opened gate, by the copy rules of [WEBFORM-08](legacy-features/webforms/WEBFORM-08-personal-files.md), its warning about the lower level included. The copy stays theirs, so they need not hack again.

### How long a success lasts

- Until the current game day ends ([SPEC-43](SPEC-43-network-sign-in.md)), for that character only, on every device, also after signing out.
- It belongs to the datapad, not to one printed card: it works with every active card and with the access code.

### Decoding effect

Approved with the user on 2026-12-21, during [SPEC-58](SPEC-58-web-client-layout-and-navigation.md). The first time a character reads a file they opened with a challenge, its text first shows as scrambled signs and then decodes into the real text. The effect plays only after the server has sent the text. Screen readers get the real text at once, and with the device's reduced-motion setting on the text shows at once. Only hacking uses this effect.

### Cooldown and alerts

- After a failure, the same character cannot start a challenge on the same datapad, folder or file until the SPEC-26 cooldown has passed.
- Datapads belong to no network, so hacking one never raises an alert and cannot be tracked ([SPEC-70](SPEC-70-breach-alerts-and-tracking.md)).

### Decided when it was built

- What is open is worked out again on every read from two things: the history of the levels and places of the datapad's items, and the character's successes, each placed at the version of the datapad it was won on. So a success and a raised level can never pass each other unseen, and nothing about gates is stored.
- For a datapad last saved before this row, the history starts with its tree as it is now.
- The section is an action of the Computer's resource, `open-datapad`, next to `open-encryption-request`. The screen has only the actions of the character's flags.
- A datapad opened on the Computer is the same opening as on the Datapads screen, so **Read in Datapads** needs no second scan. Wrong codes on both screens count together.
- A challenge needs an opening made in this session, on either screen, whose card or code still works. Without one, or for an item that cannot be reached, a start answers `errors.notFound`.
- Levels are sent only for locks on the Computer screen, only while **Show levels to hackers** is on ([SPEC-26](SPEC-26-hacking-game-settings.md)). The Datapads screen shows a lock without its level.
- A file decodes also when a hacked folder or datapad opened it: what counts is that a level above 0 protects it. A file that the character's own encryption keeps open does not decode ([SPEC-67](SPEC-67-datapad-encryption.md)).
- A copy needs the warning only when the file's effective level is above the level of the Storage it goes to ([SPEC-69](SPEC-69-inbox-and-storage-protection.md)). It does not matter who opened the file, or how.
- A file decodes once for each character, on whichever device reads it first. The client reports it when the text is shown, so a lost report only makes it decode once more.
- After a page reload the Computer shows no datapad, so a challenge that still runs is offered by its kind, such as **Datapad folder**, until its datapad is opened again.
- The Hacking log gets a **Target opened** entry next to **Challenge won**. A target that opens without a challenge has only the first ([SPEC-65](SPEC-65-hacking-log.md)).

## Acceptance criteria

- Only a character with Access Hacking sees the section, and the server checks the flag on every request. The other sections of the Computer screen stay as they are for a character with Access Cybersecurity only.
- Until a challenge succeeds, no answer holds the tree of a protected datapad, the names inside a locked folder, or the text of a locked file, on either screen.
- A folder or file that is not a gate opens with its parent, without a challenge.
- The difficulty and the gates are read from the datapad tree at command time, never from the client.
- A success opens only that item and what it opens by the gate rule, for that character, until the game day ends, with tests for another character, a second device, a new sign-in, and the next game day.
- Raising the level or moving an opened item closes it for everyone who hacked it, except a character who raised it by encrypting it (SPEC-67).
- A character hacks a level 3 datapad and a level 5 file in it, and then the datapad is raised to 4. The file cannot be read or copied until that character hacks the datapad again, and then needs no hack of its own, with an API test before and after.
- A character hacks a level 3 datapad that holds a level 2 folder, and an administrator lowers the datapad to 1. The folder stays open for that character, and another one who then hacks the datapad needs a challenge at 2 for it. Each has a test.
- An archived datapad can be hacked; a deactivated card and an old access code answer `errors.datapadNoLongerWorks`.
- The Computer screen never holds the text of a file, with an API test.
- A decrypted file can be saved to Storage; a locked one cannot.
- Every challenge and every opening is in the Hacking log.
- All labels and messages are in English and Italian.

## Verification

- Domain and integration tests cover protected and unprotected datapads, gate and non-gate folders and files (equal, lower and higher levels, nested gates, moves), success, each way to fail, the cooldown, plugs, and the scope and end of an access.
- API tests show a client cannot set the difficulty, the outcome, or the access it gains.
- Web client tests cover the section, the padlocks, the challenge, the way to the Datapads screen, the decoding effect, and English and Italian. Storybook gets stories for the section ([SPEC-52](SPEC-52-storybook.md)).
