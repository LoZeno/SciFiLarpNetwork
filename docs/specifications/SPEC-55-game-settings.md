# SPEC-55: Game settings

## Purpose and scope

The medical analysis and the workbenches make players wait while a fictional analysis runs, and the identification, medical analysis and workbench screens each need a skill with a game flag. Game masters need to tune those waits during an event, and some rules systems let every character use a feature, for example sample analysis by characters who are not medically trained.

This specification adds a **Game settings** screen (Italian: **Impostazioni di gioco**) to the Management application, with one server-side, event-sourced store of game settings. It holds the wait times and an **Open to everyone** switch for each identification, medical analysis and workbench feature. The hacking rules of [SPEC-26](SPEC-26-hacking-game-settings.md) are added to the same screen and store in Phase G.

Requested by the user on 2026-12-18, during the backlog grooming before Phase F.

## Dependencies

- Durable events ([SPEC-24](SPEC-24-event-store-runtime.md)) and administrator authorization ([SPEC-25](SPEC-25-administrator-authentication-authorization.md)).
- The game flags of [MANAGER-02](legacy-features/manager-tabs/MANAGER-02-skills.md). This row adds the access flag **Gives Medical Analysis** (decided for [WEBFORM-06](legacy-features/webforms/WEBFORM-06-manual-medical-analysis.md)) to the backend and the skill dialog, so its switch can be built and tested here; WEBFORM-06 only uses it.
- The character feature registry and the flag check of [WEBFORM-38](legacy-features/webforms/WEBFORM-38-character-home.md).
- Consumers: [WEBFORM-20](legacy-features/webforms/WEBFORM-20-identify-substance.md), [WEBFORM-21](legacy-features/webforms/WEBFORM-21-identify-toxin.md), [WEBFORM-06](legacy-features/webforms/WEBFORM-06-manual-medical-analysis.md), [WEBFORM-07](legacy-features/webforms/WEBFORM-07-qr-medical-analysis.md), [WEBFORM-23](legacy-features/webforms/WEBFORM-23-biochemistry-lab.md), [WEBFORM-24](legacy-features/webforms/WEBFORM-24-chemistry-lab.md), [WEBFORM-25](legacy-features/webforms/WEBFORM-25-technical-workbench.md), and in Phase G [SPEC-26](SPEC-26-hacking-game-settings.md) and [SPEC-50](SPEC-50-remote-hacking-bridges.md).

## Product model

Approved with the user on 2026-12-18.

### Wait times

| Setting | Default | Range |
|---|---:|---|
| Medical analysis | 30 s | 0–600 s |
| Medical chemistry lab | 45 s | 0–600 s |
| Biochemistry lab | 45 s | 0–600 s |
| Technical workbench | 45 s | 0–600 s |

- The defaults are the legacy waits.
- The server starts the clock when an analysis or assembly starts, and gives the result only after the wait time has passed. A client timer cannot hurry it.
- An attempt keeps the wait time in force when it started; editing the setting never changes an attempt already running.
- Leaving the screen cancels the attempt; nothing is used up.

### Failure uses up the inputs

- Each workbench (medical chemistry lab, biochemistry lab, technical workbench) has a **Failure uses up the inputs** switch, off by default.
  - When it is on, a failed attempt at that workbench uses up every scanned card, as a success does ([WEBFORM-23](legacy-features/webforms/WEBFORM-23-biochemistry-lab.md)).
  - An attempt keeps the switch in force when it started.
  - A mix beyond the character's level, an attempt that fails because another attempt used up one of its cards, and a product archived during the wait use up nothing whatever the switch says. The WEBFORM-23 attempt rules are the full list of exceptions.

### Open to everyone

Each of these features has an **Open to everyone** switch, off by default:

| Feature | Access flag it waives |
|---|---|
| Substance identification | Gives Chemical Identification |
| Toxin identification | Gives Toxin Identification |
| Medical analysis | Gives Medical Analysis |
| Medical chemistry lab | Access Medical Chemistry Lab |
| Biochemistry lab | Access Biochemistry Lab |
| Technical workbench | Access Technical Workbench |

