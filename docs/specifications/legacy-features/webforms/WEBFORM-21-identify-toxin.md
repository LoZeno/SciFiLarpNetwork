# Web feature: Identify a toxin or drug

**Legacy route:** `IdentificazioneTossine\NewIdentificazioneTossine.aspx`.

## Observed behavior

Requires the legacy identification skill (ID 2), scans a substance QR code, and displays metadata for types 0, 2, or 3. Other categories are reported as unsupported.

## Decisions

The decisions of [WEBFORM-20](WEBFORM-20-identify-substance.md) (approved 2026-12-18) apply: there is one **Identify substance** screen, and this row lets characters with **Gives Toxin Identification** read ingredients, toxins and drugs there.

## Acceptance criteria

- The **Gives Toxin Identification** flag, or its **Open to everyone** switch ([SPEC-55](../../SPEC-55-game-settings.md)), and the substance's role are checked server-side on every identification.
- Ingredients, toxins and drugs show the fields of [WEBFORM-20](WEBFORM-20-identify-substance.md); cost, rarity, recipe and copies are never sent.
- Unknown, malformed, and wrong-category labels have distinct recoverable states and clear stale results.
- Identification is a fictional game-information function and does not present itself as real-world toxicology advice.
- Provide retry and the CROSSCUT-01 still-image or keyboard-wedge fallback (the **Scanner input** field; cards print no readable code); validate QR payloads server-side.
