# Web feature: Compromised personal files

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
