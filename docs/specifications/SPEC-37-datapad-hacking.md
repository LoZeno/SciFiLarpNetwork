# SPEC-37: Hacking datapads and datapad files


## Purpose and scope

[MANAGER-08](legacy-features/manager-tabs/MANAGER-08-datapads-files.md) stores a **hacking difficulty** on each datapad and an **encryption level** on each datapad folder and file, but nothing uses them. This specification makes them game rules: a character uses the hacking minigame to open a protected datapad, or to decrypt an encrypted folder or file, in the datapad readers ([WEBFORM-17](legacy-features/webforms/WEBFORM-17-manual-datapad-reader.md) and [WEBFORM-18](legacy-features/webforms/WEBFORM-18-qr-datapad-reader.md)).

Requested by the user on 2026-12-01, when they chose to keep the datapad hacking level instead of dropping it.

Like every hacking feature, this is a game-only simulation. Fictional encryption never protects real data ([domain language](../architecture/domain-language-and-scope.md)).


## Dependencies

- The challenge rules, settings and plugs: [SPEC-26](SPEC-26-hacking-game-settings.md), [CROSSCUT-04](CROSSCUT-04-hacking-simulation-rules-update.md), [SPEC-27](SPEC-27-hacking-plugs.md), and the server-authoritative challenge of [CROSSCUT-03](CROSSCUT-03-server-authoritative-hacking-challenges.md), presented with [CROSSCUT-02](CROSSCUT-02-cinematic-hacking.md).
- Player sign-in and the current character (Phase E), and the datapad readers WEBFORM-17 and WEBFORM-18.


## Legacy behaviour

- The legacy datapad had a hacking level (`HoloDisk.Hacking`) and each file an encryption level (`HoloDiskFiles.LivelloCrypt`), both set in the manager (`HolonetWinControls\Holodischi\CreaDatapad`, `AggiungiFile`).
- `Holonet3\Utilities\HackingEngine` recorded datapad hacking attempts (`HoloDiskHacking`) and blocked a new attempt for 8 minutes after a failure. The legacy datapad readers never checked either level, and the file-attempt record (`RegistraHackingFile`) was empty.


## Product model

The values come from MANAGER-08:

- A datapad's hacking difficulty is a whole number of 0 or more. 0 means the datapad is not protected; 1 or more is the [SPEC-26](SPEC-26-hacking-game-settings.md) difficulty of the challenge that opens it.
- A folder's or file's encryption level is a whole number of 0 or more. 0 means it is not encrypted; 1 or more is the difficulty of the challenge that decrypts it, when it is a gate (below).

### Gates

Approved with the user on 2026-12-02. Levels work as gates from the parent down:

- The datapad's difficulty is the level of the top of the datapad. Each folder and file **inherits** the level of its parent folder, or of the datapad at the top.
- A folder or file is a **gate** only when its own level is **higher** than the level it inherits. A gate needs its own successful challenge, at its own level, and its own level becomes the level its contents inherit.
- A folder or file whose level is equal to or lower than the inherited level is not a gate: it opens together with its parent.
- Opening the datapad opens everything in it except the gates. Opening a gate opens everything inside it except the gates further down, and so on.
- Gates are worked out from the current tree at read and command time; they are never stored. Moving a folder or file changes its gates at once.
- An opened gate stays open only while it is unchanged. When an administrator raises its level or moves it, it closes again for every character who opened it, and opening it needs a new challenge. Approved with the user on 2026-12-02.

Example:

| Item | Own level | Inherited | Gate? | Opened by |
|---|---:|---:|---|---|
| Datapad | 3 | — | Yes | Its own challenge at 3 |
| Folder A, at the top | 2 | 3 | No | The datapad |
| Folder B, at the top | 5 | 3 | Yes | Its own challenge at 5 |
| File in B | 4 | 5 | No | Folder B |
| File in B | 6 | 5 | Yes | Its own challenge at 6 |

### Decoding effect

Approved with the user on 2026-12-21, during [SPEC-58](SPEC-58-web-client-layout-and-navigation.md). When a challenge decrypts a file, its text first shows as scrambled signs and then decodes into the real text. The effect plays only after the server has accepted the challenge and sent the text. Screen readers get the real text at once, and with the device's reduced-motion setting on the text shows at once. Only hacking uses this effect.

### Cooldown

After a failed or expired challenge, the same character cannot start a challenge on the same datapad, folder or file until the cooldown of [SPEC-26](SPEC-26-hacking-game-settings.md) has passed. The cooldown is proportional to the difficulty of the failed challenge and is enforced by [CROSSCUT-03](CROSSCUT-03-server-authoritative-hacking-challenges.md).


## Acceptance criteria

- A reader opening a protected datapad sees that it is protected and can start a challenge with the datapad's difficulty. Until a challenge succeeds, the file tree is not shown.
- A locked gate folder shows its name and a locked state; the names of the folders and files inside it are not sent to the client until a challenge on it succeeds.
- A locked gate file shows its title and a locked state. Its body is not sent to the client until a decryption challenge succeeds.
- A folder or file that is not a gate opens with its parent, without a challenge.
- Every challenge is created and resolved by CROSSCUT-03 on the server. The difficulty and the gates are read from the datapad tree at command time, never from the client. A challenge can start only on a gate whose parent is already open for the character.
- A success opens only that datapad, folder or file and what it opens by the gate rule, for the current character, within the scope and time settled below. Failures never disclose protected content and follow the cooldown.
- Every attempt and outcome is an auditable event with the character, the datapad or file, the time, and the result.
- The Management application shows each datapad's, folder's and file's challenge history, read-only.


## Open decisions

To settle with the user when this row starts:

- How long a success lasts: for this reading session, until sign-out, or for the rest of the event.
- Whether a success is per character or per copy of the datapad card.
- Whether a character needs a skill to try, and which hacking level counts.
- Whether a decrypted file can be copied to the character's personal files ([WEBFORM-08](legacy-features/webforms/WEBFORM-08-personal-files.md)). On 2026-12-18 the user said they want players to copy datapad files to their Storage and send them on as message attachments ([WEBFORM-33](legacy-features/webforms/WEBFORM-33-messages.md)); the datapad readers offer **Save to Storage** for files that are not behind a locked gate ([WEBFORM-17](legacy-features/webforms/WEBFORM-17-manual-datapad-reader.md)), so this decision covers only decrypted files.


## Verification

- Domain and integration tests cover protected and unprotected datapads, gate and non-gate folders and files (equal, lower and higher levels, nested gates, moves, and an opened gate closing after its level is raised or it is moved), success, failure, expiry, cooldown, the access scope, and that no protected content, including the names inside a locked folder, leaves the server before a success.
- API tests show a client cannot set the difficulty, the outcome, or the access it gains.
- Web client tests cover the locked states, the challenge, the cooldown message, and the unlocked tree and file, in English and Italian.
