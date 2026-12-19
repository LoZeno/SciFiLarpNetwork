# Web feature: Identify a substance or ingredient

**Legacy route:** `IdentificazioneSostanze\NewIdentificazioneSostanze.aspx`.

## Observed behavior

Requires the legacy identification skill (ID 1), scans a substance QR code, and displays metadata for substance types 0 or 1. Other categories are rejected with an explanatory message.

## Decisions

Approved with the user on 2026-12-18, during the backlog grooming before Phase F. The user also approved, on the same day, the changes marked “found in review” or “review round 12”. They apply to both substance identifications; [WEBFORM-21](WEBFORM-21-identify-toxin.md) refers here.

- There is one **Identify substance** screen. The roles it reads come from the character's game flags ([MANAGER-02](../manager-tabs/MANAGER-02-skills.md), [MANAGER-07](../manager-tabs/MANAGER-07-substances-ingredients.md)): **Gives Chemical Identification** reads ingredients and medicines; **Gives Toxin Identification** reads ingredients, toxins and drugs. This row builds the screen for the first flag; row 76 adds the second.
- The tile shows on home when the character has either flag, or when the flag's **Open to everyone** switch of [SPEC-55](../../SPEC-55-game-settings.md) is on; the server checks the flag or switch and the role on every request.
- It scans a substance card's QR code ([CROSSCUT-01](../../CROSSCUT-01-qr-capture.md)); without a camera, the card is read with the still-image or keyboard-wedge scanner fallback of CROSSCUT-01. Substance cards print only the QR code, so the code cannot be typed (found in review on 2026-12-18).
- It shows the substance's name, type, role, description, effect, use mode, efficacy, expiry and picture. Cost, rarity, recipe and copies are not shown: they are administrator data, and the recipe is the workbench's secret.
- The picture comes from a read-only player route that this row adds, by the same rule as item pictures in [WEBFORM-19](WEBFORM-19-identify-item.md) (found in review on 2026-12-18).
- A substance of a role the character cannot read answers `errors.substanceNotIdentifiable`: “You can't identify this substance.” (Italian “Non puoi identificare questa sostanza.”) and says nothing more. A card of another kind answers `errors.notASubstance`: “This is not a substance.” (Italian “Questa non è una sostanza.”). An unknown code answers `errors.codeNotRecognized` ([WEBFORM-17](WEBFORM-17-manual-datapad-reader.md)) (review round 31, 2026-12-19).
- A deactivated copy is still identified, with a **Used up** mark.
- Cards of an archived substance are identified as usual, because archiving only stops new cards (review round 12, 2026-12-18).

## Acceptance criteria

- The access flag, or its **Open to everyone** switch ([SPEC-55](../../SPEC-55-game-settings.md)), and the substance's role are checked server-side before each identification request.
- Readable substances show name, type, role, description, effect, use mode, efficacy, expiry and optional picture; cost, rarity, recipe and copies are never sent.
- A deactivated copy is still identified and shows a **Used up** mark.
- A card of an archived substance is identified as usual, with an API test.
- Unknown labels, invalid codes, and labels of unsupported categories produce distinct safe results without retaining details from a prior scan. The codes are `errors.codeNotRecognized`, `errors.notASubstance` and `errors.substanceNotIdentifiable`, with API tests (review round 31, 2026-12-19).
- Category membership and displayed fields are configured domain rules, not client-controlled filters.
- Retry and the CROSSCUT-01 still-image or keyboard-wedge fallback are available if camera access is denied or unavailable (the **Scanner input** field); cards print no readable code, so players are never asked to type one.
