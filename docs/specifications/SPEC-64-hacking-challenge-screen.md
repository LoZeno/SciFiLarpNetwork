# SPEC-64: Hacking challenge screen

> **Changed by the user on 2026-12-27:** plugs have printed cards with a QR code ([SPEC-27](SPEC-27-hacking-plugs.md)), so a plug can be scanned as well as typed.

## Purpose and scope

The one screen part every hacking feature uses to play a challenge in the web client: the start panel with the optional plug, the live game, and its end. It connects the theatrical component of [CROSSCUT-02](CROSSCUT-02-cinematic-hacking.md) and [CROSSCUT-04](CROSSCUT-04-hacking-simulation-rules-update.md) to the server of [CROSSCUT-03](CROSSCUT-03-server-authoritative-hacking-challenges.md).

Split from CROSSCUT-03 with the user on 2026-12-26, during the backlog grooming before Phase G, because server and screen together were too big for one row.

This row adds no page of its own. Its first user is datapad hacking ([SPEC-37](SPEC-37-datapad-hacking.md)). In Storybook it is also seen on its own, with the fake API of [SPEC-52](SPEC-52-storybook.md).

## Product model

### Start panel

- It opens in front of the page and names the target the way the calling feature shows it, never with more than the player may know.
- When the target accepts plugs ([SPEC-27](SPEC-27-hacking-plugs.md)), it offers an optional plug. The player can give its code in three ways:
  - scan the QR code of the plug's card with the camera, using the shared scanner of [CROSSCUT-01](CROSSCUT-01-qr-capture.md);
  - type the code in the **Plug code** field (Italian: **Codice della spina**), in any case, with or without hyphens and spaces;
  - use a hardware scanner, which types the QR code into the same field.
- A scanned code fills the **Plug code** field and starts nothing, because a start can spend a use. The Enter that a hardware scanner may send starts nothing either. The player checks the field and presses **Start**, or clears it to go without a plug.
- Without a camera, or without permission to use it, typing and the hardware scanner still work.
- **Start** (Italian: **Avvia**) starts the challenge. **Cancel** closes the panel with no consequence.
- It does not show the difficulty, unless **Show levels to hackers** is on (SPEC-26).
- A refused plug keeps the panel open with its error, and the player can start without it.
- A target in cooldown shows “You can try again in {time}.” (Italian “Puoi riprovare tra {time}.”), counted down from the seconds the server gave, and **Start** comes back at the end.

### Playing

- The game shows the terminal, the progress bar with hits made and needed, the time left, and the keypad behind **Show accessible keypad**.
- Keys go to the server in numbered groups (CROSSCUT-03). The terminal reacts to each key at once; progress moves when the answer comes.
- When an answer is late, the game goes on and keeps the keys. After 3 seconds without one it says “Weak signal. Keep typing.” (Italian “Segnale debole. Continua a digitare.”).
- The same group is sent again until it is answered or the time is over. This is safe, because the server never plays a key twice. Keys the server did not take because of the cap, after a long outage, are kept and sent again too, with no message to the player.
- When the time is over, the game takes no more keys. It sends those still waiting, for up to 10 seconds (CROSSCUT-03), and then shows the end.
- **Give up** (Italian: **Rinuncia**) asks first, and says that it counts as a failure. Leaving the page asks the same question, by the unsaved text rules of [SPEC-58](SPEC-58-web-client-layout-and-navigation.md).
- After a browser reload, the page of the target offers to continue the running challenge.

### End

- Success shows “ACCESS GRANTED” (Italian “ACCESSO CONSENTITO”) and the calling feature goes on. A guarantee plug shows it at once.
- Failure shows “ACCESS DENIED” (Italian “ACCESSO NEGATO”) with the time until the next try.
- `errors.challengeTargetChanged` shows its text and a way back.
- A tracking challenge ([SPEC-70](SPEC-70-breach-alerts-and-tracking.md)) uses the same screen with its own titles and end texts.

## Decided when it was built

- Every character session links to the challenges with `urn:scifilarnetwork:rels:hacking-challenges`. The link has no entry in the navigation.
- The calling feature passes the target's level, and only when its server sent it because **Show levels to hackers** is on. The challenge resource never carries a level.
- **Give up** keeps the panel open and shows the end with the wait. Escape, a click beside the panel and leaving the page also give up, and then leave. When the page behind has unsaved text, leaving the page asks about that next; closing the panel does not, because the text stays.
- The question goes away by itself when the game ends while it is open. The time goes on behind it. The end then takes the focus.
- A start whose answer was lost is repeated as the same start. When the player changes the plug, the lost one is closed first; if it had started a challenge, the game goes on with that one. Leaving the panel closes it too, and gives up the challenge it had started, so none runs that the player never saw. That counts as a failure, with its cooldown.
- A start that is refused because a challenge already runs goes on with that challenge when it is for the same target.
- The offer to continue goes away while the panel is open. It is asked for again once the panel has gone and its last request is over, so it never offers a challenge that has ended. It also goes away when the time of the challenge is over.
- When the last key had already won, giving up changes nothing and the target is open. The page is told so when the panel has gone, also after the player has left. When no answer tells how the challenge ended, the page is told that instead.
- A panel opened again right after leaving starts nothing until the last one has finished, so the old one never ends the game of the new one. The offer to continue waits for it too. Both hold after a page change.
- When no answer tells how the challenge ended, 10 seconds after its time, the panel says so and offers to ask again.
- Screen readers are told at 30 and 10 seconds left, and when the time is over.
- After a refused plug, at the end of a cooldown, and after **Try again**, the focus goes to the **Plug code** field, so a hardware scanner never types into nothing. A player who is already using the form when the cooldown ends keeps the focus and what they typed.

## Acceptance criteria

- Every hacking feature uses this one part; none has a game screen of its own.
- With answers that take 2 seconds, a player typing at the cap gets as many keys counted as one with instant answers, with a test.
- A lost answer, a repeated group and a loss of connection of up to 5 seconds cost no hit and add none, also when they cross the end of the time, with a test for a slow answer, for a full 5-second outage in the middle, and for an outage that starts 1 second before the end.
- The time shown comes from the server's seconds left, with tests for a device clock ahead of and behind the server.
- Leaving or giving up asks first and then counts as a failure.
- Only the parts allowed by CROSSCUT-04 are shown: no hint and no penalty list.
- Focus goes to the terminal at the start and back to the page at the end; progress, time warnings and the outcome are announced; reduced motion is respected; it can be played by keyboard and by keypad on a phone.
- All texts are in English and Italian.
- A plug works the same scanned with the camera, typed, and entered by a hardware scanner, and none of the three starts the challenge before **Start** is pressed, with a test for each.
- A plug code is never in a URL, a log or stored on the device.

## Verification

- Web client tests cover each rule above with a fake server that delays, loses and repeats answers.
- Storybook stories cover the start panel with and without a plug field, the plug scanner, a scanned plug, a refused plug, the cooldown, the running game, the weak signal, success, failure, and a changed target, and run in a real browser ([SPEC-54](SPEC-54-storybook-in-a-real-browser.md)).
