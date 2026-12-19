# Web feature: Compromised account menu

**Legacy route:** `Hacking\HackedAccount.aspx`.

## Observed behavior

After an account is breached, displays the target owner and offers categories for news, incoming/outgoing messages, contacts, and files. The code configures difficulty and optional override-code eligibility per category, then routes a successful attempt to a category-specific view. Contacts currently has no implemented click behavior.

## Acceptance criteria

- A successful simulated breach opens a target-scoped menu listing only the categories the game configuration permits the character to access.
- The UI displays the target as the target list does, never by the character's name ([SPEC-50](../../SPEC-50-remote-hacking-bridges.md)), and shows category names without exposing data the hacker has not opened. The account breach opens both its messages, when it has an open inbox, and its personal files, with no challenge for the category itself. Only a message, folder or file with a higher level than the account needs its own challenge.
- The protection of higher-level items, optional game override item/code rules, and access outcome are computed and validated server-side.
- Unimplemented categories are either completed with their own acceptance criteria or hidden/disabled with a clear status; an empty button must not imply a functioning feature.
- Leaving the breached-account flow clears target context and returns the user safely to their own account.
- The interaction follows CROSSCUT-02 and performs no real-world intrusion, command execution, or network scanning.

## Not yet approved by the user

Chosen during the review of the Phase F grooming (PR #103), after the user last approved the review changes. Each point names a rule stated above.

- The account breach opens messages and personal files, with no challenge for the category itself.
