# Web feature: Identify a toxin or drug

> **Changed on 2026-12-26 (Phase G grooming):** the result shows after a short wait, the same as for other substances ([SPEC-63](../../SPEC-63-identification-wait.md)).

**Legacy route:** `IdentificazioneTossine\NewIdentificazioneTossine.aspx`.

## Observed behavior

Requires the legacy identification skill (ID 2), scans a substance QR code, and displays metadata for types 0, 2, or 3. Other categories are reported as unsupported.

## Decisions

The decisions of [WEBFORM-20](WEBFORM-20-identify-substance.md) (approved 2026-12-18) apply: there is one **Identify substance** screen, and this row lets characters with **Gives Toxin Identification** read ingredients, toxins and drugs there. As there, the description is public and tells what the substance looks like, not what it does.

Chosen when this row was built (2026-12-25), for the user to check in the pull request:

- Either flag, or its **Open to everyone** switch, opens the screen. The roles add up: a character with both reads every role.
- With only **Gives Toxin Identification**, a medicine answers `errors.substanceNotIdentifiable`, as a toxin does for the others.
- The screen carries no disclaimer: it shows only what game masters wrote. The user wiki says that the substances are made up.

## Acceptance criteria

- The **Gives Toxin Identification** flag, or its **Open to everyone** switch ([SPEC-55](../../SPEC-55-game-settings.md)), and the substance's role are checked server-side on every identification.
- Ingredients, toxins and drugs show the fields of [WEBFORM-20](WEBFORM-20-identify-substance.md); cost, rarity, recipe and copies are never sent.
- Unknown, malformed, and wrong-category labels have distinct recoverable states and clear stale results.
- Identification is a fictional game-information function and does not present itself as real-world toxicology advice.
- Provide retry and the CROSSCUT-01 still-image fallback, and typing the code printed on the card (WEBFORM-20); validate QR payloads and typed codes server-side.
