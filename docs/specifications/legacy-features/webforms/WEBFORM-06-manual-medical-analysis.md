# Web feature: Manual medical analysis

**Legacy route:** `AnalisiMedica\AnalisiMedica.aspx`.

## Observed behavior

Requires the legacy medical-analysis ability (skill ID 3), accepts a manually entered enzyme code, simulates a 30-second analysis, and displays the linked infection name/description or an unrecognized-enzyme result.

## Open design note

The legacy enzyme codes (a code mapped to one condition) were entered directly in the database. [MANAGER-09](../manager-tabs/MANAGER-09-infections.md) defines the condition catalog but not these sample codes, so this specification must define how sample codes are stored and administered before it is implemented.

## Legacy check

Analysed in the Holonet3 repository on 2026-12-18 (`AnalisiMedica\AnalisiMedica.aspx.cs`, `AnalisiMedica\NewAnalisiMedica.aspx.cs`): the manual page needed skill 3, looked the typed code up in the enzyme table (`EnzimaInfezione`), waited 30 seconds, and showed that one condition or “Impossibile identificare l'enzima.” The QR page scanned a character's card code as a blood sample, waited 30 seconds, and listed all that character's conditions, “healthy”, or “not blood”; it checked no skill.

## Decisions

Approved with the user on 2026-12-18, during the backlog grooming before Phase F. Everything here is approved, except the rules under **Not yet approved by the user**. These decisions apply to both medical analyses; [WEBFORM-07](WEBFORM-07-qr-medical-analysis.md) refers here.

- [MANAGER-02](../manager-tabs/MANAGER-02-skills.md) gets a new access flag, **Gives Medical Analysis** (Italian: **Consente analisi medica**), in a new **Medical analysis** area with no improvement flag. [SPEC-55](../../SPEC-55-game-settings.md) (row 74) adds it to the backend and the skill dialog; this row uses it. The flag can be waived by the **Open to everyone** setting of [SPEC-55](../../SPEC-55-game-settings.md).
- There is one **Medical analysis** screen, scan first, with **Type sample code** below. This row builds it with sample codes; row 78 adds the scan.
- **Sample codes** are short codes that game masters put on props, such as a vial labelled `XK42`. Each code points to one condition.
  - A condition has zero or more codes, edited in the **Condition catalog** dialog of [MANAGER-09](../manager-tabs/MANAGER-09-infections.md), which this row extends.
  - Codes are 3–16 letters and digits, unique across all conditions, and not case-sensitive.
  - An archived condition's codes still answer.
  - A malformed code is refused with `errors.invalidSampleCode`: “Use 3 to 16 letters and digits for a sample code.” (Italian “Usa da 3 a 16 lettere e cifre per il codice campione.”).
  - A code another condition has, archived ones included, is refused with `errors.sampleCodeAlreadyUsed`: “The condition {name} already has this code.” (Italian “La condizione {name} ha già questo codice.”).
  - Two saves of one code on two conditions at the same moment never both succeed.
- A known code shows its condition's name and description.
  - An unknown code answers “Sample not recognized.” (Italian “Campione non riconosciuto.”). This is a normal result after the wait, not an error.
- The wait time is the **Medical analysis** wait time of SPEC-55 (default 30 seconds).
  - The server starts the clock when the analysis starts and gives the result only after the time has passed; a client timer cannot hurry it.
  - Leaving the screen cancels the attempt.
- The result is fixed when the analysis starts, like the mix at a workbench ([WEBFORM-23](WEBFORM-23-biochemistry-lab.md)): it shows the conditions, names and descriptions of that moment, for a sample code and for a blood sample, and a change during the wait shows only in the next analysis.
  - The server still sends nothing of it before the wait ends.
  - Asking again for a completed analysis returns the same result until the character starts another one or the session ends.
- Starting an analysis carries a client request id, recognised before the running analysis and the limit of starts are checked.
  - A retry after a lost reply returns the same analysis, by the **Make** rule of [WEBFORM-23](WEBFORM-23-biochemistry-lab.md).
  - Every answer about a running analysis carries the seconds left, worked out by the server, and asking for the result too early returns them and changes nothing, as in WEBFORM-23.
- A character has one running analysis at a time: starting a new one, by code or by scan, cancels the old one.
  - A character can start at most 10 analyses a minute, so codes cannot be guessed by trying them all, even with the wait time at 0. Over the limit, the server answers `errors.tooManyAnalysisAttempts`: "Too many analyses. Wait a minute and try again." / "Troppe analisi. Attendi un minuto e riprova.".
- Asking for the result of a cancelled analysis answers `errors.analysisStopped`: “This analysis was stopped. Start it again.” (Italian “Questa analisi è stata interrotta. Avviala di nuovo.”), never “Sample not recognized.” This happens, for example, when the character starts another analysis on a second device.

## Acceptance criteria

- Authorized medical characters can type a sample code and receive an analysis result after a configurable in-game delay. Scanning comes with row 78 ([WEBFORM-07](WEBFORM-07-qr-medical-analysis.md)).
- Unauthorized users cannot invoke the analysis endpoint by bypassing the UI.
- Recognized and unrecognized codes produce distinct, understandable results; results are based on configured sample/catalog data, not client-supplied diagnosis text.
- The generic product supports configurable medical-condition names and descriptions and makes no real-world medical diagnosis claim.
- The manual sample-code path is kept beside the QR scan of WEBFORM-07, on one **Medical analysis** screen.
- Administrators add and remove sample codes in the MANAGER-09 **Condition catalog** dialog; codes are 3–16 letters and digits, unique across all conditions, and not case-sensitive, and an archived condition's codes still answer.
  - API tests cover a malformed code, a duplicate that differs only in case, a duplicate on an archived condition, and two simultaneous saves of one code on two conditions, where exactly one succeeds.
  - Management-client tests cover adding and removing codes, both refusals in English and Italian, and the read-only view for readers.
- The flag or its **Open to everyone** switch is checked on every request, and the result comes only after the server-controlled wait time. Changing the wait time during a running analysis leaves that analysis's wait unchanged, with a test.
- A new analysis cancels the character's running one, and an eleventh start within a minute is refused with `errors.tooManyAnalysisAttempts`, both with API tests, including a wait time of 0.
- Asking for the result of a cancelled analysis answers `errors.analysisStopped`, with an API test and a web client test of the text.
- Removing a condition's sample code, or editing the condition, during the wait leaves the running analysis's result unchanged; asking twice for a completed result gives the same answer; repeating a start with the same request id returns the same analysis and start time and uses up no start. Each has an API test.
- Asking for a result too early returns the seconds left and changes nothing, with an API test; a device clock ahead of or behind the server still asks on time, with web client tests.

## Not yet approved by the user

Chosen during the review of the Phase F grooming (PR #103), after the user last approved the review changes. Each point names a rule stated above.

- `errors.invalidSampleCode` and `errors.sampleCodeAlreadyUsed`, with their texts, and two saves of one code never both succeed.
- An unknown code is a normal result after the wait, not an error.
- Asking again for a completed analysis returns the same result until another one starts or the session ends.
- Starting an analysis carries a client request id, and answers carry the seconds left.
- `errors.analysisStopped` and its texts.
