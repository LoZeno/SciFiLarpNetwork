# SPEC-26: Hacking rules and game settings

> **Changed by [SPEC-73](SPEC-73-encryption-effort.md) (2026-12-30):** the time of an encryption also depends on what is protected, with four more settings, and typing over the keystroke cap counts as typing at the cap. Where the two differ, SPEC-73 holds.

> **Changed on 2026-12-26 (Phase G grooming, approved by the user):** the hacking level is 1 plus the improvements, level 0 targets open without a challenge, keys may travel in small groups, and the settings gain the encryption time and the switch that shows levels. The former open decisions are settled.

## Purpose and prerequisites

Define the rules that decide a simulated hacking challenge (required hits, duration, penalty characters, keystroke cap, the hacking level a challenge uses, and the cooldown after a failure), and the administrator-editable game settings that parameterize them. The settings are edited in the Avalonia management application and enforced by the backend.

Implement this after [SPEC-24](SPEC-24-event-store-runtime.md), [SPEC-25](SPEC-25-administrator-authentication-authorization.md), the management application foundation ([SPEC-06](SPEC-06-avalonia-management-app.md)), and [MANAGER-02](legacy-features/manager-tabs/MANAGER-02-skills.md), which supplies the hacking skill flags. It precedes [CROSSCUT-04](CROSSCUT-04-hacking-simulation-rules-update.md), [SPEC-27](SPEC-27-hacking-plugs.md), and [CROSSCUT-03](CROSSCUT-03-server-authoritative-hacking-challenges.md), which consume these rules. This specification does not create or resolve challenges.

The rationale, the legacy comparison, and the success-probability tables behind the default values are in [hacking-system-comparison.md](../references/hacking-system-comparison.md) and [old-hacking-system.md](../references/old-hacking-system.md).

This specification supersedes the required-hits formula (`minimumHits + baseHits(difficulty) − hackingLevel`), the fixed four penalty characters, the fixed 60-second duration, and the penalty/target rotation rules in CROSSCUT-02 and CROSSCUT-03. Those documents point here.

## Design intent

- The player's keystrokes decide the result. The player cannot know the target key, so each keystroke is a random event that the player produces. Typing speed matters, in the way a LARP fighter's own skill matters next to the character's combat skill. A character's hacking level lets the player attempt harder hacks, and the player's typing still counts.
- A cap on keystrokes per second prevents key smashing, in the same way LARP rules forbid weapon tapping.
- The reference rules system (the original Star Wars LARP rules) limits hacking level and difficulty to 4. That is the practical reference for the defaults. The code must not impose any maximum on hacking level, effective level, or difficulty.
- Rules systems that want levels above 4, or a harder hacking game with higher rewards, tune the settings in this specification, mainly the penalty characters, the keystroke cap, the duration, and the hit counts.

## Rules

### Levels and access

- A character's **hacking level** is 1 plus the number of its skills with **Improves Hacking** (each additional purchase of a multi-purchase skill counts), when it also owns a skill with **Access Hacking**. It is the same rule as the encryption level ([WEBFORM-22](legacy-features/webforms/WEBFORM-22-computer-console.md)). A first hacking skill should therefore carry only Access Hacking: with both flags it counts as level 2.
- A character without Access Hacking has no hacking level and cannot start a challenge, with or without a plug. It is refused with `errors.hackingNotAllowed`: “This character can't hack.” (Italian “Questo personaggio non può fare hacking.”).
- A challenge uses the **effective hacking level**: the hacking level plus any boost from a plug (SPEC-27). Effective level may be fractional (at most two decimal places) and has no maximum.
- **Difficulty** is a whole number of at least 1 and has no maximum. The consuming feature owns each target's difficulty.
- A target at level 0 is not protected: it opens without a challenge, like plain text. The exceptions are the features whose bonus also applies at level 0: a network through a bridge ([SPEC-50](SPEC-50-remote-hacking-bridges.md)) and planting a story ([SPEC-56](SPEC-56-planting-fake-news.md)).
- Tracking a hacker ([SPEC-70](SPEC-70-breach-alerts-and-tracking.md)) uses the same formulas with the character's cybersecurity level (1 plus its **Improves Cybersecurity** skills, with **Access Cybersecurity**) in place of the hacking level.

### What a hacker sees of a level

