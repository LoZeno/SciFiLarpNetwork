# SPEC-51: Talent prerequisites, species, and character types

## Purpose and scope

Talents get optional prerequisites, and the number of talents a character can have comes from its species and character type instead of the fixed limit of 5 in [MANAGER-12](legacy-features/manager-tabs/MANAGER-12-character-skills.md). Species and character types stop being free text: they become administrator-defined lists with a talent limit and a baseline talent.

It covers the backend and the Management application. The player web client and the printed character card do not show talent prerequisites, limits, or baseline talents; the card lists baseline talents among the character's talents, unmarked (decided 2026-12-08).

Requested by the user on 2026-12-08, during a backlog grooming session. It closes the "Future work" of MANAGER-12.

## Dependencies

- Talents, skills, and game flags of [MANAGER-02](legacy-features/manager-tabs/MANAGER-02-skills.md); characters of [MANAGER-01](legacy-features/manager-tabs/MANAGER-01-players-characters.md); talent picks and skill purchases of MANAGER-12.
- Development databases may be recreated for this change ([SPEC-08](SPEC-08-event-sourced-domain.md), pre-release rule). Existing free-text species and types are not converted.

## Product model

Approved with the user on 2026-12-08.

### Species and character types

- **Species** (Italian **Specie**) and **character types** (Italian **Tipi di personaggio**) are two separate lists with the same rules. "Character type" is always written in full, to keep it apart from the player type, the stat type, and PC/NPC ([SPEC-48](SPEC-48-character-networks-inboxes.md)).
- Each entry has a generated identifier, a name, an optional **talent limit**, and an optional **baseline talent**.
- Names are required, are 1–64 characters after trimming, and are unique within their list (case- and Unicode-normalization–insensitive). They are user content and are not translated.
- The talent limit is blank (no limit) or a whole number from 0 to 99.
- The baseline talent is any talent, chosen from those not archived. A talent archived later stays the baseline talent.
- Entries can be archived and unarchived. Nothing is deleted. Archived entries stay on their characters and are not offered for new selection.

### Characters

- A character's species and character type are each optional and refer to one entry of their list, replacing the MANAGER-01 free text.
- In the character dialog, each field is a text box that suggests matching, not archived entries while typing. Typing the name of an existing entry selects it. Typing a new name creates the entry when the character is saved, with no talent limit and no baseline talent. Typing the name of an archived entry is rejected with a clear error.

### Talent limit

- The character's talent limit is the character type's talent limit when it has one; otherwise the species' talent limit; otherwise there is no limit.
- With a limit, the character can have at most that many counted talents plus its extra talents (below).
- Counted talents are the picked talents that are not baseline talents of the character. A picked talent archived later still counts, as before.

### Baseline talents

- When a species or character type is picked for a character, the character stores that entry's current baseline talent, when set: at most one from its species and one from its character type.
- Later edits to a species or character type never change the baseline talents of existing characters (decided 2026-12-08).
- Changing a character's species or character type replaces the stored baseline talent from it with the new entry's current one.
- **Update baseline talents** in the character skills window replaces the stored baseline talents with the current ones of the character's species and character type. It shows only when one differs, and the window marks each out-of-date baseline talent with the current one (for example "Species now gives: Piloting").
- Baseline talents never count against the talent limit, need no talent prerequisites, and cannot be removed by hand. Skills can be bought through them like any talent.
- A picked talent that is also a baseline talent of the character does not count against the limit.

### Extra talents

- A new game flag, **Gives Extra Talent** (Italian **Concede attitudine extra**), in a new **Talents** area of the MANAGER-02 game flags.
- Each owned skill with the flag gives one extra talent; each additional purchase of a multi-purchase skill gives one more.

### Talent prerequisites

- A talent can have three optional prerequisites; a character must meet every one that is set:
  - **Species**: a list of species; the character's species must be one of them.
  - **Character type**: a list of character types; the character's character type must be one of them.
  - **Talents**: requirement groups, with the same rules as skill prerequisites in MANAGER-02. The character meets a group when it has at least one talent of the group, picked or baseline.
- A character with no species or no character type does not meet a species or character-type prerequisite.
- Validation rejects empty groups, a talent requiring itself, the same talent twice in one group, unknown entries, and any requirement loop between talents. A prerequisite may be an archived talent, species, or character type; the talent dialog shows a warning for it.

