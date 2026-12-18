# Web feature: Compromised personal files

> **Changed by [WEBFORM-08 Personal files](WEBFORM-08-personal-files.md) on 2026-12-18:** personal files belong to one **Storage** per network. A breach reaches only the target's Storage on the breached network, never the target's Storages on other networks. A stolen copy goes to the top folder of the hacker's Storage on the network the hacker is signed in to, and follows the WEBFORM-08 copy rules (level 0, numbered title suffix, `errors.storageFull`, kept pictures and videos). Which Storage receives a copy taken through a SPEC-50 bridge is an open decision for the Phase G grooming. Storage and inbox are independent (decided with the user on 2026-12-18): a breach can reach a character's Storage on a network where the character has no inbox, so a Storage breach targets a character and a network, not an inbox. Decided with the user on 2026-12-18: such a Storage is a target in the same list as inboxes, shown as `#<number>@<network code>`, while a character's inbox and Storage on one network are one target (SPEC-50); its character must be Active and registered for the current game day, as for an inbox (SPEC-50); and the top of the Storage follows the same protection rule as an inbox, 0 unless raised through Cybersecurity. SPEC-50 has a matching change note.

**Legacy route:** `Hacking\HackedFiles.aspx`.

## Observed behavior

Loads the target account's saved files, shows encrypted content as generated filler, offers a decryption control, and lets the hacker attempt to copy a selected file into their own saved files. Success/failure is intended to be recorded, although the legacy file-attempt registration method is empty.

## Acceptance criteria

- Only a successfully breached target's files are listed; every read/copy action validates target context and permissions server-side.
- Encrypted files remain locked until the configured game challenge succeeds; ciphertext/display masking is clearly distinguished from real data encryption.
- Folder and file encryption levels work as gates from the parent down, by the rule of [SPEC-37](../../SPEC-37-datapad-hacking.md) (approved 2026-12-02). The top of the target's tree inherits the level of the breached account: the breach opens every folder and file whose level is not higher than it, and each higher folder or file needs its own challenge at its own level. A locked folder shows its name only; the names inside it are not sent until it is opened. Each folder and file is its own cooldown target.
- A successful, authorized theft/copy creates an attributable copy in the hacker's personal files and records the source, actor, target, time, and outcome in the event stream.
- Failed attempts record failure and follow configured cooldown/alert rules; they do not disclose the file contents.
- The user can distinguish empty, encrypted, copied, and unavailable files, with no silent no-op action.
- Challenge presentation follows CROSSCUT-02 and cannot cause real system commands or execute displayed code.