- A folder, file, message, inbox, Storage, network or datapad with a level of 1 or more shows a padlock, without the number.
- The setting **Show levels to hackers** (`showLevelsToHackers`, Italian: **Mostra i livelli agli hacker**), off by default, adds the number everywhere at once.
- Starting a challenge still hints at the level, through the hits needed. This is accepted.
- The levels a character can choose when encrypting an open datapad item also hint at its level, because only higher ones are offered ([SPEC-67](SPEC-67-datapad-encryption.md)). This is accepted too: the item is already open for them.
- Owners always see the levels of their own things, and game masters see every level.

### Required hits

`requiredHits = max(1, requiredHitsBase + requiredHitsPerDifficulty × difficulty)`

The hacking level does not change the number of hits. Difficulty does.

### Duration

`durationSeconds = min(3600, round(durationBaseSeconds + durationSecondsPerLevel × effectiveLevel))`

The hacking level changes the time available. The 3600-second ceiling is a fixed safeguard against unbounded levels, not a setting.

### Penalty characters

- The setting `penaltyCharacterCount` is the number of penalty characters, `N`. The default is 0, which means no penalties.
- The N penalty characters are distinct from each other and from the target, and are drawn from the challenge alphabet. N is at most the alphabet size minus one.
- Pressing a penalty character reduces progress by one, clamped at zero. When progress is zero, a penalty has no effect.
- Penalties raise the difficulty of hacking for every level. Rules systems use them to make hacking harder in return for higher rewards.

### Target and penalty rotation

- After every accepted attempt, whether it was a hit, a penalty, or an ordinary key, the server draws a new target character and new penalty characters from a cryptographically secure random source.
- With this rule each key has a fixed chance of being the target, and no key-elimination strategy is better than another. Without it, a player could cycle through the keys without repeating any and find the target in at most 36 attempts.

### Keystroke cap

- The setting `maxKeystrokesPerSecond` is the maximum number of attempts the server accepts per second for one challenge. The default is 3.
- The accepted keys never exceed the cap over the time of the challenge. Keys may reach the server in small groups, so the server may accept up to 10 seconds' worth of keys at once after a gap ([CROSSCUT-03](CROSSCUT-03-server-authoritative-hacking-challenges.md)); the client keeps the pace key by key.
- A throttled attempt has no effect until it is sent again and accepted: it does not hit, does not penalize, and does not trigger cooldowns or other consequences. It is not an error, and the player is told nothing: the answer gives the number of the next key, and the client sends the rest again (CROSSCUT-03).
- The cap is a game rule and is separate from the request-flood protection that bounds abusive traffic. Flood protection stays above the cap and does not depend on it.

### Encryption time

`encryptionKeys = max(1, maxKeystrokesPerSecond × encryptionSecondsPerLevel × encryptionLevel)`

- The encryption minigame is for show only: any key counts, and it cannot fail. Its keys take at least `encryptionSecondsPerLevel` seconds for each level when typed at the cap, because the last key waits for that time. A higher cap means more keys, so the game takes longer for everyone who types slower than the cap. [CROSSCUT-04](CROSSCUT-04-hacking-simulation-rules-update.md) builds it.

| Encryption level | Keys | Shortest time |
|---|---|---|
| 1 | 90 | 30 s |
| 2 | 180 | 1 min |
| 3 | 270 | 1 min 30 s |
| 4 | 360 | 2 min |

### Cooldown after a failure

Approved with the user on 2026-12-02.

`cooldownSeconds = cooldownSecondsPerDifficulty × difficulty`

- After a challenge ends in failure or expiry, the same character cannot start a new challenge on the same target until `cooldownSeconds` have passed since the challenge ended. The difficulty is the one copied into the failed challenge's initiation event.
- The target is the exact thing the challenge was started on (for example a network, an inbox, a Storage, a message, a datapad, a folder or file, or a news story), as named by the consuming feature. Other characters are not blocked, and the same character can still challenge other targets.
- Giving up, leaving the game, losing the connection until the time is over, and the end of the session all count as a failure.
- A success sets no cooldown. A challenge that is refused before it starts (for example a character that cannot hack, a rejected plug, or a target still in cooldown) sets no cooldown and does not extend one.
- 0 turns the cooldown off. A target in cooldown is refused with a stable, localized error that gives the time left.
- The cooldown uses the setting copied into the failed challenge's initiation event, so editing the setting never changes a cooldown already running.

