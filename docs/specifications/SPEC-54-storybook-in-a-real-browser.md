# SPEC-54: Storybook stories in a real browser

## Purpose and scope

[SPEC-52](SPEC-52-storybook.md) runs every story's play function in Vitest with jsdom (`tests/stories/` through `composeStories`), inside `npm run check`. jsdom is not a browser, so a story can pass there and still fail where people open it.

This happened. While taking the wiki screenshots for [SPEC-53](SPEC-53-player-hud-look.md) on 2026-12-15, the stories whose play function types into a field did not reach their state in Microsoft Edge (headless):

- the text typed by `userEvent.type` shows in the field, but the screen never receives it: **Sign in** and **Register** stay off, and the story stops on the filled form;
- the same happens on `master` at 497a437, so it comes from SPEC-52, not SPEC-53;
- the screens are not at fault: a real key press, or setting the value through the native setter and sending an `input` event, updates the screen and the button turns on;
- the same stories pass in the jsdom render test.

Not yet checked: whether it also happens in a normal (headed) browser window, in Chrome or Firefox, and whether the toolbar replay (`FORCE_REMOUNT` in `stories/support/playerStory.tsx`) or a second mount is involved.

This specification finds and fixes the cause, and adds a check that runs every story in a real browser in CI, so this kind of failure cannot come back unseen.

Requested by the user on 2026-12-15, after SPEC-53. Development tooling only: no change to the backend, the API, or what players see.

## Product model

- Every story reaches its state in a real browser, opened from the Storybook sidebar, from a direct story address, and after a toolbar change. That includes the stories that type: each sign-in refusal, another error, signing in, signed in, the device unregistered during sign-in, and the device registration states reached by submitting the form.
- Every story's play function also runs in a real browser (Chromium) as an automated test. The test fails when a play function fails, a story throws, or a story logs `console.error`, like the jsdom render test.
- The browser test runs on every pull request in the CI Frontend checks, and locally with one npm script.
- The jsdom render test stays: it runs in `npm run check` without a browser and keeps measuring coverage.
- Storybook still runs offline. The browser for the test is installed like npm packages, once, at install time; the test itself makes no request outside the machine.

### Out of scope

- **The Storybook docs addon (`@storybook/addon-docs`).** Its main value, a props table per component, needs docgen, which does not support TypeScript 7 (SPEC-52). Without it, a docs page only puts a component's stories on one page. The player stories cannot share a page, because they share one fake API and one router per story. The HUD parts are few and already documented in [React web client](../architecture/react-web-client.md) and shown in the `HUD/Frames` stories. Revisit when docgen supports TypeScript 7, or when the shared HUD parts grow.

### Technical proposals

To approve with the user before implementation:

- Find the cause first: reproduce in a headed browser, then compare a story opened directly, opened from the sidebar, and replayed by a toolbar change. Fix the cause, not the symptom: the play functions keep using `userEvent` as a person would type.
- The browser test uses Storybook's Vitest addon (`@storybook/addon-vitest`) with Vitest browser mode and Playwright's Chromium, as a second Vitest project next to the jsdom project. A new npm script, `test:stories:browser`, runs it.
- CI installs Chromium with `npx playwright install --with-deps chromium` in the Frontend job, then runs the browser test after `npm run check`.
- The browser test is a separate script, not part of `npm run check`, so `check` still runs with no browser installed. Approved with the user on 2026-12-15.

## Acceptance criteria

- The cause of the typing failure is found and written down in the pull request, and fixed.
- Every story reaches the state its play function waits for in Chromium, in English and Italian, and in at least two themes.
- `npm run test:stories:browser` runs every story's play function in Chromium and fails when a play function fails, a story throws, or a story logs `console.error`.
- The CI Frontend checks run the browser test on every pull request.
- The jsdom render test still runs in `npm run check`.
- `react-web-client.md` explains the browser test: how to install the browser, how to run it, and when to use it.

## Verification

- Before the fix, the browser test fails on the stories that type; after it, it passes. This is the regression test for the bug.
- Mutation check: a play function that waits for text the screen never shows fails the browser test; a story that logs `console.error` only in the browser fails it too.
- `npm run check`, the browser test, and the CI Frontend checks pass.
- The user opens Storybook in their browser and checks that the sign-in refusal and device registration stories reach their states before the row is marked done.
