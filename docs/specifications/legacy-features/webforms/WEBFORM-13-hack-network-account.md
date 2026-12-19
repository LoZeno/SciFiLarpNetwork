# Web feature: Select a network account to breach

> **Changed by [SPEC-50 Remote hacking through bridges](../../SPEC-50-remote-hacking-bridges.md) on 2026-12-06:** breachable accounts are open inboxes in the target network of Active characters registered for the current game day, and a breach may reach a bridged network. Where this page differs, SPEC-50 applies.
>
> **Changed by [WEBFORM-08 Personal files](WEBFORM-08-personal-files.md) on 2026-12-18:** the target list also holds the **Storages** of Active characters registered for the current game day, even where the character has no inbox. A character's inbox and Storage are one target, shown by the inbox address, or as `#<guid>@<network code>` with no open inbox. No target shows its character's name (SPEC-50). An account with an empty Storage and no open inbox is not a target (SPEC-50, 2026-12-19).

**Legacy route:** `Hacking\HackedNetwork.aspx`.

## Observed behavior

Lists living characters in the selected network/faction and accepts a target character number. It configures target protection, starts the shared hacking control, records success/failure, and stores the breached account for subsequent pages.

## Acceptance criteria

- This row (88) starts the account challenge, also for the list of [WEBFORM-16](WEBFORM-16-network-account-list.md) (row 87).
- This row defines the protection level of an account and adds it to the comparisons of the Encrypt pop-over and the move warning ([WEBFORM-08](WEBFORM-08-personal-files.md)), which until then count the top of a Storage as 0. A test moves a file out of a folder whose level is below the account's and expects no warning.
- The user sees only eligible targets on the active network and cannot breach a character outside that network by changing a submitted identifier.
- Target selection supports search/list selection and validates that the target still exists and remains eligible when the challenge starts. A Storage with no open inbox that was emptied after the list was shown is no longer eligible, with an API test.
- Protection and character hacking level come from authoritative server-side data; failed attempts show a safe result and apply configured cooldowns.
- A successful attempt creates a scoped breach session and records actor, target, network, time, and outcome; expiration/logout invalidates the session.
- No password or secret override value is exposed in the URL, client logs, or displayed fake terminal text.
- The challenge uses the fictional-only experience in CROSSCUT-02, not actual hacking functions.

## Not yet approved by the user

Chosen during the review of the Phase F grooming (PR #103), after the user last approved the review changes. Each point names a rule stated above.

- Row 88 starts the account challenge and adds the account level to the Encrypt pop-over and the move warning.
- A Storage emptied after the list was shown is no longer a target.
