# SPEC-62: Web client panel that sometimes ignores input

## Purpose and scope

Sometimes a panel of the web client (`Frontend`) stops taking input: a field opens, but the typed text is lost. This row finds the cause and fixes it.

Requested by the user on 2026-12-26, from the review of row 84. The user placed it after the Computer row ([WEBFORM-22](legacy-features/webforms/WEBFORM-22-computer-console.md)), before Phase G. The new pages of rows 85 and 86 may show the fault until then. The user accepts that, because the fault is rare, and because it is probably in a shared component, so that one fix would mend every page.

## What is known

Seen on 2026-12-25, in the scripted live check of row 83 ([WEBFORM-23](legacy-features/webforms/WEBFORM-23-biochemistry-lab.md)), and on 2026-12-26, in the one of row 84 ([WEBFORM-24](legacy-features/webforms/WEBFORM-24-chemistry-lab.md)). Both used real Chrome. It came again on 2026-12-26 in the one of row 85 ([WEBFORM-25](legacy-features/webforms/WEBFORM-25-technical-workbench.md)), in Playwright's Chromium. The test suites have never shown it.

- **After a result closes.** Right after a result panel closed on a lab page, **Type card code** opened its field, but the field stayed empty, nothing had the focus, and **Add card** stayed disabled.
- **What the browser reports.** The `.hud-stack` of `Unrolling` and everything in it had the computed `interactivity` `inert`. Its parent `.hud-panel` had `auto`, no element around it had the `inert` attribute, and no animation was running on them. So Chrome keeps part of the page inert. What sets it off is unknown.
- **How often.** With the real server, 4 of the 5 scripted runs of row 84 that got that far stopped on it. In Storybook, without the server, it came 2 times in 340 tries, with and without a change of window size. In row 83 it came back twice in 13 fast repeats, then not in 72 more, and not in about 140 with event listeners added, which may change the timing. A small page with only `inert` and an animated box did not fail in 800 tries.
- **Row 85, without pauses.** Both scripted runs at the technical workbench stopped on it, each time at the first **Type card code** after the panel of a made item closed. The computed styles were the same as above: `inert` from the field up to `.hud-stack`, `auto` from `.hud-panel` up, no `inert` attribute around the field, no running animation.
- **Row 85, with pauses.** One run waited 1.5 seconds after each result closed and before each code was typed. It did not have the fault. One run is too few to say that the pauses prevent it.
- **What clears it.** Seen once, in the second run of row 85: typing again after about a second did not help, but opening another page from **Navigation** and coming back did. After that the run went on to its end. Reloading was not tried, because the fault was already gone.
- **Row 86, on another page.** The live check of row 86 ([WEBFORM-22](legacy-features/webforms/WEBFORM-22-computer-console.md)), in Playwright's Chromium against the real server without pauses, had it on the **Computer** page, so the fault is not only in the workbenches. It came 1 time in 5 runs, each of which typed a code twice right after closing a result: at the second **Type request code** of the first run. The field had the computed `interactivity` `inert`. Waiting a second and typing again did not help; opening **Storage** and coming back did. Reloading was not tried. After that run the minigame panel was made shorter, and the other 4 runs did not have the fault. That is too few to say that the change matters.
- **By hand.** The user tested by hand on 2026-12-26 and did not see it. The fault is rare, so this does not show that a person cannot cause it.
- **Maybe another fault.** Once, on the home page after sign-in, a `.crt` layer took the clicks meant for a tile for 15 seconds, in two browsers at the same time, while the page said “No connection”.

- **A flaky story, not this fault.** On 2026-12-26 the browser story `player-news--ended-while-open` failed in 3 of 4 full runs in a row, then in none of 4. The story before it opens the same news item and marks it read. When that request comes late, the fake API of the next story gets it and ends the item too early. Sending such a late request on purpose made it fail each time. The story now has a news item of its own and passes with the late request. Only the test was wrong, not the page. If a story fails now and then, look first for a late request of the one before it.

Unproven guess: Chrome keeps part of the page inert after the `inert` attribute is removed while a [SPEC-58](SPEC-58-web-client-layout-and-navigation.md) animation runs. Other pages could then have the fault too.

## Where to start

- In Storybook, open the story `player-medical-chemistry-lab--empty`, make something, close the result, and click **Type card code**. Record the computed `interactivity` of the field and its parents when it fails.
- Read `SignedInScreen.tsx`, `layers.tsx`, `Crt.tsx` and `Unrolling.tsx` in `Frontend/src`.

## Acceptance criteria

- The same steps are run against the real server with pauses like those of a person, and this file records whether the fault comes.
- This file records whether leaving the page, and reloading it, clears the fault.
- The cause is found and written here. If it is in Chrome, this file says so, and the web client avoids it.
- The fix is in the shared component when the cause is there, so that it covers every page that uses it.
- A test fails without the fix and passes with it. If no test can show the fault reliably, this file says why, and gives the number of scripted tries before and after the fix.
- The steps that failed 4 times in 5 runs are repeated against the real server often enough to show the difference.
- The `.crt` layer that took clicks is explained as the same fault, or described in a note of its own.
- The keyboard focus, the closed layers that must stay inert, and the reduced-motion setting work as before.