- When a switch is on, every signed-in character may use the feature as if it owned the access flag: the home tile shows, and the server check of WEBFORM-38 lets the character through.
- The feature's improvement flag then counts without the access flag (MANAGER-02 counts an improvement flag only with its access flag).
- Item identification ([WEBFORM-19](legacy-features/webforms/WEBFORM-19-identify-item.md)), the news feed and the datapad readers need no flag, so they have no switch. Hacking and cybersecurity have no switch.
- The switches are read on every request, like the game flags, so a change applies at once.

### Hacking settings (Phase G)

- SPEC-26 adds its hacking rules to this screen as a **Hacking** section, instead of a separate “Hacking settings” entry. It keeps its own settings stream (see Persistence); its rules, defaults, validation, preview and persistence are unchanged. SPEC-50 adds the remote difficulty bonus there too, and [SPEC-56](SPEC-56-planting-fake-news.md) adds the fake-news settings (minimum planting level, planting bonus, maximum life).

### Screen

- The Management navigation gets **Game settings**, visible to readers and administrators. Readers see every value and change nothing.
- The screen groups the settings in sections: **Wait times**, **Failure uses up the inputs**, **Open to everyone**, and later **Hacking**.
- Each setting shows its label, its default, and its validation message. Each section offers its own **Restore defaults**, **Save** and **Discard changes**, so restoring or saving one section never touches another. Saving asks for confirmation.

### Persistence

- The settings are server-side game data. Each of the four sections has its own event-sourced settings stream with a fixed, deterministic identifier ([SPEC-24](SPEC-24-event-store-runtime.md)): **Wait times**, **Failure uses up the inputs**, **Open to everyone**, and **Hacking**, the SPEC-26 stream, which keeps its stream version, its Restore defaults and the version every challenge copies. A save appends the complete values of its own section only, so editing one section never changes another section's version or conflicts with an edit to another section. With no event, the defaults are in force; no bootstrap event is needed.
- Every save is an authorized, validated, auditable command with optimistic concurrency on its section's stream: a save from an older version is refused with `errors.staleVersion`, because the section itself changed.
  - The screen then reloads that section and shows the saved values, so the administrator sees the other change before saving again; nothing is overwritten unseen.
  - A wait time outside 0 to 600 is refused with `errors.invalidWaitTime`: “Use a whole number from 0 to 600 seconds.” (Italian “Usa un numero intero da 0 a 600 secondi.”).
- The player client never reads or writes the settings; it sees only their effects (a tile, a wait).

## Acceptance criteria

- Administrators can view and change the wait times and all switches; readers can only view them. Changes are validated, authorized, auditable and concurrency-safe.
- When two administrators change different wait times, the second save is refused with `errors.staleVersion` and the screen shows the first change, with an API test and a Management-client test.
- A wait time of 601 or -1 is refused with `errors.invalidWaitTime` and saves nothing, with an API test and a Management-client test of the text.
- Every error code the Management API can return has an English and an Italian text, with a test that fails when one is missing; this row adds it if no such test exists yet, because it is the first Phase F row with new codes of its own for that application.
- The defaults are in force on a new installation.
- The **Gives Medical Analysis** flag exists in the backend and the skill dialog.
- A switch that is on lets every signed-in character use its feature, on home and on every server request; a switch that is off restores the flag rule at once.
- A changed wait time or failure switch applies only to attempts started afterwards; the rows that build attempts (WEBFORM-06, WEBFORM-23 and the workbenches that follow it) test it.
- All labels and messages are in English and Italian.

## Verification

- xUnit tests cover the defaults with no event, validation of the ranges, saving, restore defaults, concurrency conflicts, authorization, and the flag check with each switch on and off, including improvement flags counting without the access flag.
- API tests verify discovery, the actions offered to readers and administrators, stable error codes, and that the player API exposes no settings.
- Management-client tests cover the screen, validation messages, restore defaults, discard, the save confirmation, conflict handling, read-only mode, and English and Italian labels.
- Web client tests in the consuming rows cover a feature opened by its switch.
- Tests in the rows that build attempts (WEBFORM-06, WEBFORM-23, -24, -25) change the wait time or the failure switch during a running attempt and check that the attempt keeps the values in force when it started.

## Not yet approved by the user

Chosen during the review of the Phase F grooming (PR #103), after the user last approved the review changes. Each point names a rule stated above.

- A product archived during the wait uses up nothing, whatever the failure switch says.
- A save from an older version answers `errors.staleVersion` and reloads the section.
- `errors.invalidWaitTime` and its texts.
- A test that every Management API error code has an English and an Italian text.
