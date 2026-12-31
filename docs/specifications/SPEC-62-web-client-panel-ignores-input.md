# SPEC-62: Web client panel that sometimes ignores input

## Purpose and scope

Sometimes a panel of the web client (`Frontend`) stops taking input: a field opens, but the typed text is lost. This row finds the cause and fixes it.

Requested by the user on 2026-12-26, from the review of row 84. The user placed it after the Computer row ([WEBFORM-22](legacy-features/webforms/WEBFORM-22-computer-console.md)), before Phase G. The new pages of rows 85 and 86 may show the fault until then. The user accepts that, because the fault is rare, and because it is probably in a shared component, so that one fix would mend every page.

## What is known

Seen on 2026-12-25, in the scripted live check of row 83 ([WEBFORM-23](legacy-features/webforms/WEBFORM-23-biochemistry-lab.md)), and on 2026-12-26, in the one of row 84 ([WEBFORM-24](legacy-features/webforms/WEBFORM-24-chemistry-lab.md)). Both used real Chrome. It came again on 2026-12-26 in the one of row 85 ([WEBFORM-25](legacy-features/webforms/WEBFORM-25-technical-workbench.md)), in Playwright's Chromium. The test suites have never shown it.

- **After a result closes.** Right after a result panel closed on a lab page, **Type card code** opened its field, but the field stayed empty, nothing had the focus, and **Add card** stayed disabled.
- **What the browser reports.** The `.hud-stack` of `Unrolling` and everything in it had the computed `interactivity` `inert`. Its parent `.hud-panel` had `auto`, no element around it had the `inert` attribute, and no animation was running on them. So Chrome keeps part of the page inert. What sets it off was unknown then.
- **How often.** With the real server, 4 of the 5 scripted runs of row 84 that got that far stopped on it. In Storybook, without the server, it came 2 times in 340 tries, with and without a change of window size. In row 83 it came back twice in 13 fast repeats, then not in 72 more, and not in about 140 with event listeners added, which may change the timing. A small page with only `inert` and an animated box did not fail in 800 tries.
- **Row 85, without pauses.** Both scripted runs at the technical workbench stopped on it, each time at the first **Type card code** after the panel of a made item closed. The computed styles were the same as above: `inert` from the field up to `.hud-stack`, `auto` from `.hud-panel` up, no `inert` attribute around the field, no running animation.
- **Row 85, with pauses.** One run waited 1.5 seconds after each result closed and before each code was typed. It did not have the fault. One run is too few to say that the pauses prevent it.
- **What clears it.** Seen once, in the second run of row 85: typing again after about a second did not help, but opening another page from **Navigation** and coming back did. After that the run went on to its end. Reloading was not tried, because the fault was already gone.
- **Row 86, on another page.** The live check of row 86 ([WEBFORM-22](legacy-features/webforms/WEBFORM-22-computer-console.md)), in Playwright's Chromium against the real server without pauses, had it on the **Computer** page, so the fault is not only in the workbenches. It came 1 time in 5 runs, each of which typed a code twice right after closing a result: at the second **Type request code** of the first run. The field had the computed `interactivity` `inert`. Waiting a second and typing again did not help; opening **Storage** and coming back did. Reloading was not tried. After that run the minigame panel was made shorter, and the other 4 runs did not have the fault. That is too few to say that the change matters.
- **By hand.** The user tested by hand on 2026-12-26 and did not see it. The fault is rare, so this does not show that a person cannot cause it.
- **Maybe another fault.** Once, on the home page after sign-in, a `.crt` layer took the clicks meant for a tile for 15 seconds, in two browsers at the same time, while the page said “No connection”.

