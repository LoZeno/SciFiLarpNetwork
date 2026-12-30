# Cross-cutting specification: Hacking and encryption interaction rules update

> **Changed by [SPEC-73](SPEC-73-encryption-effort.md) (2026-12-30):** the number of keys, the length of a request and the keystroke cap change, the “Input too fast” cue goes, and a game can be continued. Where the two differ, SPEC-73 holds.

> **Changed on 2026-12-26 (Phase G grooming, approved by the user):** this row also changes the show-only encryption minigame. It no longer hides keys to find: it counts keys, at the keystroke cap, for a time set in the Game settings. The helper chooses the level to give.

## Purpose and prerequisites

Update the reusable theatrical hacking component and the local demonstration page delivered by [CROSSCUT-02](CROSSCUT-02-cinematic-hacking.md) to the rules in [SPEC-26](SPEC-26-hacking-game-settings.md), and change the encryption minigame of the **Computer** screen ([WEBFORM-22](legacy-features/webforms/WEBFORM-22-computer-console.md)). CROSSCUT-02 stays the reference for the safety boundary, the inert code display, focus, accessibility, and localization. Where this specification and CROSSCUT-02 or WEBFORM-22 disagree, this specification governs.

Implement this after SPEC-26 and before [SPEC-27](SPEC-27-hacking-plugs.md) and [CROSSCUT-03](CROSSCUT-03-server-authoritative-hacking-challenges.md). The hacking part changes the frontend only. The encryption part also changes the backend's encryption requests. The component stays callback-driven and decides no authorization, difficulty, success, or consequence.

## Component changes

- **Any number of penalty characters.** Remove the requirement that a progress update has exactly four distinct penalty characters. Accept zero or more distinct, printable characters. The component never renders them outside the demo-only view.
- **Keystroke cap.** The challenge view carries `maxKeystrokesPerSecond`. The component does not forward a key to the attempt callback, and does not advance the inert code stream, when the key would exceed the cap. Keyboard and keypad input are limited the same way, and held-key repeats are still ignored. A short, localized, accessible cue (“Input too fast”, Italian “Digitazione troppo veloce”) is shown while keys are being dropped.
- **The cue is only for keys the component drops itself.** Keys the server throttles, for example after an outage, are kept and sent again by the challenge screen ([SPEC-64](SPEC-64-hacking-challenge-screen.md)). The component is not told and shows nothing. The server remains the authority on the cap.
- **Rotation after every attempt.** The target and penalty characters change after every accepted attempt.
- **Duration.** The component is given the seconds left and counts down from there. It never compares a deadline with the device's clock, because venue devices may not match the server, and it does not assume 60 seconds.
- **Guarantee plugs.** A challenge that the server resolves as an immediate success shows “ACCESS GRANTED” at once, with no typing and no sequence before it.
- **No hint in production.** The hint mode is dropped: every key has the same chance, so a hint helps nobody, and the on-screen keypad already gives players who cannot type a way to play. The hint control stays on the demonstration page only, as a testing aid, and is cleared after every accepted attempt.

## Encryption minigame

Approved with the user on 2026-12-26. It stays strictly for show: there is no random element, no timer, no deadline and no failure.

### Choosing the level

- Before the game, the helper chooses the level to give, from 1 to their own encryption level (WEBFORM-22). Their own level is preselected. Each choice shows its shortest time, for example “Level 4, at least 2 min” (Italian “Livello 4, almeno 2 min”).
- **Approve it myself** offers the same choice.
- The approval carries the chosen level. The server refuses one above the helper's own level or below 1 with `errors.encryptionLevelNotAllowed`: “You can't give that level.” (Italian “Non puoi assegnare quel livello.”), and records the chosen level on the request.
- The rest of WEBFORM-08 and WEBFORM-33 stays: the owner sees what the level changes and confirms, and lowering a personal file, or a level with no effect, needs that confirmation.

### Playing

- The number of keys is the SPEC-26 `encryptionKeys` for the chosen level: 90 keys for each level with the default settings.
- Every accepted key counts, whichever it is. A held key counts once.
- The keystroke cap applies, with the same cue. The last key counts only when the set time has passed since the first one, so each level takes at least that time, also for a player who types at the cap from the start.
- The progress bar fills in proportion to the keys pressed and is full when the number is reached.
- The keypad works the same way.
- The server sends the cap and the seconds per level with the opened request. A change to the settings during a game does not change that game.
- The Hacking section of the Game settings (`gameSettings.hackingHint`) says that the encryption game uses its values, and that the hacking values wait for CROSSCUT-03.
- The server does not check the keys or the time, because the game decides nothing. Leaving the panel stops the game and gives nothing.
- When the keys are pressed, the client sends the approval by the WEBFORM-22 rules, with **ENCRYPTED**, **Try again** and the refusals as before.

