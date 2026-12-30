# Web feature: Computer

> **Changed by [SPEC-73](../../SPEC-73-encryption-effort.md) (2026-12-30):** the time grows with what is encrypted, and requests last longer once opened and approved. Where the two differ, SPEC-73 holds.

> **Brought back on 2026-12-18.** Retired earlier the same day, it returns as the **Computer** screen, the one place where characters skilled with computers work, as the legacy console was. Phase F builds it with **Encryption requests**, so a helper approves an encryption on their own device and never types a password or scans an access card on another player's device. Publishing news stays a game master tool ([MANAGER-05](../manager-tabs/MANAGER-05-news.md)).

> **Changed on 2026-12-26 (Phase G grooming, approved by the user).** What Phase G adds here:
>
> - Hacking datapads ([SPEC-37](../../SPEC-37-datapad-hacking.md)) and encrypting them ([SPEC-67](../../SPEC-67-datapad-encryption.md)).
> - Encryption requests for a whole inbox or Storage ([SPEC-69](../../SPEC-69-inbox-and-storage-protection.md)).
> - **Breach alerts** and tracking ([SPEC-70](../../SPEC-70-breach-alerts-and-tracking.md)).
> - **Remote hacking**, the only way to reach another network from here ([SPEC-50](../../SPEC-50-remote-hacking-bridges.md)). A network is otherwise breached from its own sign-in screen ([SPEC-68](../../SPEC-68-network-breach.md)), and fake news is planted inside a breached network ([SPEC-56](../../SPEC-56-planting-fake-news.md)).
>
> [CROSSCUT-04](../../CROSSCUT-04-hacking-simulation-rules-update.md) also changes the encryption minigame: the helper first chooses a level from 1 to their own, the number of keys follows from a playing time for each level, and the request lasts longer once opened. It replaces the rules below on the number of keys, the level given and the 5 minutes.

**Legacy route:** `Informatica\Informatica.aspx`.

## Observed behavior

Displays the signed-in character and protection level. It has views for encryption, hacking a selected network, and publishing a news story with a future expiry. Legacy skill checks gate publication and hacking UI; encryption/decryption callbacks are incomplete, and successful network intrusion opens an embedded account-browsing screen.

## Decisions

Approved with the user on 2026-12-18, during the backlog grooming before Phase F. The user approved the changes made during its review on 2026-12-18 and 2026-12-19.

### Screen

- The **Computer** screen (Italian: **Computer**) shows on home when the character owns a skill with **Access Cybersecurity** or **Access Hacking**.
  - The server checks the flag on every request ([WEBFORM-38](WEBFORM-38-character-home.md)).
- Each section shows only when the character has its flag: **Encryption requests**, encrypting datapads and **Breach alerts** need Access Cybersecurity; hacking datapads needs Access Hacking; **Remote hacking** needs Access Hacking and Gives Remote Hacking.

### Encryption requests

- **Encrypt** on a personal folder or file ([WEBFORM-08](WEBFORM-08-personal-files.md)) and **Encrypt and send** on a message ([WEBFORM-33](WEBFORM-33-messages.md)) create an **encryption request** and show its **request code**: 6 characters from the alphabet `23456789ABCDEFGHJKMNPQRSTUVWXYZ` of [SPEC-44](../../SPEC-44-network-access-cards.md), matched without regard to case, unique among live requests, also shown as a QR code.
  - A personal-file request is bound to the owner, the folder or file, and the owner's device; a message request is bound to the owner, the sending inbox and the owner's device, because drafts never exist on the server (WEBFORM-33).
  - It lasts 5 minutes and can be approved once.
  - The 5 minutes start again once when a helper opens the request on the Computer screen, and once more when it is approved, so a long minigame still leaves the owner time to confirm.
- The helper, signed in on their own device or a venue device on the same network, opens **Encryption requests**, then types the code or scans it ([CROSSCUT-01](../../CROSSCUT-01-qr-capture.md)).
  - Being signed in on that network already passes the [SPEC-43](../../SPEC-43-network-sign-in.md) sign-in rules.
  - An owner with Access Cybersecurity approves their own request with **Approve it myself** in the pop-over (WEBFORM-08), on the same device. Any other helper needs their own signed-in device: signing in on the owner's device ends the owner's session and the request.
- The screen shows the name of the owner's inbox on this network, whether the request is for a file, a folder or a message, and the level the helper would give.
  - It never shows the content or the owner's character name, and the server never sends that name to the helper, so a request cannot give away a double agent.
  - An owner with no inbox on this network is not named: the screen shows only the kind of item and the level (decided with the user on 2026-12-18).