- **A flaky story, not this fault.** On 2026-12-26 the browser story `player-news--ended-while-open` failed in 3 of 4 full runs in a row, then in none of 4. The story before it opens the same news item and marks it read. When that request comes late, the fake API of the next story gets it and ends the item too early. Sending such a late request on purpose made it fail each time. The story now has a news item of its own and passes with the late request. Only the test was wrong, not the page. If a story fails now and then, look first for a late request of the one before it.
- **A flaky test, not this fault.** On 2026-12-27 the test “selects the wrong code, so the next one a scanner types replaces it” in `Frontend/tests/datapads/DatapadsPage.test.tsx` failed once in a full run on a busy computer: the code was not selected. It then passed alone and in the next full run, and later failed once in the GitHub checks. The test read the selection once, as soon as the message was shown, but the page selects the code just after that. The test now waits for the selection. Only the test was wrong, not the page.
- **Another flaky story, not this fault.** On 2026-12-28 the browser story `player-hacking-challenge--given-up-in-front-of-unsaved-text` failed twice in the GitHub checks of a pull request that did not change the web client: the question about giving up was not found. The story pressed **About** right after **Start**, without waiting for the game. While the game does not run yet, the page asks about the unsaved text instead. Answering the start half a second late made the story fail with the same error in both story runs. The story now waits for the hacking terminal and passes with the late answer. Only the test was wrong, not the page.
- **A flaky server test, not this fault.** On 2026-12-29 the integration test `HackingChallengePlayTests.ThrottledGroupIsNotRecorded` failed once in a full run on a busy computer: a key above the cap was recorded. It then passed 3 times out of 3 alone. The clock of these tests runs on with real time, so when the computer is slow between the two requests, the hacker has earned one more key. The test was left as it is.
- **Failing server tests, not this fault.** On 2026-12-29 one full run of the integration tests failed 19 tests of `StorageEncryptionApiTests` and `MessageEncryptionApiTests`: confirming an encryption in Storage was answered with 500. The two classes then passed alone (44 of 44), and so did the next full run on the same build (4141 of 4141). On 2026-12-31 it happened again: one full run failed 22 tests of these two classes and `EncryptedFolderMoveApiTests`, again with 500 when an encryption was confirmed. The encryption tests then passed alone (126 of 126), and so did the next full run on the same build (4912 of 4912). The cause is not known; the test output does not hold the server's own error.
- **A flaky mailbox test, not this fault.** On 2026-12-29 the test “survives a page change” in `Frontend/tests/mailbox/MailboxDrafts.test.tsx` failed once in a full run beside the integration tests: the **Messages** heading was not there yet. It then passed 3 times out of 3 alone. The cause is not known; the test was left as it is.
- **A flaky notice story, not this fault.** On 2026-12-30 the browser story `player-new-arrivals-notice--one-of-each` failed once in Italian, in the project whose window has no focus, while the other half of the stories and the static checks ran beside it: the notice text was not found. It then passed alone (12 of 12) and in the next run of the same half (347 of 347). The cause is not known; the story was left as it is.
- **A flaky hacking access story, not this fault, fixed.** On 2026-12-31 the browser story **Not Recognised** of `HackingAccessPage` failed three times in full runs, twice in Italian and once in English: the alert was not found. The story before it, **Connecting**, ended while its request was still on its way. The request then reached the fake server of **Not Recognised** and used up the one refusal meant for that story, so the hacker got in. Sending that request 50 ms late made the story fail every time, in both languages. **Connecting** now waits until its request has reached the fake server, and the story passes with the request 50, 200 and 800 ms late.
- **A flaky web client test run, not this fault, fixed.** On 2026-12-30 **Frontend checks** failed on CI with all 3131 tests passed and one unhandled `ReferenceError: window is not defined`, thrown by React while `tests/stories/stories.test.tsx` ran. Storybook takes a story down only when the next one runs, so the last one went on after its test: React worked 5 to 8 more times in the next 65 seconds. The file now takes the last story down before it ends, and React works 0 more times.

The guess at the time was that Chrome keeps part of the page inert when the `inert` attribute is removed while a [SPEC-58](SPEC-58-web-client-layout-and-navigation.md) animation runs. That was wrong: see the next section.

## The cause

Found on 2026-12-26. The fault is in Chrome. It needs these steps, in this order:

1. `Unrolling` animates its `.hud-stack` with `element.animate`, for example when a typed code is accepted.
2. A panel opens in front, so the page behind it becomes `inert`.
3. While the panel is open, Chrome's garbage collector throws away the finished animation.
4. The panel closes, and the page is no longer `inert`. The part still looks right: its computed `interactivity` is `auto`.
5. The part is animated again, for example by **Type card code**. Now it and everything in it is `inert`, until the element is replaced.

**Proof.** A small page with only these steps failed 4 times in 4. Leaving out any one of them gave 0 in 4: no first animation, no second animation, no garbage collection, or a collection before or after the inert time. Playwright's Chromium 161 and Edge 159 behave the same. The garbage collector was started on purpose, with `--js-flags=--expose-gc`. It normally runs at a time of its own, which is why the fault seemed random.