## Game settings

| Setting | Default | Validation |
|---|---|---|
| Penalty characters (`penaltyCharacterCount`) | 0 | Whole number from 0 to the alphabet size minus one. |
| Keystroke cap (`maxKeystrokesPerSecond`) | 3 | Whole number from 1 to 20. |
| Hits base (`requiredHitsBase`) | 4 | Whole number from 0 to 50. |
| Hits per difficulty level (`requiredHitsPerDifficulty`) | 1 | Whole number from 0 to 20. The required hits for difficulty 1 must be at least 1. |
| Duration base seconds (`durationBaseSeconds`) | 44 | Whole number from 0 to 600. |
| Duration seconds per level (`durationSecondsPerLevel`) | 12 | Whole number from 0 to 120. The duration for effective level 1 must be at least 10 seconds. |
| Cooldown seconds per difficulty level (`cooldownSecondsPerDifficulty`) | 120 | Whole number from 0 to 900. 0 turns the cooldown off. |
| Encryption seconds per level (`encryptionSecondsPerLevel`) | 30 | Whole number from 0 to 300. |
| Show levels to hackers (`showLevelsToHackers`) | Off | On or off. |

Later rows add their own settings to the same section, each delivered with its specification:

| Specification | Settings |
|---|---|
| [SPEC-70](SPEC-70-breach-alerts-and-tracking.md) | Alert interval, alert chance per level |
| [SPEC-56](SPEC-56-planting-fake-news.md) | Minimum planting level, planting bonus, life of a planted story |
| [SPEC-50](SPEC-50-remote-hacking-bridges.md) | Remote difficulty bonus |

The numeric bounds are validation limits chosen to prevent nonsensical values. They can be revised without changing the rules.

Default results (the test vectors for both implementations):

| Difficulty | Required hits |
|---|---|
| 1 | 5 |
| 2 | 6 |
| 3 | 7 |
| 4 | 8 |
| 8 | 12 |
| 10 | 14 |

| Effective level | Duration |
|---|---|
| 1 | 56 s |
| 1.5 | 62 s |
| 2 | 68 s |
| 3 | 80 s |
| 4 | 92 s |
| 8 | 140 s |

| Difficulty of the failed challenge | Cooldown |
|---|---|
| 1 | 2 min |
| 2 | 4 min |
| 4 | 8 min (the legacy fixed cooldown) |
| 10 | 20 min |

The challenge alphabet is the one configured under CROSSCUT-03 (32 characters by default). The player can press 36 keys, so a random key is the target with a chance of 1 in 36.

## Settings lifecycle

- The settings are server-side game data. They are not the client-local `ManagementSettings` of the management application.
- Store them in one event-sourced settings stream with a fixed, deterministic stream identifier, following [SPEC-24](SPEC-24-event-store-runtime.md). When no event exists, the defaults above are in force. Do not require a bootstrap event.
- Every edit is an authorized, validated, auditable command that loads the stream with `FetchForWriting`, carries the expected version, and appends one event containing the complete new values. A stale edit is rejected with a conflict, never overwritten. “Restore defaults” is an edit that appends an event with the default values, so history is kept.
- Every challenge copies the settings in force, and the settings stream version, into its initiation event. Editing the settings never changes a challenge that has already started.
- Only administrators with write permission can change settings. Administrators with read permission can view them. The player client never reads or writes the settings. It receives only what a challenge returns (CROSSCUT-03), and, for an encryption, the keystroke cap and the seconds per level (CROSSCUT-04, [SPEC-67](SPEC-67-datapad-encryption.md)).

## Management application

- Add a **Hacking** section to the **Game settings** screen and settings store of [SPEC-55](SPEC-55-game-settings.md) (changed on 2026-12-18; before, this was a separate “Hacking settings” entry), visible to administrators who can read settings and editable only by administrators who can write.
- Show every setting with its label, default, and validation message. Provide “Restore defaults”, “Save”, and “Discard changes”. Confirm before saving changes and surface conflict, validation, and persistence errors clearly.
- Show a preview table of required hits and cooldown per difficulty, duration per effective level, and keys and shortest time per encryption level (1 to 8 by default) for the values being edited, including unsaved values. The backend computes the preview, so the client holds no copy of the rules.
- All text is localized in English and Italian ([SPEC-20](SPEC-20-language-and-localization.md)).

