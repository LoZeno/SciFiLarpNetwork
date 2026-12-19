# Web feature: Browse accounts on a breached network

> **Changed by [SPEC-50 Remote hacking through bridges](../../SPEC-50-remote-hacking-bridges.md) on 2026-12-06:** breachable accounts are open inboxes in the target network of Active characters registered for the current game day, and a breach may reach a bridged network. Where this page differs, SPEC-50 applies.
>
> **Changed by [WEBFORM-08 Personal files](WEBFORM-08-personal-files.md) on 2026-12-18:** the target list also holds the **Storages** of Active characters registered for the current game day, even where the character has no inbox. A character's inbox and Storage are one target, shown by the inbox address, or as `#<guid>@<network code>` with no open inbox. No target shows its character's name (SPEC-50). An account with an empty Storage and no open inbox is not a target (SPEC-50, 2026-12-19).

**Legacy route:** `Hacking\NewHackedNetwork.aspx`.

## Observed behavior

Lists available accounts for the current hacking network, supports paging and account selection, then starts a challenge using the target's protection level. Successful attempts open the compromised-account menu; failures are recorded and return to the list.

## Acceptance criteria

- Row 87 builds the list. The criteria below about starting a challenge, its outcome and its presentation are built with row 88 ([WEBFORM-13](WEBFORM-13-hack-network-account.md)), which defines the account's protection level (review round 16, 2026-12-18).
- This row adds the Storage label to the Management view of personal files, and the Characters search by it ([SPEC-39](../../SPEC-39-management-personal-files.md)) (review round 15, 2026-12-18).
- This row starts only after the open decisions of [SPEC-50](../../SPEC-50-remote-hacking-bridges.md) are settled: accounts at level 0, where a network breach starts, and a network's own protection (review round 29, 2026-12-19). The decision on where a network breach starts also names the row that builds the network breach, which comes before this list and is in neither row 87 nor row 88 (review round 39, 2026-12-19).
- The paged account list is scoped to the active network and displays only fields allowed by game rules.
- Selecting an account starts a challenge with server-derived protection and a stable target identity; paging/reload preserves network scope.
- Successful and failed attempts are recorded against the correct actor/target and cannot be replayed as a new success.
- A successful breach opens WEBFORM-09 or its successor; failure returns to the list with a clear status and respects cooldowns.
- Network-specific labels/themes are configuration-driven and generic, not hard-coded franchise faction names.
- Challenge presentation follows CROSSCUT-02 and remains strictly an in-game visual simulation.
