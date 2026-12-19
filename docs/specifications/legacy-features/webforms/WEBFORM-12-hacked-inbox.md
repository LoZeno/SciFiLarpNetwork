# Web feature: Compromised incoming messages

> **Changed by [SPEC-50 Remote hacking through bridges](../../SPEC-50-remote-hacking-bridges.md) on 2026-12-06:** breachable accounts are open inboxes in the target network of Active characters registered for the current game day, and a breach may reach a bridged network. Where this page differs, SPEC-50 applies.
>
> **Changed by [WEBFORM-08 Personal files](WEBFORM-08-personal-files.md) on 2026-12-18:** personal files belong to one **Storage** per network. A stolen copy goes to the top folder of the hacker's Storage on the network the hacker is signed in to, and follows the WEBFORM-08 copy rules (level 0, numbered title suffix, `errors.storageFull`, kept pictures and videos). Which Storage receives a copy taken through a SPEC-50 bridge is an open decision for the Phase G grooming.

**Legacy route:** `Hacking\HackedIncoming.aspx`.

## Observed behavior

Lists target inbox entries, including recently deleted entries from the prior six months; deleted entries receive increased hacking difficulty. Selecting a message shows sender/title/body, supports simulated decryption, and allows copying after a successful hacking challenge. Legacy outgoing-display and crypto callbacks include unimplemented methods.

## Acceptance criteria

- One breach opens the account, messages included. Only a message with a higher encryption level than the account needs its own challenge, at its own level ([SPEC-50](../../SPEC-50-remote-hacking-bridges.md)) (review round 15, 2026-12-18).
- Whether hidden or deleted messages keep extra protection, as in the legacy pages, is an open decision for the Phase G grooming (review round 15, 2026-12-18).
- A breached account's incoming message list is target-scoped and filtered according to configurable retention/deletion rules.
- Senders and recipients are shown by the rule of [SPEC-50](../../SPEC-50-remote-hacking-bridges.md): the sender only by inbox address, no other recipients, and no character names, in the copy too (review round 31, 2026-12-19). A locked message shows its sender, time and lock, never its title, by the same spec (review round 32, 2026-12-19).
- Deleted-message status and any additional protection are applied by the domain service; client parameters cannot lower difficulty.
- Message details are not revealed until required decryption/gameplay rules pass; successful decryption has a complete, tested outcome.
- A successful copy records the message in the hacker's personal files and appends an auditable event; failure does not expose content.
- Paging, empty inbox, missing/expired breach context, deleted messages, and long content are handled accessibly.
- Any unsupported legacy response/decryption behavior is resolved explicitly instead of retaining a `NotImplemented` path.
