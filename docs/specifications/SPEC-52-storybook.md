# SPEC-52: Storybook for the web client

## Purpose and scope

The web client's player screens each have many states (signed out, refused, empty, error, done) and must look right in all seven network themes ([SPEC-46](SPEC-46-theme-backgrounds-and-colours.md)). Today a state can only be seen by running the backend, seeding data and signing in. This specification adds [Storybook](https://storybook.js.org/) to `Frontend`, so every state of every player screen can be opened, compared across themes and screenshotted without a backend.

Requested by the user on 2026-12-10, during the review of [SPEC-41](SPEC-41-device-registration.md). It is placed right after the first two player pages, [WEBFORM-39](legacy-features/webforms/WEBFORM-39-network-selection.md) network selection and [SPEC-43](SPEC-43-network-sign-in.md) network sign-in, so it starts with real screens and every later player page adds its stories as it is built.

Development tooling only: no change to the backend, the API, or what players see.

## Product model

- Storybook uses the React and Vite framework, with the same Vite configuration, aliases and global styles as the application, so a story looks exactly like the running screen.
- Screens load their data through the Siren API. Stories give them a fake API in the browser with [Mock Service Worker](https://mswjs.io/) (MSW): each story declares the Siren responses its state needs. Screens are not rewritten to receive data as props just for Storybook.
- A theme switcher in the Storybook toolbar picks any of the seven themes, and the language switcher applies English or Italian.
- The theme switcher sets the theme of the networks in the story's fake API data, so the screen resolves it through `networkTheme()` exactly as the application does. There is no story-only theme override. Screens for one network (sign-in) take the chosen theme in every state rendered inside `NetworkScreen`; on device registration and network selection the switcher changes the network chips and tiles, while the rest of the page keeps its own look, which is Blue once [SPEC-53](SPEC-53-player-hud-look.md) is built. The frame stories arrive with SPEC-53.
- The first stories cover every state of:
  - device registration ([SPEC-41](SPEC-41-device-registration.md)): administrator sign-in, reader refused, new device, registered device, no default network, no networks enabled, a server error, registered;
  - network selection ([WEBFORM-39](legacy-features/webforms/WEBFORM-39-network-selection.md));
  - network sign-in ([SPEC-43](SPEC-43-network-sign-in.md)).
- [SPEC-22](SPEC-22-implementation-order.md) step 6 gains a rule: every later row that adds or changes a web client screen adds or updates its stories.
- Storybook is never part of the production build or the installed application. It runs offline: telemetry is turned off and it loads nothing from the internet, like the application ([React web client](../architecture/react-web-client.md)).
- The three existing test pages (`/qr-capture-test`, `/theatrical-hacking-test`, `/theme-backgrounds-test`) stay as they are; moving them into Storybook is out of scope.

## Acceptance criteria

- `npm run storybook` starts Storybook locally; `npm run build-storybook` builds it into a folder that is git-ignored and not part of `Frontend/dist`.
- The stories listed above exist, and each one renders its screen state with no backend running.
- Every story can be shown in English and Italian from the toolbar. Every story whose fake API data contains networks can be shown in each of the seven themes through those networks; no story overrides the theme in any other way. Stories with no network, states not rendered inside `NetworkScreen` (the network list loading or failed, network not found, and, until SPEC-53 is built, sign-in's device-check loading and failure states, which still render in `PlayerShell`), and a story whose networks have fixed themes on purpose (such as one network selection tile in each theme), ignore the switcher. The one exception is the frame stories that [SPEC-53](SPEC-53-player-hud-look.md) adds: they have no network and set `data-theme` to `networkTheme()` of the chosen theme, the same resolved-name path the application uses.
- A test renders every story (portable stories through the existing vitest setup) and fails if a story throws or logs an error. It runs in `npm run check`, so the existing Frontend checks in CI cover it.
- The CI Frontend checks also build Storybook, so a broken story configuration fails the pull request.
- Storybook telemetry is off, and building or running Storybook makes no request outside the machine.
- `react-web-client.md` explains how to run Storybook and how to write a story with MSW responses; SPEC-22 step 6 names stories.

## Verification

- `npm run check` and the CI Frontend checks pass, including the story render test and the Storybook build.
- Mutation check: a story with a broken MSW response, or a screen that throws in one state, fails the story render test.
- The user opens Storybook and checks the network sign-in and network selection stories in at least two themes, and the device registration stories in both languages, before the row is marked done.
