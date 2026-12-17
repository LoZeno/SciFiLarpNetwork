# SPEC-51: Talent prerequisites, species, and character types

## Purpose and scope

Talents get optional prerequisites, and the number of talents a character can have comes from its character type instead of the fixed limit of 5 in [MANAGER-12](legacy-features/manager-tabs/MANAGER-12-character-skills.md). Species and character types stop being free text: they become administrator-defined lists. A species gives its characters baseline skills; a character type gives a talent limit and a baseline talent.

It covers the backend, the Management application, and the printed character card. The player web client does not show talent prerequisites, limits, baseline talents, or baseline skills. The card lists baseline talents among the character's talents, unmarked, and baseline skills under an extra talent named after the species (decided 2026-12-08).

Requested by the user on 2026-12-08, during a backlog grooming session. It closes the "Future work" of MANAGER-12. The species design was changed by the user on 2026-12-08, before the first implementation was merged: species gave a talent limit and a baseline talent, like character types, and now give baseline skills instead.

## Dependencies

- Talents, skills, and game flags of [MANAGER-02](legacy-features/manager-tabs/MANAGER-02-skills.md); characters of [MANAGER-01](legacy-features/manager-tabs/MANAGER-01-players-characters.md); talent picks and skill purchases of MANAGER-12; the character card of [MANAGER-13](legacy-features/manager-tabs/MANAGER-13-character-cards.md).
- Development databases may be recreated for this change ([SPEC-08](SPEC-08-event-sourced-domain.md), pre-release rule). Existing free-text species and types are not converted.

## Product model

Approved with the user on 2026-12-08.

### Species and character types

- **Species** (Italian **Specie**) and **character types** (Italian **Tipi di personaggio**) are two separate lists. "Character type" is always written in full, to keep it apart from the player type, the stat type, and PC/NPC ([SPEC-48](SPEC-48-character-networks-inboxes.md)).
- Each entry has a generated identifier and a name.
- A **species** also has **baseline skills**: a list of skills, each with a count. Each skill appears at most once. The count is 1 for a skill that is not multi-purchase, and from 1 to 99 for a multi-purchase skill. Skills are chosen from those not archived; a skill archived later stays. Likewise, a count above 1 kept after its skill stopped being multi-purchase may stay or be lowered when the species is edited, but not raised.
- A **character type** also has an optional **talent limit** and an optional **baseline talent**. The talent limit is blank (no limit) or a whole number from 0 to 99. The baseline talent is any talent, chosen from those not archived; a talent archived later stays.
- Names are required, are 1–64 characters after trimming, and are unique within their list (case- and Unicode-normalization–insensitive). They are user content and are not translated.
- Entries can be archived and unarchived. Nothing is deleted. Archived entries stay on their characters and are not offered for new selection.

### Characters

- A character's species and character type are each optional and refer to one entry of their list, replacing the MANAGER-01 free text.
- In the character dialog, each field is a text box that suggests matching, not archived entries while typing. Typing the name of an existing entry selects it. Typing a new name creates the entry when the character is saved, with no baseline skills, or with no talent limit and no baseline talent. Typing the name of an archived entry is rejected with a clear error.

### Talent limit

- The character's talent limit is its character type's talent limit. With no character type, or one with no limit, there is no limit.
- With a limit, the character can have at most that many counted talents plus its extra talents (below).
- Counted talents are the picked talents that are not the character's baseline talent. A picked talent archived later still counts, as before.

### Baseline talent

- When a character type is picked for a character, the character stores that entry's current baseline talent, when set.
- The baseline talent never counts against the talent limit, needs no talent prerequisites, and cannot be removed by hand. Skills can be bought through it like any talent.
- A picked talent that is also the character's baseline talent does not count against the limit.

### Baseline skills

- When a species is picked for a character, the character stores that entry's current baseline skills and counts.
- Baseline skills are given by the species, not bought through a talent. They cost no experience points, need no skill prerequisites, and cannot be removed by hand.
- They count as owned skills everywhere else: they meet other skills' prerequisites, and a baseline skill with Gives Extra Talent gives extra talents (below), one per count.
- The character can also buy a multi-purchase skill its species gives; the bought count adds to the baseline count. A skill that is not multi-purchase and is a baseline skill cannot be bought.

### Keeping baseline talents and skills up to date

- Later edits to a species or character type never change the baseline talent or skills of existing characters (decided 2026-12-08).
- Changing a character's species replaces its stored baseline skills with the new entry's current ones; changing its character type does the same for the baseline talent.
- **Update baseline talents and skills** in the character skills window replaces the stored baseline talent and skills with the current ones of the character's character type and species. It shows only when one differs, and the window marks what is out of date with the current value (for example "Character type now gives: Piloting" or "Species now gives: Logic, Nerve pinch ×2").

### Extra talents

