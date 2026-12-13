# SPEC-52: Storybook for the web client

## Purpose and scope

The web client's player screens each have many states (signed out, refused, empty, error, done) and must look right in all seven network themes ([SPEC-46](SPEC-46-theme-backgrounds-and-colours.md)). Today a state can only be seen by running the backend, seeding data and signing in. This specification adds [Storybook](https://storybook.js.org/) to `Frontend`, so every state of every player screen can be opened, compared across themes and screenshotted without a backend.

Requested by the user on 2026-12-10, during the review of [SPEC-41](SPEC-41-device-registration.md). It is placed right after the first two player pages, [WEBFORM-39](legacy-features/webforms/WEBFORM-39-network-selection.md) network selection and [SPEC-43](SPEC-43-network-sign-in.md) network sign-in, so it starts with real screens and every later player page adds its stories as it is built.

Development tooling only: no change to the backend, the API, or what players see.

## Product model

> **Changed by [SPEC-53](SPEC-53-player-hud-look.md) (2026-12-13):** the theme switcher goes through `networkTheme()`, the same resolved-name path as the application, with no story-only override: frame stories take the chosen theme, and network page stories give their network the chosen theme in the fake API data. Pages with no network chosen yet, such as device registration, are pinned to Blue and stay Blue whatever the switcher says; the seven-theme criterion and the user's theme check below apply to network pages, the network chips, and the network selection tiles. The rules below are kept as the original model.

- Storybook uses the React and Vite framework, with the same Vite configuration, aliases and global styles as the application, so a story looks exactly like the running screen.
- Screens load their data through the Siren API. Stories give them a fake API in the browser with [Mock Service Worker](https://mswjs.io/) (MSW): each story declares the Siren responses its state needs. Screens are not rewritten to receive data as props just for Storybook.
- A theme switcher in the Storybook toolbar applies any of the seven themes, and the language switcher applies English or Italian, so each story can be checked in every theme and both languages.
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
- Every story can be shown in each of the seven themes and in English and Italian from the toolbar.
- A test renders every story (portable stories through the existing vitest setup) and fails if a story throws or logs an error. It runs in `npm run check`, so the existing Frontend checks in CI cover it.
- The CI Frontend checks also build Storybook, so a broken story configuration fails the pull request.
- Storybook telemetry is off, and building or running Storybook makes no request outside the machine.
- `react-web-client.md` explains how to run Storybook and how to write a story with MSW responses; SPEC-22 step 6 names stories.

## Verification

- `npm run check` and the CI Frontend checks pass, including the story render test and the Storybook build.
- Mutation check: a story with a broken MSW response, or a screen that throws in one state, fails the story render test.
- The user opens Storybook and checks the device registration stories in at least two themes and both languages before the row is marked done.
