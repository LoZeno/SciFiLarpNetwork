# Web feature: Breached personal files

> **Changed on 2026-12-26 (Phase G grooming, approved by the user):** a Storage is a node of its own, and stolen copies go to a datapad, not to the hacker's Storage. The former notes and open decisions are settled here and in [SPEC-68](../../SPEC-68-network-breach.md).

**Legacy route:** `Hacking\HackedFiles.aspx`.

## Observed behavior

Loads the target account's saved files, shows encrypted content as generated filler, offers a decryption control, and lets the hacker attempt to copy a selected file into their own saved files. Success/failure is intended to be recorded, although the legacy file-attempt registration method is empty.

## Dependencies

- An open Storage node: [WEBFORM-16](WEBFORM-16-network-account-list.md), and the breach rules of SPEC-68.
- Personal files and their tree: [WEBFORM-08](WEBFORM-08-personal-files.md). The gate rule and the decoding effect: [SPEC-37](../../SPEC-37-datapad-hacking.md).
- Datapads as drives: [SPEC-66](../../SPEC-66-datapads-as-drives.md).

## Decisions

- An open Storage shows its folder tree, by the shared tree rules, read-only.
- **Gates.** The top of the tree has the Storage's level. A folder or file whose own level is higher than the level it inherits is locked, and needs its own challenge at that level. Everything else opens with its parent. A plug can be used. Each folder and file is its own cooldown target.
- A locked folder shows its name and a padlock; the names inside it are not sent. A locked file shows its title and a padlock; its text is not sent.
- An open file shows its text, pictures and videos. The first time after a won challenge it decodes on screen.
- **Copy to datapad** on an open file copies it by the SPEC-68 rules. Folders cannot be copied.
- The hacker can change nothing in the Storage, and its owner sees no sign.
- Opening a file or folder and copying a file are each recorded with the hacker, the item and the time, for the Hacking log and for tracking ([SPEC-70](../../SPEC-70-breach-alerts-and-tracking.md)).

## Acceptance criteria

- Only files of an open Storage of the breached network are listed and read. The same character's Storages on other networks are never reached.
- Nothing locked is sent before its challenge is won: not a text, not a name inside a locked folder, and not a picture or video identifier. Each has an API test. The breach's media route (SPEC-68) serves a picture of an open file and refuses one of a locked file, each with an API test.
- In a level 3 Storage, a level 2 folder is open and a level 4 file needs a challenge at 4. A level 5 folder needs a challenge at 5, and a level 0 file in it then opens with the folder.
- When an open level 3 Storage that holds a level 2 folder is lowered to 1 during the breach, the folder stays open for that hacker, with a test.
- When the level of an open Storage is raised during the breach, an opened file in it cannot be read or copied until the Storage is hacked again, and then needs no second hack, with a test.
- A file encrypted again, moved or removed during the breach follows its new state at the next request.
- A copy lands on the chosen datapad with its media, at level 0. A read-only, encrypted or full datapad refuses it with its own message, and the hacker can choose another and try again.
- Repeating a copy with the same request id makes no second file.
- The owner's Storage, its dates and its order are unchanged after a breach.
- An empty folder, a locked item and a file that is gone each look different.
- Openings and copies are in the Hacking log.
- All labels and messages are in English and Italian.

## Verification

- Integration and API tests cover the rules above.
- Web client tests cover the tree, padlocks, the challenge, reading, copying, each refusal, and English and Italian. Storybook gets stories for the tree and an open file ([SPEC-52](../../SPEC-52-storybook.md)).