- A new game flag, **Gives Extra Talent** (Italian **Concede attitudine extra**), in a new **Talents** area of the MANAGER-02 game flags.
- Each owned skill with the flag gives one extra talent; each additional purchase of a multi-purchase skill, or each additional baseline count, gives one more.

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
- Changing a character's species or character type, or updating its baseline talent and skills, is rejected when:
  - a skill is bought through a baseline talent the character would lose;
  - one of the character's talents would no longer meet its prerequisites;
  - one of the character's skills would no longer meet its prerequisites;
  - the character would lose extra talents and be over its limit; or
  - a bought skill that is not multi-purchase would also become a baseline skill.
  The error lists the skills or talents in the way.
- Changing a character's character type to one with a lower talent limit is allowed. So is a change that makes a picked talent stop being the baseline talent, so that it starts counting. When the counted talents exceed the new limit, the skills window shows a warning and no talent can be picked until the character is back within the limit.

### Catalog changes after a pick

Later catalog changes never remove a talent or a purchase, as in MANAGER-12:

- A talent's changed prerequisites, or a lowered talent limit on a character type, keep the characters' talents. Characters over the limit get the warning above.
- Changing the baseline skills of a species, or the baseline talent of a character type, is always allowed; existing characters keep theirs until updated.
- Removing Gives Extra Talent from a skill keeps the characters' talents; characters over the limit get the warning above.

### Character card

- The baseline talent is listed among the character's talents, unmarked, with the skills bought through it.
- Baseline skills are listed under an extra talent named after the character's species, as if the species were a talent. With no baseline skills, it is not listed. A multi-purchase skill the character also bought shows its baseline count under the species and its bought count under its talent.

### Management application

- A new **Species and character types** screen (Italian **Specie e tipi di personaggio**) shows the two lists side by side, each with New, Edit, Archive or Unarchive with confirmation, and a show-archived option. The species dialog holds the name and the baseline skills with their counts; the character type dialog holds the name, the talent limit, and the baseline talent. Readers see everything and change nothing.
- The talent dialog of MANAGER-02 gains the three prerequisites: species and character types as lists of existing entries, and talent groups edited like skill prerequisite groups.
- The skill dialog offers Gives Extra Talent with the other game flags.
- The character skills window shows the baseline talent and the baseline skills, marked as such and not removable, the out-of-date marks and **Update baseline talents and skills**, and the limit as "Talents: {counted} of {limit}" with "no limit" when there is none. The fixed limit of 5 and its texts are removed.

Details approved with the user on 2026-12-08, while implementing:

- The screen goes right after **Talents** in the navigation. The character dialog labels the field **Character type** (Italian **Tipo di personaggio**).
- The character dialog lists, under a refused save's error, the skills or talents the server names, each with the prerequisites it misses (added on 2026-12-17).
- The talent dialog offers species and character types that are not archived; archived ones already set stay, with a warning. The skills window's talent picker lists every talent that is not archived, and the server rejects unmet prerequisites, naming the talents.
- Out-of-date baseline values are listed at the top of the window, one line per source: "Character type now gives: X" or "Character type now gives no baseline talent", and "Species now gives: X, Y ×2" or "Species now gives no baseline skills". **Update baseline talents and skills** changes only the window's lists; **Save** stores them.
- The limit reads "Talents: {counted} of {limit with extra talents}", with the line "Includes N extra talents from skills" when there are any. Over the limit, the warning reads "This character has more talents than its limit. Remove talents before picking new ones."
- Players, characters, and the character skills resource link to both lists, so the Management application follows links instead of building addresses.
- The character's save sends back the species and character type entries it showed while their names are unchanged, so an entry renamed while the dialog is open is kept instead of creating a new entry with the old name. The server keeps the shown entry only when the typed name is a former name of it that no entry has now; a name of another entry picks that entry, and any other new name creates one.

### Storage

- Species and character types are their own event streams. Characters store their identifiers, their baseline talent, and their baseline skills.
- A character save that creates a species or character type writes it in the same commit.

## Acceptance criteria

- Administrators can create, edit, archive, and unarchive species with their baseline skills, and character types with their talent limit and baseline talent, and pick or type them in the character dialog.
- Administrators can set talent prerequisites, and Gives Extra Talent on skills.
- The talent limit, the baseline talent, baseline skills, extra talents, talent prerequisites, and every block above are enforced by the backend, with clear English and Italian errors.
- The character card lists baseline skills under the species name.
- No fixed talent limit remains in the backend, the Management application, or the texts.
- Every change is an authorized, validated, auditable event-sourced command with optimistic concurrency.

## Verification

- xUnit tests cover species and character-type names, archiving, baseline skill counts, the talent limit from the character type, the baseline talent and skills copied at selection and kept after catalog edits, updating them, baseline skills meeting skill prerequisites and giving extra talents, buying a multi-purchase baseline skill, extra talents per purchase, talent prerequisites with groups and loops, every block on the character and on catalog changes, creating entries from the character dialog, the card's species group, authorization, and concurrency conflicts.
- API tests verify discovery, the new resources and actions for readers and administrators, and validation errors.
- Management-client tests cover the new screen and both dialogs, the character dialog suggestions, the talent prerequisites, the skill flag, the skills window limit text, the baseline talent and skills, the out-of-date marks, Update baseline talents and skills, and the over-limit warning, in English and Italian.