### How long a request lasts

- A request still lasts 5 minutes when it is made and after it is approved.
- Opening it on the Computer screen, or choosing **Approve it myself**, gives it 5 minutes plus the time the keys of the helper's own level take at a slow pace, once. The slow pace is 1.5 keys per second, or half the keystroke cap when that is less. With the default settings that is twice the shortest time, so a level 4 helper gets 9 minutes. With a cap of 20 the same helper has 2,400 keys and gets 31 minutes 40 seconds. So a slow typist at a high level never loses the request during the game, whatever the cap.

## Demonstration page

The page stays unlinked and direct-route-only (`/theatrical-hacking-test`), local-only, and unable to grant access or call the backend.

- Inputs: difficulty (whole number from 1, no maximum), effective hacking level (decimal from 1, no maximum), number of penalty characters (default 0), keystroke cap (default 3), and the four formula settings of SPEC-26 with their defaults (hits base, hits per difficulty, duration base seconds, duration seconds per level).
- The “minimum hits” input of CROSSCUT-02 is removed.
- The page computes required hits and duration with the SPEC-26 formulas, using the published test vectors in its tests. A level below 1 does not start a challenge and shows a localized message.
- The target and penalty characters rotate after every keystroke. Penalty characters and the hint control are shown only on this page, as before.
- The page enforces the keystroke cap in its local simulation.

## Decided when it was built

- The keystroke cap counts the keys accepted in the last 1,000 milliseconds, by the browser's own running clock. A key over the cap is dropped, and the cue stays for one second after the last dropped key.
- The last key of an encryption, pressed before the shortest time is over, is dropped with the same cue. The player presses it again.
- **Approve it myself** opens the request by the same action as a helper, so the choice of the level, the settings and the longer time come from one place.
- The longer time is given once to each helper, counted from when they open the request. So a second helper who opens it late still has time for their own game. A helper who opens it again gets more time only when their game has become longer, by a higher level or changed settings. An opening never shortens the time.
- The refusal `errors.encryptionLevelNotAllowed` answers 403. A repeat of an approval that was accepted is answered first, whatever the helper's level is by then.
- The keypad stays on while the answer to an attempt is awaited, as the keyboard does.
- The demonstration page draws its keys from the 32 letters and digits, so it has at most 31 penalty characters however many are asked for. The component itself has no limit.

## Acceptance criteria

- The component accepts challenge views and results with zero, one, or many penalty characters, and rejects duplicate or non-printable penalty characters.
- Input faster than the cap is dropped without calling the attempt callback, advancing the code stream, or changing progress, and the cue is announced to assistive technology.
- The attempt callback has no throttled result, and progress that comes late shows neither the cue nor an error.
- Hints, penalty lists, and demo controls are absent from the reusable production presentation.
- A device clock ahead of or behind the server does not change the time shown, with a test for each.
- The demonstration page's formulas match the SPEC-26 test vectors, a level below 1 cannot start, and difficulty, level, penalties, and cap have no upper limit in the code.
- A level 1 encryption needs 90 accepted keys with the default settings and a level 4 one 360. Half the keys fill half the bar. The bar is full only at the last key.
- Keys faster than the cap do not count in the encryption game, and the last key waits for the set time, so level 1 cannot end before 30 seconds after the first key, with a test that types faster.
- A level 4 helper can give level 2; a request for level 5 is refused with `errors.encryptionLevelNotAllowed`, with API tests for a helper and for **Approve it myself**.
- A changed cap or time in the Game settings applies to the next game and not to one already running.
- An opened request outlives a game played at half the cap, at the helper's highest level, with an API test at level 10. With a cap of 20, it outlives a level 4 game played at 3 keys per second, with an API test.
- The apostrophe handling, focus behavior, keypad, timer, accessibility, localization, and inert-code requirements of CROSSCUT-02 still pass.

## Verification

- Update the existing component, demonstration page and Computer screen tests. Replace the tests that assume exactly four penalties, a 60-second duration, penalty rotation only on progress changes, the minimum-hits input, and one hidden key per encryption level.
- Add tests for the keystroke cap (keyboard and keypad), the “Input too fast” cue, any number of penalties, rotation, the formula test vectors, the level-below-1 refusal, the level choice, the key count, the progress bar and the longer request.
- Update the Storybook stories of the encryption request and the Computer screen ([SPEC-52](SPEC-52-storybook.md)). Browser stories use a small number of keys, so they stay fast.
- Keep the TypeScript coverage gate, localized strings in English and Italian, and all existing accessibility checks.
