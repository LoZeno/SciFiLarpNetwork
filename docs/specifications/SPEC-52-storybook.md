# SPEC-52: Storybook for the web client

## Purpose and scope

The web client's player screens each have many states (signed out, refused, empty, error, done) and must look right in all seven network themes ([SPEC-46](SPEC-46-theme-backgrounds-and-colours.md)). Today a state can only be seen by running the backend, seeding data and signing in. This specification adds [Storybook](https://storybook.js.org/) to `Frontend`, so every state of every player screen can be opened, compared across themes and screenshotted without a backend.

Requested by the user on 2026-12-10, during the review of [SPEC-41](SPEC-41-device-registration.md). It is placed right after the first two player pages, [WEBFORM-39](legacy-features/webforms/WEBFORM-39-network-selection.md) network selection and [SPEC-43](SPEC-43-network-sign-in.md) network sign-in, so it starts with real screens and every later player page adds its stories as it is built.

Development tooling only: no change to the backend, the API, or what players see.

## Product model

- Storybook uses the React and Vite framework, with the same Vite configuration, aliases and global styles as the application, so a story looks exactly like the running screen.
- Screens load their data through the Siren API. Stories give them a fake API in the browser with [Mock Service Worker](https://mswjs.io/) (MSW): each story declares the Siren responses its state needs. Screens are not rewritten to receive data as props just for Storybook.
- A theme switcher in the Storybook toolbar picks any of the seven themes, and the language switcher applies English or Italian.
- The theme switcher sets the theme of the networks in the story's fake API data, so the screen resolves it through `networkTheme()` exactly as the application does. There is no story-only theme override, except for shared components shown without a network (see the acceptance criteria). Screens for one network take the chosen theme in every state rendered inside `NetworkScreen` (sign-in) or `SignedInScreen` (a signed-in character's pages); on device registration and network selection the switcher changes the network chips and tiles, while the rest of the page keeps its own look, which is Blue once [SPEC-53](SPEC-53-player-hud-look.md) is built. The frame stories arrive with SPEC-53.
- The first stories cover every state of:
  - device registration ([SPEC-41](SPEC-41-device-registration.md), as changed by [SPEC-42](SPEC-42-management-registered-devices.md)): loading, new device (the registration code form), each refused code (unknown, used, expired, networks disabled, device name taken), already registered (the page reloads to the device), registered device, a server error, registering (the form disabled while the request is in flight), registered;
  - network selection ([WEBFORM-39](legacy-features/webforms/WEBFORM-39-network-selection.md)): loading, load failed, no networks, several networks, one tile in each theme, an uploaded background image, one network (opens its sign-in), device not registered (opens registration);
  - network sign-in ([SPEC-43](SPEC-43-network-sign-in.md)): device check loading, network list failed, network not found, no networks, opening failed, network refused, the sign-in form for one network and for several, session ended, signing in (the form disabled while the request is in flight), signed in (opens the character home), the device unregistered during sign-in (opens registration), each sign-in refusal, another error, an uploaded background image, the scanner open.
- A story whose page moves to another address shows a small panel naming the address it went to.
- The toolbar starts on Blue and English.
- [SPEC-22](SPEC-22-implementation-order.md) step 6 gains a rule: every later row that adds or changes a web client screen adds or updates its stories.
- Storybook is never part of the production build or the installed application. It runs offline: telemetry is turned off and it loads nothing from the internet, like the application ([React web client](../architecture/react-web-client.md)).
- The existing test pages (`/theatrical-hacking-test`, `/theme-backgrounds-test`) stay as they are; moving them into Storybook is out of scope. `/qr-capture-test` was removed on 2026-12-18 with the retirement of [WEBFORM-05](legacy-features/webforms/WEBFORM-05-qr-reader-addon.md); the `Scanning/QR capture` stories show every scanner state with a fake scanner.

### Technical decisions

Approved with the user on 2026-12-14, before implementation:

- Storybook 11 with `@storybook/react-vite`, and MSW 3. `msw-storybook-addon` is not used, because its version 3 dropped Node support and the story render test runs in Node. A small helper in `Frontend/stories` starts `msw/browser` in Storybook and `msw/node` in Vitest; each story declares a fake API scenario, which the helper turns into Siren handlers using the toolbar theme.
- MSW's `msw/vite` plugin serves the worker script in Storybook only; nothing is added to `public/`, so nothing reaches the production build.
- Storybook configuration lives in `Frontend/.storybook/`, stories and the fake API in `Frontend/stories/`, so coverage stays on production code.
- `LocaleProvider` takes an optional `initialLocale`, which the language switcher sets; a `DataMemoryRouter` decorator starts each story at the address it names. It is a data router, because forms with unsaved text can hold a page change back ([SPEC-58](SPEC-58-web-client-layout-and-navigation.md)).
- Every story has a play function that waits for its state, so a broken fake response fails the render test. The test also fails on a thrown error or a `console.error`.
- No autodocs and no docgen. When this was decided, Storybook's server-side docgen did not support TypeScript 7. Storybook 11.1, used since 2026-12-28, supports TypeScript 7.1, so docgen can now be reconsidered; until then `reactDocgen: false` in `.storybook/main.ts` keeps it off.
- Telemetry is off through `core.disableTelemetry` and the `--disable-telemetry` flag in the npm scripts, because the boot event is sent before `main.ts` is read; the flag stops it like `STORYBOOK_DISABLE_TELEMETRY=1` and works in every shell. `--no-version-updates` stops the update check. Storybook's server also fetches its "What's New" post on every `storybook dev` start, and no setting turns that off, so `main.ts` makes the server's `fetch` refuse every address outside the machine.
- `storybook-static/` is git-ignored.

## Acceptance criteria

- `npm run storybook` starts Storybook locally; `npm run build-storybook` builds it into a folder that is git-ignored and not part of `Frontend/dist`.
- The stories listed above exist, and each one renders its screen state with no backend running.
- Every story can be shown in English and Italian from the toolbar. Every story whose fake API data contains networks can be shown in each of the seven themes through those networks; no story overrides the theme in any other way. Stories with no network, states not rendered inside `NetworkScreen` or `SignedInScreen` (the network list loading or failed, network not found, and, until SPEC-53 is built, sign-in's device-check loading and failure states, which still render in `PlayerShell`), and a story whose networks have fixed themes on purpose (such as one network selection tile in each theme), ignore the switcher. The exceptions are stories of shared components shown without a network: the frame stories that [SPEC-53](SPEC-53-player-hud-look.md) adds and the `Scanning/QR capture` stories. They set `data-theme` to `networkTheme()` of the chosen theme through one shared decorator, the same resolved-name path the application uses.
- A test renders every story (portable stories through the existing vitest setup) and fails if a story throws or logs an error. It runs in `npm run check`, so the existing Frontend checks in CI cover it.
- The CI Frontend checks also build Storybook, so a broken story configuration fails the pull request.
- Storybook telemetry is off, and building or running Storybook makes no request outside the machine.
- `react-web-client.md` explains how to run Storybook and how to write a story with MSW responses; SPEC-22 step 6 names stories.

## Verification

- `npm run check` and the CI Frontend checks pass, including the story render test and the Storybook build.
- Mutation check: a story with a broken MSW response, or a screen that throws in one state, fails the story render test.
- The user opens Storybook and checks the network sign-in and network selection stories in at least two themes, and the device registration stories in both languages, before the row is marked done.
