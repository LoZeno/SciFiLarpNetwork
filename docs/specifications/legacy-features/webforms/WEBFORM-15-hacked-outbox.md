# Web feature: Compromised outgoing messages

> **Merged into [WEBFORM-12](WEBFORM-12-hacked-inbox.md) on 2026-12-26.** Incoming and outgoing messages follow nearly the same rules. This page is kept as a record; its notes and acceptance criteria no longer apply.

> **Changed by [SPEC-50 Remote hacking through bridges](../../SPEC-50-remote-hacking-bridges.md) on 2026-12-06:** breachable accounts are open inboxes in the target network of Active characters registered for the current game day, and a breach may reach a bridged network. Where this page differs, SPEC-50 applies.
>
> **Changed by [WEBFORM-08 Personal files](WEBFORM-08-personal-files.md) on 2026-12-18:** personal files belong to one **Storage** per network. A stolen copy goes to the top folder of the hacker's Storage on the network the hacker is signed in to, and follows the WEBFORM-08 copy rules (level 0, numbered title suffix, `errors.storageFull`, kept pictures and videos). Which Storage receives a copy taken through a SPEC-50 bridge is an open decision for the Phase G grooming.

**Legacy route:** `Hacking\HackedOutgoing.aspx`.

## Observed behavior

Lists the target's outgoing messages (including recently deleted entries from the prior six months), raises difficulty for deleted entries, and can display a selected message with simulated decryption and a post-challenge save/copy action. Legacy display/decryption callbacks are partly unimplemented.

## Acceptance criteria

- One breach opens the account, messages included. Only a message with a higher encryption level than the account needs its own challenge, at its own level ([SPEC-50](../../SPEC-50-remote-hacking-bridges.md)).
- Whether hidden or deleted messages keep extra protection, as in the legacy pages, is an open decision for the Phase G grooming.
- The list is limited to the breached target's outgoing messages and applies configured retention/deletion rules.
- Once the account is breached, every message shows its recipients, its time and its lock; the title, the body and the attachments of a locked message only after its own challenge succeeds (SPEC-50). Senders and recipients are shown by the rule of [SPEC-50](../../SPEC-50-remote-hacking-bridges.md): addresses as in the Sent view, no delivery state, and no character names, in the copy too.
- Any copy operation is explicit, creates an attributed copy in the hacker's files, and records a durable event.
- Failed access leaves message state unchanged, records the configured result, and presents no message contents.
- Replace every unsupported legacy callback with defined behavior or remove the unsupported action.
- All message access and challenge state are verified server-side and use the fictional-only simulation in CROSSCUT-02.
