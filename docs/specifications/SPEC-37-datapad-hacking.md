# SPEC-37: Hacking datapads and datapad files


## Purpose and scope

[MANAGER-08](legacy-features/manager-tabs/MANAGER-08-datapads-files.md) stores a **hacking difficulty** on each datapad and an **encryption level** on each datapad file, but nothing uses them. This specification makes them game rules: a character uses the hacking minigame to open a protected datapad, or to decrypt an encrypted file, in the datapad readers ([WEBFORM-17](legacy-features/webforms/WEBFORM-17-manual-datapad-reader.md) and [WEBFORM-18](legacy-features/webforms/WEBFORM-18-qr-datapad-reader.md)).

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
- A file's encryption level is a whole number of 0 or more. 0 means the file is not encrypted; 1 or more is the difficulty of the challenge that decrypts it.


## Acceptance criteria

- A reader opening a protected datapad sees that it is protected and can start a challenge with the datapad's difficulty. Until a challenge succeeds, the file list is not shown.
- An encrypted file shows its title and a locked state. Its body is not sent to the client until a decryption challenge succeeds.
- Every challenge is created and resolved by CROSSCUT-03 on the server. The difficulty is read from the datapad or file at command time, never from the client.
- A success grants access only to that datapad or file, for the current character, within the scope and time settled below. Failures never disclose protected content and follow the configured cooldown.
- Every attempt and outcome is an auditable event with the character, the datapad or file, the time, and the result.
- The Management application shows each datapad's and file's challenge history, read-only.


## Open decisions

To settle with the user when this row starts:

- How long a success lasts: for this reading session, until sign-out, or for the rest of the event.
- Whether a success is per character or per copy of the datapad card.
- Whether a character needs a skill to try, and which hacking level counts.
- The cooldown after a failure (legacy: 8 minutes) and whether it is per datapad, per file, or per character.
- Whether a decrypted file can be copied to the character's personal files ([WEBFORM-08](legacy-features/webforms/WEBFORM-08-personal-files.md)).


## Verification

- Domain and integration tests cover protected and unprotected datapads, encrypted and plain files, success, failure, expiry, cooldown, the access scope, and that no protected content leaves the server before a success.
- API tests show a client cannot set the difficulty, the outcome, or the access it gains.
- Web client tests cover the locked states, the challenge, and the unlocked list and file, in English and Italian.
