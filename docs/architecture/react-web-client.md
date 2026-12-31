# React web client

The browser client is a React and strict-TypeScript single-page application in `Frontend`. It is built with Vite and uses React Router for client-side resource navigation. It consumes only the same-origin, versioned Siren API; it does not contain domain persistence or authorization rules.

## Local development

Install the frontend's locked dependencies and run the checks from `Frontend`. `npm run check` also fails when `Management/markdown-toolbar-actions` differs from the installed toolbar package ([SPEC-60](../specifications/SPEC-60-markdown-toolbar-library-repository.md)); `npm run markdown-toolbar:copy` updates it:

```powershell
npm ci
npm run check
npm run build
```

Copy `.env.example` to `.env.local` and set `VITE_BACKEND_ORIGIN` to the local backend origin. By default, Vite serves the UI at `http://localhost:5173` and proxies `/api` requests to `http://localhost:5000`; start the backend on that port or change the value. The proxy keeps browser requests same-origin and avoids requiring permissive CORS configuration. `VITE_API_BASE_PATH` must match the backend `PathBase` plus `/api` when a path base is configured.

`npm run dev` starts the development SPA. `npm run build` emits production assets under `Frontend/dist`, and the CI Frontend checks run it on every pull request; `npm run preview` serves that build locally and uses the same configured API proxy. For a non-root application mount, set `VITE_APP_BASE_PATH` to the deployment path ending in `/` and rebuild so Vite assets and client-side routes use the same base. All static resources are included locally in the build; the client has no CDN, remote font, telemetry, or external runtime dependency.

## Storybook