- The helper's level is their **encryption level**: 1 plus the number of their skills with **Improves Cybersecurity** (each additional purchase of a multi-purchase skill counts).
- The helper then plays the typing minigame with the theatrical presentation of [CROSSCUT-02](../../CROSSCUT-02-cinematic-hacking.md): they type until they hit as many hidden keys as the level.
  - It is for show and immersion only and decides nothing.
  - In this show-only use, the server sends only the number of keys (the level); the client picks the hidden keys itself, shows no deadline, and the helper cannot fail.
  - When the keys are hit, the client sends the approval. Only when the server accepts it does the screen show **ENCRYPTED** (Italian **CIFRATO**) instead of the hacking texts; if the request expired or was cancelled meanwhile, it shows `errors.encryptionRequestExpired` instead.
  - When the approval gets no answer, the finished minigame stays on screen with “No answer from the server. Your work is kept.” (Italian “Nessuna risposta dal server. Il tuo lavoro è conservato.”) and a **Try again** button (Italian: **Riprova**). It sends the same approval with the same request id, with no new minigame. **Approve it myself** does the same.
- Approving saves nothing on the item: the server records the helper's level on the request. The owner's pop-over shows the result and the owner confirms, by the rules of WEBFORM-08 and WEBFORM-33.
- An unknown code answers “This request code is not recognised.” (`errors.encryptionRequestNotFound`, Italian “Questo codice di richiesta non è riconosciuto.”).
- An expired, used or cancelled request, or one from another network, answers the helper with `errors.encryptionRequestExpired`: “This request is no longer valid, or it was made on another network. Sign in to the owner's network or ask for a new code.” (Italian “Questa richiesta non è più valida, oppure è stata creata su un'altra rete. Accedi alla rete del proprietario o chiedi un nuovo codice.”). The text covers both cases without saying which one applies.
- `errors.encryptionProofInvalid` (WEBFORM-08) is only for the owner's confirmation or send.
- Every approval is recorded with the helper, the owner, the request and the time.
- The approval carries a client request id, recognised before the state of the request is checked, by the client request id rules of the [event-sourced domain](../../../architecture/event-sourced-domain.md) document.
  - When the same helper repeats it after a lost reply, the answer is the first result and the screen shows **ENCRYPTED**, also when the request has meanwhile been used or has expired. The repeat records no second approval and does not start the 5 minutes again.
  - Any other approval of that request is still refused.
  - **Approve it myself** follows the same rule.

### How row 86 builds it

Chosen while building SPEC-22 row 86, on 2026-12-26, for the user to check in the pull request:

- The **Computer** tile comes after the workbenches on home, before **My products**.
- The owner's request belongs to the session that made it. When that session ends, a helper can no longer open or approve it.
- Each request is one event stream, so changes made at the same moment are saved one after the other, each checked on the request as the one before left it.
  - Of two approvals, two confirmations or two sends, only one uses the request; the others are refused.
  - A cancellation still ends a request that was approved just before it; an approval that comes after a cancellation is refused.
- The owner's pop-over checks its request every 3 seconds. It stops while a confirmation waits for its answer, because a request it used up would look expired.
- Plain **Send** gives up an approval that **Back to message** kept.
- Leaving the page, or replacing the message with a reply, never cancels a request whose confirmation or send is on its way, because the cancellation could arrive first. A request that was not used then expires by itself.
- The helper can also play the minigame with buttons (**Show accessible keypad**), as in the hacking simulation.
- A player who confirms after the levels changed sees the new comparison and can confirm it with the same approval, while it lasts.
- A folder or file with a level, and an encrypted message, show a lock mark with the level.

## Acceptance criteria

- The Computer tile shows only for a character with Access Cybersecurity or Access Hacking; the server checks the flag on every request.
- A helper approves a request by typing or scanning its code on their own session; the helper's password and access card never reach the owner's device. An owner with Access Cybersecurity can approve their own request on one device with **Approve it myself**.
- The screen shows the owner's inbox name on this network, the kind of item and the level, never the content.
  - With no inbox there, it shows only the kind of item and the level.
  - The answer to the helper never holds the owner's character name.
- The helper's level is computed on the server from their skills; the minigame decides nothing, has no deadline, cannot fail and ends with **ENCRYPTED** only after the server accepts the approval, with a web client test for a request that expires or is cancelled during the minigame; opening and approving a request each restart its 5 minutes once, with an API test; the approval saves no level on the item.
- Request codes use the SPEC-44 alphabet, are matched without regard to case, and are unique among live requests; a message request is bound to the sending inbox, not to the draft.
- Unknown codes, and expired, used, cancelled or foreign requests, give their own error codes with English and Italian text. A request from another network stays valid after the refusal, with an API test.
- Every approval is recorded.
- Repeating a successful approval with the same request id returns the first result, records nothing more and leaves the 5 minutes as they are, also after the owner's confirmation; another helper is refused with `errors.encryptionRequestExpired`. Each has an API test, and one covers **Approve it myself**.
- **Try again** after an approval with no answer shows **ENCRYPTED** without a new minigame, both when the first approval had arrived and when it had not, with a web client test for each.
- No route issues shell commands, scans networks or reaches infrastructure.
