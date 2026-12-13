# SPEC-53: Sci-fi HUD look for the player web client

## Purpose and scope

The Management application has a dark sci-fi HUD look: cyan-edged panels and buttons with cut corners on a black-blue backdrop ([Avalonia management application](../architecture/avalonia-management-app.md), `Management/src/Styles`). The player screens of the web client still use a flat teal look. This specification gives every player page of the web client the same kind of HUD look, coloured by the network's theme ([SPEC-46](SPEC-46-theme-backgrounds-and-colours.md)). Every network gets the same frames and layout; only the colours change when a player switches to a different network.

Requested by the user on 2026-12-13, during the backlog grooming after row 55, with a reference picture of sci-fi HUD frames: cut-corner panels, corner brackets, title tabs, and tick and stripe trims in shades of one colour on a dark backdrop.

Only the player-facing React web client changes. The Management application stays as it is, in its fixed cyan look. The backend and the API do not change.

## Product model

Approved with the user on 2026-12-13.

### Colours

- Networks keep choosing one of the seven themes; there are still no free colours ([MANAGER-11](legacy-features/manager-tabs/MANAGER-11-networks.md)).
- A theme's **light** colour plays the part of the Management application's cyan: frame lines, headings, and glow. Its **base** colour is the dark end of the scale. Every other shade is derived from these two.
- The shades have the same roles as the Management application's palette (`HudResources.axaml`): backdrop, panel, side panel, inset, button, hover, pressed, line, dim line, text, bright text, heading, muted text, dot grid, and stripe.
- Shades are not picked by hand. A script in `Themes/` reads `themes.json` and derives each theme's shades by stepping lightness in OKLCH while keeping the theme's hue. It writes one block of CSS custom properties per theme, selected by a `data-theme` attribute. Like the backgrounds, its output is committed, and `npm run themes:check` fails when the output is out of date.
- Success, warning, and error colours are the same in every theme, so their meaning does not depend on the network.
- Every text and background pair in every theme reaches a contrast ratio of at least 4.5:1. The script checks this and fails when a pair falls short, so a theme such as Grey (dull light colour), Green (neon light colour), or Yellow cannot ship hard to read.

### Which colours a page uses

- A page for one network (sign-in, character home, and every later player page) uses that network's theme.
- Pages where no network has been chosen yet, such as device registration, use Blue, the fallback theme of SPEC-46.
- On network selection each tile uses its own network's theme, and the page around the tiles uses Blue.
- `/api-browser` and the test pages (`/qr-capture-test`, `/theatrical-hacking-test`, `/theme-backgrounds-test`) pick up the Blue look through the shared styles, but no work is planned to restyle them.

### Frames

The first set of frames, all drawn in CSS:

- a panel with cut corners;
- a frame with corner brackets;
- a panel with a title tab;
- a button with cut corners;
- a text field;
- tick and stripe trims.

Circles, chevrons, and other shapes in the reference picture come later, only when a screen needs them.

- A cut-corner frame is two layers: an outer shape in the line colour and an inner shape, 1 pixel smaller, in the fill colour. `clip-path` alone would cut off the border, and newer CSS such as `corner-shape` is not available on low-cost tablets.
- Glow appears only on hover and keyboard focus, because a constant glow slows low-cost tablets.
- Panel fills are dark and mostly opaque, so text stays readable over any background, including an uploaded image of any colour.
- The network's background image ([SPEC-46](SPEC-46-theme-backgrounds-and-colours.md), or the uploaded image) stays behind the frames.

### Text and motion

- No sci-fi font is added. Like the Management application, the web client uses the system font, with headings and buttons in upper case and with wider letter spacing.
- The look adds hover and focus effects only, no slide or drop animations. With the device's reduced-motion setting on, nothing moves.

### Pages

- Every existing player page moves to the new look: device registration ([SPEC-41](SPEC-41-device-registration.md)), network selection ([WEBFORM-39](legacy-features/webforms/WEBFORM-39-network-selection.md)), network sign-in ([SPEC-43](SPEC-43-network-sign-in.md)), the character home placeholder, and the player shell around them.
- Every later row that adds a player page builds it with these frames and colours.
- The stories of [SPEC-52](SPEC-52-storybook.md) show each frame and each page in all seven themes.

## Acceptance criteria

- Every player page uses the HUD frames and the theme colours described above; no player page keeps the old flat teal look.
- Switching to a network with another theme changes only the colours: frames, sizes, and layout stay the same.
- The derived shades for all seven themes come from `themes.json` through the script, are committed, and are checked by `npm run themes:check`.
- Every text and background pair reaches 4.5:1 contrast in every theme.
- Device registration and the page around the network tiles use Blue; each network tile uses its own theme.
- Glow appears only on hover and focus, and nothing moves with reduced motion on.
- Storybook has a story for each frame, and the existing page stories show the new look in every theme.
- The Management application is unchanged.
- `react-web-client.md` describes the look, the colour roles, the frames, and how to add a theme colour.

## Verification

- `npm run check` and the CI Frontend checks pass, including the palette check and the story render test.
- Tests cover the theme chosen for each page (network theme, Blue before a network is chosen, each tile in its own theme) and a few derived shade values.
- Mutation checks: changing a colour in `themes.json` without running the script fails `themes:check`; a theme pair below 4.5:1 fails the contrast check.
- The user checks every player page in Storybook in all seven themes and approves the look by eye before the row is marked done, as for other visual work.
- The wiki screenshots of the restyled player pages are taken again in English and Italian.
