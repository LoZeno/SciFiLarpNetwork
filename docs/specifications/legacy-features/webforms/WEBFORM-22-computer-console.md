# Web feature: In-character computer console

> **Retired on 2026-12-18.** The legacy console grouped four parts, each now elsewhere: encryption is the **Encrypt** action on personal files and messages ([WEBFORM-08](WEBFORM-08-personal-files.md), [WEBFORM-33](WEBFORM-33-messages.md)); hacking a network is Phase G ([WEBFORM-16](WEBFORM-16-network-account-list.md), [WEBFORM-13](WEBFORM-13-hack-network-account.md)), with the protection level; publishing news is a game master tool ([MANAGER-05](../manager-tabs/MANAGER-05-news.md)), and hackers planting fake stories is [SPEC-56](../../SPEC-56-planting-fake-news.md). The legacy page published to any network with skill 177. This page is kept as a record of the legacy behaviour; its acceptance criteria no longer apply.

**Legacy route:** `Informatica\Informatica.aspx`.

## Observed behavior

Displays the signed-in character and protection level. It has views for encryption, hacking a selected network, and publishing a news story with a future expiry. Legacy skill checks gate publication and hacking UI; encryption/decryption callbacks are incomplete, and successful network intrusion opens an embedded account-browsing screen.

## Acceptance criteria

- The page is available only to an authenticated character and shows that character's current configured protection/status.
- In-character actions (fictional encryption, simulated network access, and publication) are shown only when the character is authorized; every command is independently authorized server-side.
- Publishing validates title, body, network, and expiry, attributes the story to the character, and records the action as an event.
- Encryption is labeled and implemented as either a real security feature or explicitly as fictional display metadata; simulated actions never substitute for actual data security.
- The console may mount the fictional presentation in CROSSCUT-02, but it does not initiate a production challenge until CROSSCUT-03 is implemented in Phase G. No route can issue shell commands, scan networks, or access infrastructure.
- Unknown network selection, failed attempts, and cancellation leave the client in a safe, understandable state; the former iframe flow becomes a normal SPA route/view.
