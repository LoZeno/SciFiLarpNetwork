# Manager tab: Character conditions

**Legacy entry:** `HolonetManager` → “Infezioni” (`HolonetWinControls\Infezioni\ControlInfezioni`, `CreaInfezione`, `AggiungiInfezione`; data access in `CommonBusiness\Infezioni\InfezioniManager`).

## Observed legacy behavior

- The tab listed characters in pages of 50, with a name search, and showed the conditions (“infezioni”) of the selected character.
- A condition had a required name (up to 20 characters) and a required description. Conditions could be created but never edited or deleted. The create dialog listed the existing conditions.
- The assign dialog listed every condition, showed the selected condition's description, and asked for confirmation. Assigning a condition the character already had was silently ignored.
- Removing an assignment asked for confirmation. Nothing recorded who removed it or when.
- A separate table mapped enzyme codes to conditions. The codes were entered directly in the database, never in the manager; only the manual medical analysis page ([WEBFORM-06](../webforms/WEBFORM-06-manual-medical-analysis.md)) read them.

## Product model

### Conditions

- A condition has a generated identifier, a name, and a description.
- Condition names are required, are 1–64 characters after trimming, and are unique among all conditions, archived or not (case- and Unicode-normalization–insensitive).
- Descriptions are required, plain text, and up to 2,000 characters after trimming. Names and descriptions are user content and are not translated.
- Conditions can be created, edited, archived, and unarchived. Nothing is deleted.

### Assignments

- An assignment links one condition to one character. A character has each condition at most once.
- Assigning and removing are separate commands on the character stream (`CharacterConditionAssigned`, `CharacterConditionRemoved`). The event metadata records who made the change and when.
- An archived condition cannot be assigned. Conditions assigned before they were archived stay assigned and are shown as archived.
- Assigning a condition the character already has is rejected. Removing a condition the character does not have is rejected.
- Removing an assignment keeps the condition and the event history.
- Conditions can be assigned to and removed from characters of any status, archived or not, like skills ([MANAGER-12](MANAGER-12-character-skills.md)).
- Every assignment change is checked against the character's version; a stale change is rejected.

### Sample codes

[WEBFORM-06](../webforms/WEBFORM-06-manual-medical-analysis.md) defines the sample codes (the legacy enzyme codes) and added them to this catalog.

- A condition has zero or more codes of 3–16 letters and digits, stored in upper case. A code belongs to one condition only, archived ones included.
- Administrators add and remove codes in the condition editor of the **Condition catalog** dialog; they are saved with the condition. A code typed but not yet added is saved too.
- The catalog lists the codes of the selected condition, for readers too.
- A malformed code is refused with `errors.invalidSampleCode`, and a code of another condition with `errors.sampleCodeAlreadyUsed`, which names that condition.

## Decisions

Approved by the user on 2026-12-04.

| # | Choice | Decision |
|--:|---|---|
| 1 | Condition fields | Name 1–64 characters, unique, case-insensitive, archived ones count. Description required, up to 2,000 characters, plain text. |
| 2 | Catalog lifecycle | Create, edit, archive, and unarchive. No delete. |
| 3 | Where assignments live | `CharacterConditionAssigned` and `CharacterConditionRemoved` events on the character stream; the event metadata records who and when. |
| 4 | Assign rules | Archived conditions cannot be assigned; existing assignments stay. A duplicate is rejected with `errors.conditionAlreadyAssigned`. |
| 5 | Remove rules | Removing a condition the character does not have is rejected with `errors.conditionNotAssigned`. The condition and its history stay. |
| 6 | Character status | Any character, archived or not. |
| 7 | Screen | A separate **Conditions** screen: the character list (search, 50 per page) on the left; the selected character's conditions with name, description, and date assigned on the right. Buttons: **Assign…**, **Remove** (with confirmation), **Condition catalog…**. |
| 8 | Assign dialog | Lists conditions that are not archived, shows the selected condition's description, and asks for confirmation. |
| 9 | Catalog dialog | List with a show-archived option, plus New, Edit, Archive, and Unarchive (archiving asks for confirmation). |
| 10 | Roles | Readers can view; only administrators can change anything. |
| 11 | Concurrency | Every change is checked against the version; a stale change gets `errors.staleVersion`. |
| 12 | Error codes | Reuse `errors.invalidName`, `errors.nameAlreadyUsed`, and `errors.staleVersion`. New: `errors.conditionArchived`, `errors.conditionAlreadyAssigned`, `errors.conditionNotAssigned`, `errors.invalidConditionDescription`, and `errors.unknownCondition` for a condition that does not exist (approved separately on 2026-12-04). |
| 13 | Words | English “Conditions”, Italian “Condizioni”. |
| 14 | Sample codes | Zero or more per condition, by the rules of WEBFORM-06 (approved on 2026-12-18). |
| 15 | Character card and web client | No change. |

## Acceptance criteria

- Administrators can find a character and view the character's current assigned conditions and their descriptions.
- The catalog distinguishes reusable condition definitions from a character's assignment and records assignment/removal in the event history.
- Authorized administrators can create a condition and assign an existing condition to a selected character; invalid or duplicate assignments are rejected clearly.
- Removing an assignment requires confirmation, records who removed it and when, and preserves the condition definition and history.
- Character paging/search and condition detail refresh consistently after an assignment change.

## Verification

- xUnit tests cover name and description rules, uniqueness, archiving and unarchiving, assigning and removing, duplicate and missing assignments, archived conditions, authorization, event emission, and concurrency conflicts.
- API tests verify discovery links and actions for readers and administrators, validation and conflict errors, and that readers cannot change anything.
- Management-client tests cover character search and paging, the conditions list, the assign dialog, the remove confirmation, the catalog dialog, and error display.
