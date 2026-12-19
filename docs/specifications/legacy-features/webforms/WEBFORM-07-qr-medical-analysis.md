# Web feature: QR sample medical analysis

**Legacy route:** `AnalisiMedica\NewAnalisiMedica.aspx`.

## Observed behavior

Requires the medical-analysis skill (legacy ID 3). Scans a QR GUID for a character/sample, shows a 30-second in-game processing state, then lists that character's conditions or reports an unknown/non-blood sample. Includes a reset-to-scan action.

## Decisions

The decisions of [WEBFORM-06](WEBFORM-06-manual-medical-analysis.md) (approved 2026-12-18) apply. This row adds the scan to the one **Medical analysis** screen:

- Scanning a character's card QR code ([MANAGER-13](../manager-tabs/MANAGER-13-character-cards.md)) analyses a blood sample of that character.
  - The result lists the conditions the character had when the analysis started (WEBFORM-06) with name and description, or says the subject is healthy.
  - It never shows the character's name or other data.
- The character can have any status (Active, Retired or Dead) and can be archived, so a medic can examine a dead character: game masters assign conditions to characters of any status ([MANAGER-09](../manager-tabs/MANAGER-09-infections.md)). Only the current QR identifier counts.
- A sample code printed as a QR code, scanned or entered in **Scanner input**, is analysed as a typed sample code (WEBFORM-06). The server tells the two apart by length: a QR identifier has 32 hexadecimal digits, a sample code 3–16 letters and digits.
- Any other code, a replaced QR identifier included, answers “This is not a blood sample.” (Italian “Questo non è un campione di sangue.”). This is a normal result after the wait, not an error.
- A character card's code is printed only as a QR code, so it cannot be typed: **Type sample code** accepts only sample codes. Without a camera, a blood sample is read with the still-image or keyboard-wedge scanner fallback of [CROSSCUT-01](../../CROSSCUT-01-qr-capture.md).

## Acceptance criteria

- Authorized users can start a scan, cancel/reset it, and see an accessible processing state and result.
- The decoded opaque identifier is validated server-side and resolves only a character's current QR identifier, whatever the character's status, archived ones included, with API tests for a Dead character, an archived one, and a replaced identifier.
- A sample code that is scanned, or entered in **Scanner input**, gives the same result as a typed one, with an API test.
- Assigning or removing a condition during the wait leaves the running analysis's result unchanged, with an API test.
- Results distinguish a valid healthy sample, one or more configured conditions, invalid/non-sample identifiers, and unavailable data without exposing unrelated character records.
- Access is checked on every request; a crafted request cannot bypass the character skill/permission requirement.
- The scan works with camera permission denied/unavailable through the still-image or keyboard-wedge fallback of CROSSCUT-01 (a wedge scanner uses the **Scanner input** field; **Type sample code** accepts only sample codes) and allows restarting without stale results.
- Simulated delay is configurable and server-controlled; client timer completion alone cannot manufacture a successful result.

## Not yet approved by the user

Chosen during the review of the Phase F grooming (PR #103), after the user last approved the review changes. Each point names a rule stated above.

- A character of any status, archived ones included, can be analysed, and only the current QR identifier counts.
- A sample code that is scanned is analysed like a typed one.
- “This is not a blood sample.” is a normal result after the wait, not an error.