[Storybook](https://storybook.js.org/) shows every state of every player screen without a backend ([SPEC-52](../specifications/SPEC-52-storybook.md)). From `Frontend`:

```powershell
npm run storybook             # http://127.0.0.1:6006
npm run build-storybook       # static build in storybook-static/, git-ignored
npm run test:stories:browser  # every story in Chromium, see "Browser test"
```

The toolbar has a **Theme** and a **Language** switcher. The theme switcher sets the theme of the networks in the story's fake API data, so a screen resolves it through `networkTheme()` exactly as the application does; networks with a fixed theme, and screens with no network, ignore it. The exceptions are stories of shared components shown without a network (`HUD/Frames`, `Scanning/QR capture`): they take the chosen theme through `stories/support/inChosenTheme.tsx`, which sets only the themed backdrop and no layout ([SPEC-52](../specifications/SPEC-52-storybook.md)). A new theme or language replays the story: the screen is remounted, loads its data again through the fake API, and the play function runs again, so a state reached through play (a refused code, the scanner) is shown again in the new theme or language.

Storybook stays offline and local: the dev server listens on `127.0.0.1` only (`--host 127.0.0.1`, which is also Storybook 11's default), the npm scripts pass `--disable-telemetry` and `--no-version-updates`, and `.storybook/localOnlyFetch.ts` makes the Storybook server refuse every address outside the machine, because it otherwise fetches its "What's New" post from storybook.js.org on every start. Storybook is not part of `npm run build` or `Frontend/dist`.

### Layout

| Path | Contents |
|---|---|
| `.storybook/main.ts`, `.storybook/preview.tsx` | Configuration, toolbar globals, decorators |
| `stories/<area>/<Screen>.stories.tsx` | One file per screen, one story per state |
| `stories/fakeApi/` | The fake Siren API: `FakeApiScenario`, the MSW handlers built from it, and the MSW backend (`msw/browser` in Storybook, `msw/node` in the render test). `sirenResources.ts` builds the player API's Siren resources for both the stories and the page tests' fetch stub (`tests/device/deviceTestServer.ts`), so a change to the API is made once |
| `stories/support/playerStory.tsx` | `playerStory()` parameters, the router and language decorator, `storyText()` |
| `stories/support/focusWithoutWindowFocus.ts` | Sends the focus events a browser leaves out while its window has no focus |
| `tests/stories/stories.test.tsx` | Runs every story with its play function in jsdom |
| `vitest.browser.config.ts`, `tests/storiesBrowser/` | Runs every story with its play function in Chromium |

### Writing a story

A story names its start address and the fake API it talks to, and has a play function that waits for its state. The screen is not changed for Storybook: it loads its data through the Siren API as usual, and MSW answers.

```tsx
export const NetworkRefused: Story = {
  parameters: playerStory({
    route: { path: `${networkSelectionPath}/:code/sign-in`, url: networkSignInPath('public') },
    fakeApi: { device: sampleNetworks, openNetwork: failure(403, 'errors.deviceNetworkNotAllowed') },
  }),
  play: async (context) => {
    await expect(
      await within(context.canvasElement).findByText(
        storyText(context, 'errors.deviceNetworkNotAllowed'),
      ),
    ).toBeVisible();
  },
};
```

- Every part of `FakeApiScenario` is optional; a missing part answers like a working server. `pending` never answers, for loading states, and `failure(status, code)` answers with a Siren error entity.
- A network without a `theme` follows the toolbar; give it a `theme` only when the story is about fixed themes.
- When a screen moves to another address, the story shows a "Went to" panel naming it.
- Assert text with `storyText(context, key)`, so the play function passes in both languages.
- New request types go in `stories/fakeApi/fakeApiHandlers.ts`, with an optional part in `FakeApiScenario`.

The render test, part of `npm run check`, runs every story through `composeStories` and fails when a story has no play function, throws, its play function fails, or anything logs `console.error`. Every later row that adds or changes a player screen adds or updates its stories.

### Browser test

jsdom is not a browser, so a story can pass the render test and still fail where people open it ([SPEC-54](../specifications/SPEC-54-storybook-in-a-real-browser.md)). The browser test runs every story's play function in headless Chromium, through `@storybook/addon-vitest`. From `Frontend`:

```powershell
npm run test:stories:browser:install  # once, and again after a Playwright update; needs the internet
npm run test:stories:browser          # offline
```

It fails when a story throws, its play function fails, or anything logs `console.error`. Every story runs twice:

| Run | Language | Theme | Window |
|---|---|---|---|
| 1 | English | Blue | Has the focus |
| 2 | Italian | Red | Does not have the focus |

Playwright always pretends its window has the focus, so the second run drops the browser's own focus events (`tests/storiesBrowser/windowWithoutFocus.ts`). Without those events `userEvent.type` fills a field but React is never told; `focusWithoutWindowFocus.ts` sends them instead.

The run starts Chromium with `--js-flags=--expose-gc`, and every story file fails without it (`tests/storiesBrowser/canCollectGarbage.ts`). A story calls `forgetFinishedAnimations` (`stories/support/`) to let the browser throw away finished animations at a set moment, which the fault of [SPEC-62](../specifications/SPEC-62-web-client-panel-ignores-input.md) needs.

Run it after adding or changing a story, a play function, the fake API, or Storybook's configuration, and after updating Storybook, MSW, Vitest or Playwright. It is not part of `npm run check`, which needs no browser. CI runs both on every pull request.

## Sci-fi HUD look

The player pages share one HUD look ([SPEC-53](../specifications/SPEC-53-player-hud-look.md)).

- **Colours.** `Themes/build-palette.mjs` derives every colour role from a theme's `base` and `light` colours in `Themes/themes.json` and writes `Themes/palette.css`: one `[data-theme='name']` block per theme, with Blue also on `:root`. The roles are `--theme-base`, `--theme-light`, `--hud-<role>` (backdrop, panel, line, heading, text, focus, disabled, main, and the rest) and `--status-success|warning|error`. Any element with `data-theme` takes that theme's colours for everything inside it; a page with no network uses Blue.
- **Adding or changing a theme colour.** Edit `themes.json`, then run `node Themes/build-palette.mjs` (and `build-backgrounds.mjs`). `--list` prints every checked colour pair. `npm run check` (through `themes:check`) fails when `palette.css` is out of date, when text is under 4.5:1, when text on a see-through box is under 4.5:1 over the light plate of the standard backgrounds, when lines are under 3:1 against their fill, when two steps of a state are too close in lightness, or when two themes are too close to tell apart.
- **Frames.** `src/styles/hud.css` holds the frames. `hud-cut` cuts the top-left and bottom-right corners (12px on panels, 7px on buttons, 5px on fields); the shape itself is the fill and its `::before` layer is the edge, a hollow ring `--edge` wide in the line colour. Boxes (panels, title tabs, the scanner, messages inside a panel) are 75% opaque, and a message or loading box directly on a network's background is 85% opaque, through the generated `--hud-*-box` colours; buttons, fields and base-filled frames are opaque. Keyboard focus switches the line to `--hud-focus` and grows the edge to 3px. Hover and focus add a glow through a `hud-glow` wrapper. Every frame also carries the `hud-frame` marker class, which sets the text colour.
- **Parts.** `src/hud/` has `TitledPanel` (a panel with a title tab), `HudButton` (`main` or `dark`), `HudField` and `HudFieldFrame`, and `StatusMessage` (an icon and a word, Error, Warning or Done, before the message; error messages are alerts).
- **Rules.** Take every colour from a palette variable, never a literal. Never define a `:root` property from a `--hud-` variable: it is computed once at the root and stays Blue inside other themes. Disabled controls use the disabled roles, not opacity. `tests/hud/hudStylesheet.test.ts` checks these. For motion, see [Screens, panels and motion](#screens-panels-and-motion).
- **Checking the look.** The `HUD/Frames` stories show every frame and every button and field state, in the toolbar's theme.

## Screens, panels and motion

Panels beam out from a line and collapse into one, and panels open in front of others ([SPEC-58](../specifications/SPEC-58-web-client-layout-and-navigation.md)).

- **Screens.** `ScreenStage` (`src/hud/`) wraps all routes of `AppRouter`. When the address leads to another screen, it keeps the old one until its panels have collapsed, and mounts the next one unseen so that it loads meanwhile. `PlayerShell` and `NetworkScreen` put their content in `ScreenPanels`, which collapses. A screen without `ScreenPanels` goes at once, which is how signing out leaves nothing on screen. `LastNetworksContext` keeps the networks last read, only for the look of a screen that is still loading.
- **Signed-in pages.** They share one screen: `SignedInFrame`, a layout route in `src/signedIn/`. The bar, background and Navigation pane stay mounted; `PageStage` changes the page inside. A new page goes in `signedInPages` in `AppRouter.tsx`, and in `characterFeatureRoutes` when the server offers it as a feature. It reads the character with `useSignedInCharacter`.
- **Loading.** Show `LoadingLine` instead of a page's panels until they can be drawn. The `Crt` around them waits for it, then beams out.
- **Panels in front.** Use `FrontLayer`. It dims what is behind, handles the focus, Escape and clicks beside it, and collapses with its page.
- **Lists.** A page that is one list gives its `TitledPanel` the class `list-panel`: the panel ends above the Navigation button and only its `ul` scrolls. Put the page's buttons last, in a `list-panel-actions` box, so they stay in view.
- **Unsaved text.** A form calls `useUnsavedText`, and every button that leaves it goes through `useLeave`. Every page change asks first, also one that replaces the page; only a change the application forces while a form may be open, such as to sign-in when a request finds the session ended, passes `withoutAsking(state)` as its location state. The router must be a data router, because only that can hold a page change back; tests and stories use `DataMemoryRouter`.
- **Something else that leaving ends.** A game calls `useAskBeforeGivingUp` with its own words and what giving up does. It uses the same guard as unsaved text, so every way out asks, and the question goes away when the game ends meanwhile. When there is unsaved text on the page behind the game, leaving the page asks about the game first and then about the text. What only closes the game's panel goes through `useLeaveGame`, which leaves the page and its text alone.
- **Changing size.** `usePanelResize` grows a whole panel into another. `Unrolling` grows one part of a panel, such as a button into the fields it opens.
- **Connection.** `fetchWithin` (`src/api/connection.ts`) tells the bar whether the server answered, and gives up after a time limit: 15 seconds for the reads of `createDeviceApiClient` and for the actions whose caller passes `{ mayGiveUp: true }` to `submitAction`: those that change nothing, such as the notes preview, those that are safe to send again, such as ending the character session, and the commands of `ClientRequests`, which can learn later what they did. Other writes, such as sign-in, creating credentials and registering the device, wait for their answer: the server may still carry them out after the client gives up, and they could never learn it. Sending or loading a big file will need its own limit. A signal the caller passes still cancels the request, and that cancel does not count as a lost connection. The limit is a timer, cleared once the answer starts, so a body that is still arriving is not cut off; it needs neither `AbortSignal.timeout` nor `AbortSignal.any`, which older Safari lacks.
- **Live updates.** `SignedInFrame` holds the device's one `LiveConnection` (`src/liveUpdates/`), whose address is the character session's live-updates link. A page listens with `useLiveSignal('inbox' | 'feed' | 'storage' | 'alerts', …)` and never connects by itself. Tests give the frame a `FakeLiveUpdates` through `LiveUpdatesContext`, or wrap it in `QuietLiveUpdates`.
- **New arrivals.** `NewArrivalsNotice` (`src/arrivals/`) compares the feed and the newest inbox messages with those it first read, or had at the last **×** ([SPEC-61](../specifications/SPEC-61-new-message-notice.md)). It reads them for itself, so a test of a page that shows one of them sees two reads. Breach alerts come first in it ([SPEC-70](../specifications/SPEC-70-breach-alerts-and-tracking.md)): the server says which are new, and **×** tells it that they were seen (`useNewAlerts`).
- **Presses.** `usePresses` (`src/signedIn/`) remembers how the last press began, so that a tap that closes the pane, or a drag out of a panel, does nothing else.
- **Rules.** Animate only `transform`, `opacity` and `clip-path`, except `brightness` for dimming and flashes, and the `height` of the one part that changes size. Start every animation with `animate` (`src/hud/animate.ts`), never with `element.animate`: it works around a fault in Chrome that makes part of a page ignore input ([SPEC-62](../specifications/SPEC-62-web-client-panel-ignores-input.md)). Check `canAnimate` before it; without it, change at once, and never wait for an animation that cannot play. Keyframes and transitions go in `src/styles/motion.css` and `signedIn.css`; `tests/hud/motionStylesheet.test.ts` checks them. jsdom plays no animations, so check motion by hand in a browser.

## Siren behavior

The application starts from the configured API root, follows its advertised latest-version link, and renders navigation only from links with the Siren navigation relation. Selecting a destination routes within the SPA while the API client fetches the advertised `href`. Resource classes and properties remain resource data; they are not interpreted as React component names. Unknown properties are rendered as text, while unknown relations are ignored.

Resource/action targets must remain on the configured same-origin API path. The client never executes an action automatically. It renders supported JSON actions as labelled forms and submits only the advertised fields; unsupported methods, media types, or field types are not executable. Server authorization remains authoritative, and stable Siren error codes are localized rather than interpreting server prose. The selected English/Italian locale is stored locally when browser storage is available and is sent to the API through `Accept-Language`.

The current backend exposes only API discovery roots, so the shell displays the connection state and an empty navigation message until feature endpoints advertise destinations. This task builds the frontend independently; integration of the production asset directory into the self-hosted application is part of the later deployment specification.

## Formatted texts

`src/content/` shows and edits content Markdown; every player screen with such a text reuses it ([WEBFORM-34](../specifications/legacy-features/webforms/WEBFORM-34-contacts.md)).

- The server parses the text and sends a block tree ([Siren API profile](siren-api-profile.md)). `ContentDisplay` draws it with React elements. Never parse Markdown or insert HTML in the client.
- `ContentEditor` takes the text and a `requestPreview` function that calls the screen's own preview action. `useContentPreview` asks 400 ms after typing stops, keeps one request in flight and drops late answers.
- `ContentDisplay` draws a `media` block as a picture or a video when the screen passes `mediaAddress`, built from the resource's `media-content` link (`/api/v1/device/media/{mediaId}/content`). Without it, the block shows its text ([WEBFORM-08](../specifications/legacy-features/webforms/WEBFORM-08-personal-files.md)).

`ContentTreeView` (`src/content/`) draws a tree of folders and files that expands, collapses and sorts; the Storage and the datapads share it, and `contentTree.ts` orders its rows.

## Hacking challenges

`HackingChallengeLayer` (`src/hacking/`) is the only screen part that plays a hacking challenge ([SPEC-64](../specifications/SPEC-64-hacking-challenge-screen.md)). A feature opens it with its target and goes on in `onOpened`.

- Pass `level` only when the server sent it, and `takesPlug` when the target accepts plugs. A challenge that is no break-in, such as tracking, passes its own `words`. `errors.nothingToTrack` is no fault: the panel shows it as a warning with only **Close**.
- `RunningChallengeOffer` offers to go on after a reload. Put it on the page of the target, and pass the address it gives as `continued`. It asks the server once: take it away when the panel opens, and put it back in the panel's `onGone`, not in `onClose`, because a give-up may still be under way then.
- `onGone` also tells how it ended. Load the target again there unless it is `notOpened`: a last key can win while the player leaves, when `onOpened` is not called any more, and `unknown` means that no answer told the end. A panel opened again waits for the clean-up of the last one (`PanelCleanUps`), and `onGone` is then called once for both, also when they had different targets; a page with several loads them all again. The clean-up is kept in the session's memory (`useSessionCleanUp`), so a new panel and the offer wait for it after a page change too.
- `useHackingChallenge` holds the stages from the start to the end. `ChallengeKeySender` numbers the keys, keeps each one until the server has taken it, and sends it again as often as needed.
- `TheatricalHackingSimulation` draws the game and knows nothing of the server. The demonstration page uses it too.
- Tests and stories use `FakeHackingChallenges` and the sample page `HackingTargetPage`. `openHackingChallenge.tsx` can slow down or cut the connection.

## Hacking access

`HackingAccessPage` (`src/breaches/`) is a screen before sign-in until the hacker has said who they are, and then has the frame of the signed-in pages (`SignedInScreen`) with **Leave** in the bar and no Navigation pane ([SPEC-68](../specifications/SPEC-68-network-breach.md)).

- `useHackingSession` reads the session every 30 seconds, also in the background, because the server ends it after 2 minutes of silence. A lost request changes nothing on the page and is repeated after 5 seconds, because browsers slow the regular reads of a hidden tab down to one a minute.
- A closed connection shows “The connection was closed.” with a link to the sign-in screen. The page never opens that screen by itself, because that would sign out a character who signed in on the device meanwhile, in another tab.
- **Leave** goes through `useLeave`, so it asks during a challenge and with unsaved text. A form or a challenge inside the breach needs nothing more than `useUnsavedText` or `HackingChallengeLayer`.
- The query of the address keeps the place among the news and the nodes: `story` for the open story, `plant` while a story is planted, `page`, `search`, `node` for the open node, `file` for the open file of a Storage, and `view=sent`, `messages` (the page) and `message` for the messages of an inbox. So a reload and the browser's Back button work ([WEBFORM-16](../specifications/legacy-features/webforms/WEBFORM-16-network-account-list.md)). A new hacking session starts without it.
- `NodeChallenge` plays for a protected node, folder, file, message or story from above the page, so its panel stays in front while the open node comes in behind it. It goes to the node only after the game has ended, because a running game stops every navigation.
- `BreachNodes` reads the list again when the hacker comes back to it, after each challenge, and when a wait is over.
- `BreachStorage` shows the tree of an open Storage, or one of its files ([WEBFORM-11](../specifications/legacy-features/webforms/WEBFORM-11-hacked-files.md)). A file just hacked waits until the challenge's panel is closed, so that the hacker sees its text decode.
- `BreachInbox` shows the two views of an open inbox, or one of its messages ([WEBFORM-12](../specifications/legacy-features/webforms/WEBFORM-12-hacked-inbox.md)), with the row and the heading of the player's own mailbox (`MessageOrigin.tsx`). A message is asked for by its own address, because newer messages may have moved it to another page of the list.
- `BreachStoryView` shows a story of the breached network with its neighbours, and `BreachStoryForm` changes it ([WEBFORM-14](../specifications/legacy-features/webforms/WEBFORM-14-hacked-news.md)). The list and the text are those of the news feed (`HeadlineListPanel`, `StoryText`), with the mark **Flagged as fake**. No live signal reaches a hacker, so `useReadAgainWhenDue` reads the list again when a story starts or ends, as it does for the feed.
- `BreachPlantingView` plays for the news service of the network and then shows `PlantedStoryForm`, where a hacker plants a story ([SPEC-56](../specifications/SPEC-56-planting-fake-news.md)). It goes back to the news only after the form has let go of its text, or the page would ask whether to save it. `useShowsPlanted` keeps in the session's memory that the news must say so.
- `useDatapadCopies` copies something open to the chosen datapad. It keeps the request id of each item, attachment and datapad for as long as the breach is on screen, so repeating a copy whose answer was lost makes no second file. Show its result with `DatapadCopyNotice`.
- `BreachedNetworkPage` holds the places inside the breach. Give each request `isLostAccess`, which closes the page when the connection is over.
- Tests and stories use `FakeBreaches`, and `BreachTestPlace` for a challenge and a form inside the breach.
- `RemoteHackingPage` shows a network breached through a bridge ([SPEC-50](../specifications/SPEC-50-remote-hacking-bridges.md)), from `RemoteHackingSection` on the Computer screen. It is a page of the signed-in character, but `SignedInFrame` does not draw its own bar and Navigation pane around it, because it has the look of the breached network and **Leave**. The session's memory stays (`useMemoryOf`), so an unsent draft is still there afterwards. Every way out goes to the Computer screen, never to a sign-in screen, which would sign the character out.

## Client request ids

`ClientRequests` (`src/api/clientRequests.ts`) keeps the client's side of the request id rules in the [event-sourced domain](event-sourced-domain.md) document. Keep one per screen, so that it remembers a request whose answer never arrived.

- Call `settle(command)` first, then `send(command)`. `settle` closes an unanswered request that the new command does not repeat, and returns what it had done; change the command to fit before sending it. `src/contacts/contactCommands.ts` shows how.
- Only a 4xx answer counts as a refusal. After a 5xx, an unreadable answer or no answer, the change may have been saved, so the id is kept.
- It never sends anything by itself.
- Every **Save to Storage** uses `useStorageCopies` and `StorageCopyNotice` (`src/storage/storageCopies.tsx`).

## Version

The web client's version is baked in at build time by `scripts/app-version.mjs`, which Vite, Vitest and Storybook load: the `<Version>` of `Directory.Build.props`, then `+` and the first 7 characters of the commit, the same form the server reports. Change the version only in `Directory.Build.props`. The script does not run `git`: it reads the commit from Git's own files, `HEAD` and then the branch file or `packed-refs`, following a worktree's `.git` file and `commondir`. The `SOURCE_COMMIT` environment variable, when set, names the commit instead; set it to the commit the server was built from. A build without a `.git` gets the bare version. A checkout whose commit it cannot read this way, such as one with reftable ref storage, stops `vite build` and `storybook build` with an error rather than bake a version that would not match the server's; set `SOURCE_COMMIT` to build from such a checkout. Tests and the development servers go on with the bare version.

## Device registration

Every page except `/device-registration`, `/about` and the test pages first checks that this browser is a registered device, and sends it to `/device-registration` when it is not. See [device registration](device-registration.md).

## Routes

| Address | Screen |
|---|---|
| `/networks` | Network selection; `/` and unknown addresses open it |
| `/networks/{code}/sign-in` | One network's sign-in screen ([network sign-in](network-sign-in.md)) |
| `/networks/{code}/create-credentials` | Creates a character's username and password with its access code ([network sign-in](network-sign-in.md)) |
| `/networks/{code}/hacking-access` | Lets a hacker in to the network: who they are, its challenge, and then the breached network ([network sign-in](network-sign-in.md#hacking-access)) |
| `/networks/{code}/home` | The signed-in character's home, with a tile for each [feature](network-sign-in.md#character-features) it may open |
| `/networks/{code}/contacts` | The character's contacts: list, search, details, form and removal ([WEBFORM-34](../specifications/legacy-features/webforms/WEBFORM-34-contacts.md)) |
| `/networks/{code}/storage` | The character's personal files: the Storage tree, sorted by name or date, and its folders and files ([WEBFORM-08](../specifications/legacy-features/webforms/WEBFORM-08-personal-files.md)). Under the title, `NodeProtection` shows the level of the whole Storage, or **Not protected**, with **Encrypt** ([SPEC-69](../specifications/SPEC-69-inbox-and-storage-protection.md)); it reloads on the player hub's `storageChanged` signal |
| `/networks/{code}/datapads` | The datapad reader: scanning a card or typing the access code, then the opened datapad's tree and its files ([WEBFORM-17](../specifications/legacy-features/webforms/WEBFORM-17-manual-datapad-reader.md), [WEBFORM-18](../specifications/legacy-features/webforms/WEBFORM-18-qr-datapad-reader.md)). The open datapad, its open folders and its sort are kept until the character signs out or the page is reloaded. A read-only datapad is marked (`ReadOnlyMark`, shared with the Computer), and a read-write one offers **Delete** (`DatapadItemDeletion`, [SPEC-66](../specifications/SPEC-66-datapads-as-drives.md)); `useDeletionRequests` keeps an unanswered delete across pages |
| `/networks/{code}/identify-item` | Scans an item card, or takes the code typed from it, and shows the item, for every signed-in character ([WEBFORM-19](../specifications/legacy-features/webforms/WEBFORM-19-identify-item.md)). The item opens in front of the scan panel, which goes back to its buttons (`CodeEntry`, shared with Datapads), and a picture that cannot be loaded is left out. The running identification opens there first ([SPEC-63](../specifications/SPEC-63-identification-wait.md)); it follows the rules of Medical analysis for the wait, and both use `useWaitedResult` (`src/waiting/`) |
| `/networks/{code}/identify-substance` | Scans a substance card, or takes the code typed from it, and shows the substance, for characters the server offers it to ([WEBFORM-20](../specifications/legacy-features/webforms/WEBFORM-20-identify-substance.md), [WEBFORM-21](../specifications/legacy-features/webforms/WEBFORM-21-identify-toxin.md)). It is the same screen as Identify item (`IdentifyCardPage`); a `CardKind` gives each its relation, action, card class, words and facts |
| `/networks/{code}/medical-analysis` | Analyses a blood sample by scanning a character's card, or a sample by its code, typed or scanned, for characters the server offers it to ([WEBFORM-06](../specifications/legacy-features/webforms/WEBFORM-06-manual-medical-analysis.md), [WEBFORM-07](../specifications/legacy-features/webforms/WEBFORM-07-qr-medical-analysis.md)). The running analysis and its result open in front of the code entry (`CodeEntry`, whose scanner here has the **Scanner input** field, because character cards print no code to type). The result is asked for after the seconds the server says are left, never by the device's clock, and leaving the page stops a running analysis |
| `/networks/{code}/biochemistry-lab` | Scans ingredient cards, or takes the codes typed from them, onto the bench and makes a toxin or a drug, for characters the server offers it to ([WEBFORM-23](../specifications/legacy-features/webforms/WEBFORM-23-biochemistry-lab.md)). `WorkbenchPage` (`src/workbenches/`) is the same for every workbench; a `WorkbenchKind` gives each its relation and title. The attempt and its result open in front of the bench and follow the rules of Medical analysis for the wait. The cards on the bench are kept in the session's memory, so another page does not lose them; a start whose answer was lost is closed before other cards are used |
| `/networks/{code}/medical-chemistry-lab` | The same screen for the medical chemistry lab, which makes medicines, with a bench of its own ([WEBFORM-24](../specifications/legacy-features/webforms/WEBFORM-24-chemistry-lab.md)) |
| `/networks/{code}/technical-workbench` | The same screen for the technical workbench, which takes item cards and makes items, with a bench of its own ([WEBFORM-25](../specifications/legacy-features/webforms/WEBFORM-25-technical-workbench.md)). Its result shows the facts of Identify item (`ItemFacts`) |
| `/networks/{code}/my-products` | What the character made at every workbench, with the pickup codes ([WEBFORM-23](../specifications/legacy-features/webforms/WEBFORM-23-biochemistry-lab.md)). `?all=true` also lists the collected and cancelled ones, with every state, and `?page=` names the page. A workbench passes the list's address on in the navigation state, because the session links it only while there is something to collect |
| `/networks/{code}/computer` | A section for each skill. **Breach alerts** (`BreachAlertsSection`, [SPEC-70](../specifications/SPEC-70-breach-alerts-and-tracking.md)) comes first: it lists the alerts and what was found, marks them as seen, and plays the tracking challenge in a `HackingChallengeLayer`. **Hack a datapad** (`DatapadHackingSection`, [SPEC-37](../specifications/SPEC-37-datapad-hacking.md)) opens a datapad by its card or code and shows its padlocks; pressing one plays the challenge in a `HackingChallengeLayer`, and **Read in Datapads** opens the same datapad on `/datapads` through the session's memory. There a hacked file decodes the first time (`ContentDisplay` with `isDecoding`). **Encrypt a datapad** (`DatapadEncryptionSection`, [SPEC-67](../specifications/SPEC-67-datapad-encryption.md)) opens one the same way (`useComputerDatapad`), and the show-only minigame saves the chosen level. Each of the two sections reads its datapad again after a change in the other. Encryption requests of other characters: the code is scanned or typed, the helper chooses the level, then the show-only minigame approves the request ([WEBFORM-22](../specifications/legacy-features/webforms/WEBFORM-22-computer-console.md), [CROSSCUT-04](../specifications/CROSSCUT-04-hacking-simulation-rules-update.md)). The number of keys follows from the settings that come with the opened request. The owner's side is a pop-over on `/storage` and `/mailbox` (`useEncryptionRequest`), which checks its request every 3 seconds and cancels it when it closes; the mailbox keeps it for **Back to message** |
| `/networks/{code}/mailbox` | The character's messages: the Inbox and Sent views, a message, the compose panel and Add to contacts ([WEBFORM-33](../specifications/legacy-features/webforms/WEBFORM-33-messages.md)). `?view=sent`, `?page=` and `?message=` name the place, so Back and a reload return to it; it reloads on the player hub's `inboxChanged` signal. Under the title, `NodeProtection` shows the level of the inbox, as on `/storage`. **Save to Storage**, here and on `/datapads`, asks first only when the server refuses the copy as less protected (`useStorageCopies`) |
| `/networks/{code}/news` | The active news of the network: the headlines and a story ([WEBFORM-36](../specifications/legacy-features/webforms/WEBFORM-36-news-feed.md)). `?story=` names the open story, so a reload returns to it; it reloads on the player hub's `feedChanged` signal, and after the wait the server gives until a story starts or ends, never by the device's clock. `StoryFlagging` asks, sends the check, and says when there was no proof ([SPEC-71](../specifications/SPEC-71-flagging-fake-news.md)); the open story is read again when its headline's `isFlaggedAsFake` differs, and the question closes when the story can no longer be checked |
| `/device-registration` | Device registration |
| `/about` | Product name, web client and server versions, copyright, licence and links ([WEBFORM-37](../specifications/legacy-features/webforms/WEBFORM-37-about.md)); every player screen's bar links to it, except in a [hacking session](network-sign-in.md#hacking-access), whose connection closes when its page is left |
| `/api-browser` | The generic Siren API browser described above |
| `/theatrical-hacking-test`, `/theme-backgrounds-test` | Test pages; the QR scanner's states are the Storybook `Scanning/QR capture` stories |