### Rules on the character

These extend the MANAGER-12 rules. Talents and skills are still saved together, and every rule is checked on the list being saved, so a talent and its prerequisite talent can be picked in the same save.

- A talent can be picked only when the character meets its prerequisites.
- A talent cannot be removed while another of the character's talents needs it, that is, while removing it leaves one of that talent's requirement groups with no talent of the character. The error lists the dependent talents.
- Picking a talent, removing a skill with Gives Extra Talent, or lowering its purchase count is rejected when the counted talents would exceed the limit.
- Changing a character's species or character type, or updating its baseline talents, is rejected when:
  - a skill is bought through a baseline talent the character would lose; or
  - one of the character's talents would no longer meet its prerequisites.
  The error lists the skills or talents in the way.
- Changing a character's species or character type to one with a lower talent limit is allowed. When the counted talents exceed the new limit, the skills window shows a warning and no talent can be picked until the character is back within the limit.

### Catalog changes after a pick

Later catalog changes never remove a talent or a purchase, as in MANAGER-12:

- A talent's changed prerequisites, or a lowered talent limit on a species or character type, keep the characters' talents. Characters over the limit get the warning above.
- Changing or clearing the baseline talent of a species or character type is always allowed; existing characters keep theirs until updated.
- Removing Gives Extra Talent from a skill keeps the characters' talents; characters over the limit get the warning above.

### Management application

- A new **Species and character types** screen (Italian **Specie e tipi di personaggio**) shows the two lists side by side, each with New, Edit, Archive or Unarchive with confirmation, and a show-archived option. The New and Edit dialogs hold the name, the talent limit, and the baseline talent. Readers see everything and change nothing.
- The talent dialog of MANAGER-02 gains the three prerequisites: species and character types as lists of existing entries, and talent groups edited like skill prerequisite groups.
- The skill dialog offers Gives Extra Talent with the other game flags.
- The character skills window shows the baseline talents, marked as such and not removable, the out-of-date marks and **Update baseline talents**, and the limit as "Talents: {counted} of {limit}" with "no limit" when there is none. The fixed limit of 5 and its texts are removed.

Details approved with the user on 2026-12-08, while implementing:

- The screen goes right after **Talents** in the navigation. The character dialog labels the field **Character type** (Italian **Tipo di personaggio**).
- The character dialog lists, under a refused save's error, the skills or talents the server names.
- The talent dialog offers species and character types that are not archived; archived ones already set stay, with a warning. The skills window's talent picker lists every talent that is not archived, and the server rejects unmet prerequisites, naming the talents.
- Out-of-date baseline talents are listed at the top of the talent list, one line per source: "Species now gives: X" or "Species now gives no baseline talent", and the same for the character type. **Update baseline talents** changes only the window's list; **Save** stores it.
- The limit reads "Talents: {counted} of {limit with extra talents}", with the line "Includes N extra talents from skills" when there are any. Over the limit, the warning reads "This character has more talents than its limit. Remove talents before picking new ones."
- Players, characters, and the character skills resource link to both lists, so the Management application follows links instead of building addresses.

### Storage

- Species and character types are their own event streams. Characters store their identifiers and their baseline talents.
- A character save that creates a species or character type writes it in the same commit.

## Acceptance criteria

- Administrators can create, edit, archive, and unarchive species and character types with their talent limit and baseline talent, and pick or type them in the character dialog.
- Administrators can set talent prerequisites, and Gives Extra Talent on skills.
- The talent limit, baseline talents, extra talents, talent prerequisites, and every block above are enforced by the backend, with clear English and Italian errors.
- No fixed talent limit remains in the backend, the Management application, or the texts.
- Every change is an authorized, validated, auditable event-sourced command with optimistic concurrency.

## Verification

- xUnit tests cover species and character-type names, archiving, the limit order (character type, then species, then none), baseline talents copied at selection and kept after catalog edits, updating baseline talents, extra talents per purchase, talent prerequisites with groups and loops, every block on the character and on catalog changes, creating entries from the character dialog, authorization, and concurrency conflicts.
- API tests verify discovery, the new resources and actions for readers and administrators, and validation errors.
- Management-client tests cover the new screen and dialogs, the character dialog suggestions, the talent prerequisites, the skill flag, the skills window limit text, baseline talents, the out-of-date marks, Update baseline talents, and the over-limit warning, in English and Italian.