## API

- Expose the settings and the preview as typed MVC/Siren resources and actions with stable machine-readable errors, as defined by [SPEC-05](SPEC-05-aspnetcore-mvc-backend.md). Siren links are discoverability only. Every request is authenticated and authorized independently.
- Rule calculations (required hits, duration, cooldown, effective level, penalty count validation, keystroke cap) are pure, deterministic domain functions used by the settings preview and by challenge creation. The frontend demo implements the same formulas (CROSSCUT-04), and both implementations are verified against the same published test vectors.

### Decided when it was built

- Half a second in the duration is rounded up, so the backend and the web client (CROSSCUT-04) agree.
- A number outside its limits is refused with `errors.invalidHackingSetting`, a hits base and hits per difficulty of 0 together with `errors.noRequiredHits`, and less than 10 seconds for level 1 with `errors.hackingTimeTooShort`.
- The API lists the limits of each number, so the management application holds no copy of them.
- The preview is one table with a row for each number from 1 to 8, read as a difficulty, a hacking level or an encryption level. Readers see it too. While the values can't be used, it gives the reason instead.
- This row has no challenge yet. [CROSSCUT-03](CROSSCUT-03-server-authoritative-hacking-challenges.md) builds and tests what needs one: the refusal `errors.hackingNotAllowed` (its texts are ready), the cooldown on a target, the enforced keystroke cap and penalty characters, and the settings and version copied into a challenge. The new encryption time takes effect with [CROSSCUT-04](CROSSCUT-04-hacking-simulation-rules-update.md).
- Until then the section says that the game does not use the values yet (`gameSettings.hackingHint`). CROSSCUT-04 and CROSSCUT-03 change that text as they start to use them. Since CROSSCUT-04 it says that the encryption game uses the keystroke cap and the encryption time, and that the hacking values wait. Since CROSSCUT-03 the challenge values are in use too, and it says when a change applies. The challenge screen can show a level ([SPEC-64](SPEC-64-hacking-challenge-screen.md)), but the feature that names the target sends it, and only while **Show levels to hackers** is on. The first one is [SPEC-37](SPEC-37-datapad-hacking.md).

## Acceptance criteria

- The defaults are in force on a new installation with no settings event.
- Administrators can view and edit all nine settings in the management application. All changes are validated, authorized, auditable, and concurrency-safe.
- The calculations match the formulas and test vectors above, with no maximum on difficulty, level, or effective level (the duration ceiling excepted).
- A character with Access Hacking alone has hacking level 1, and one with two Improves Hacking skills but no Access Hacking cannot hack, with or without a plug, each with a test.
- After a failure or expiry, the same character is refused on the same target for the cooldown, proportional to the failed challenge's difficulty; other characters and other targets are not affected.
- Changing a setting never changes a challenge already in progress or a cooldown already running.
- The keystroke cap and penalty count are enforced by the server. Client-side behavior is a usability aid only.
- The management client, the backend API, and the English/Italian resources handle invalid input, stale edits, missing permissions, and persistence failures clearly.

## Verification

- xUnit tests cover each formula with the vectors above, boundary values, fractional levels, very high levels and difficulties, the duration ceiling, the cooldown (including 0, which turns it off), the refusal without Access Hacking, the encryption keys, and every validation rule.
- Tests cover authorization (read-only versus write), event emission, concurrency conflicts, restore-defaults history, and the immutability of a started challenge's copied settings.
- A test-only calculator of the exact success chance (a Markov chain over hits per keystroke, using a 1/36 hit chance and an N/36 penalty chance) verifies that the default settings keep the documented success table within one percentage point. It guards the tuning and is not a product feature.
- API tests verify discovery links and actions for readers and administrators, and that clients cannot supply settings to a challenge.
- Management-client tests cover viewing, editing, validation messages, restore defaults, the preview table, conflict handling, and read-only mode.

## Settled decisions

Settled with the user on 2026-12-26:

- The target and the penalty characters change after every accepted key.
- The default formulas and values (4 + difficulty hits, 44 + 12 × level seconds) and the bounds are approved. A later playtest that measures real typing speed may change the defaults; it does not block this row. Players who type more slowly than the cap have much lower chances (see the speed tables in the comparison document).
- The settings preview does not show an estimated chance of success.