**Why Chrome does it.** This is read from the source of Chromium 161, not stepped through in a debugger. An animated element keeps a copy of its style without the animation (`StyleBaseData`). When only `interactivity` changes on a parent, `Element::PropagateInheritedProperties` takes a short way: it copies the new value into the element's style, but not into that copy. It skips the short way for an element that has animations. Once those are collected, it no longer skips it, and the copy stays `inert`. The next animation starts from the copy.

**Which pages.** Every page was compared by closing a panel after a garbage collection and then animating every element of the page:

| Page | Uses `Unrolling` | Fault before the fix | After the fix |
| --- | --- | --- | --- |
| Computer, both chemistry labs, Medical analysis, Identify item, Identify substance | yes | yes, in `.hud-stack` | no |
| Contacts, News, Storage, Messages | no | no | no |

The technical workbench and Datapads were not in this comparison. Both use the same `CodeEntry`, so they had the same `Unrolling`. The other animated element of a page, `.crt-tube`, is safe because it declares a custom property, which also makes Chrome skip the short way.

## The fix

`animate` in `Frontend/src/hud/animate.ts` starts every animation and keeps a reference to the last one of each element, for as long as the element exists. Chrome then never throws it away, so step 3 cannot happen.

Two other fixes also worked on the small page. A new element for each animation would mount the fields again. A custom property on `.hud-stack` would be a trick that protects only that class.

## Tries against the real server

All on 2026-12-26 with Playwright's Chromium, before and after the fix.

| Steps | Before | After |
| --- | --- | --- |
| Biochemistry lab, like the live checks: lay cards, **Make**, picture, close, type; as fast as possible | 7 of 13 failed | 0 of 11 |
| The same with pauses of 1 to 2 seconds before each step, like a person | 6 of 10 failed | 0 of 9 |
| Computer page, garbage collected on purpose while the request is open | 14 of 14 failed | 0 of 79 |
| The same, with 1.5 seconds between closing and typing | 10 of 10 failed | 0 of 26 |

- **A person can cause it.** Pauses do not prevent the fault.
- **What clears it.** Waiting a second never helped (0 of 13). Opening another page and coming back did (9 of 9), and so did reloading (4 of 4).
- **The lab.** The rows 84 and 85 databases were gone, so the biochemistry lab stood in for the other two. All three are the same page. The mix made nothing, so that the cards could be used again.
- **Unfinished tries.** 13 more tries in the lab, 5 before and 8 after the fix, are not counted: after **Make** no result came within 20 seconds, so they never reached the typing. The likely reason is the limit on attempts, but that was not checked.

**The test.** The browser story `player-computer--next-code-after-closing` runs the steps with a garbage collection. It failed in both story runs without the fix and passes with it. `tests/storiesBrowser/canCollectGarbage.ts` stops the run when the page cannot collect garbage, because the story would then prove nothing. `tests/hud/animate.test.ts` fails when other code starts an animation by itself.

## The `.crt` layer that took clicks

This was another fault, and its cause is not proven. It happened once, on 2026-12-25 at 21:48, right after sign-in, in two browsers at the same moment.

- **Not the same fault.** No panel had been open on that page, so nothing around the tile had been inert.
- **What fits.** A click lands on `.crt` when the `.crt-tube` in it cannot be hit. Holding the tube's beam-out animation at its first frame gives exactly that. So the animation may not have moved on, for example because both browsers got no time to draw. This is a guess.
- **If it comes back.** Record `document.getAnimations()` with each `playState` and `currentTime`, and the computed `transform` and `interactivity` of `.crt-tube`.

## Acceptance criteria

- The same steps are run against the real server with pauses like those of a person, and this file records whether the fault comes.
- This file records whether leaving the page, and reloading it, clears the fault.
- The cause is found and written here. If it is in Chrome, this file says so, and the web client avoids it.
- The fix is in the shared component when the cause is there, so that it covers every page that uses it.
- A test fails without the fix and passes with it. If no test can show the fault reliably, this file says why, and gives the number of scripted tries before and after the fix.
- The steps that failed 4 times in 5 runs are repeated against the real server often enough to show the difference.
- The `.crt` layer that took clicks is explained as the same fault, or described in a note of its own.
- The keyboard focus, the closed layers that must stay inert, and the reduced-motion setting work as before.
