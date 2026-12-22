# SPEC-53: Sci-fi HUD look for the player web client

## Purpose and scope

The Management application has a dark sci-fi HUD look: cyan-edged panels and buttons with cut corners on a black-blue backdrop ([Avalonia management application](../architecture/avalonia-management-app.md), `Management/src/Styles`). The player screens of the web client still use a flat teal look. This specification gives every player page of the web client the same kind of HUD look, coloured by the network's theme ([SPEC-46](SPEC-46-theme-backgrounds-and-colours.md)). Every network gets the same frames and layout; only the colours change when a player switches to a different network.

Requested by the user on 2026-12-13, during the backlog grooming after row 55, with a reference picture of sci-fi HUD frames: cut-corner panels, corner brackets, title tabs, and tick and stripe trims in shades of one colour on a dark backdrop.

Only the player-facing React web client changes. The Management application stays as it is, in its fixed cyan look. The backend and the API do not change.

## Product model

Approved with the user on 2026-12-13. The dark shades, the role of base, and the contrast check were revised the same day after review on PR #88, also with the user's approval.

### Colours

- Networks keep choosing one of the seven themes; there are still no free colours ([MANAGER-11](legacy-features/manager-tabs/MANAGER-11-networks.md)).
- A theme's **light** colour plays the part of the Management application's cyan: frame lines, headings, and glow.
- The dark shades (backdrop, panel, side panel, inset, button, hover, pressed) use the **base** colour's OKLCH hue, at fixed low OKLCH lightness between 0.12 and 0.25, like the Management application's near-black `#03070C` to `#082232`. Their chroma is min(0.05, the light colour's chroma), so a near-grey theme stays neutral instead of turning navy. Each dark role has a fixed lightness, all with that hue and chroma: backdrop 0.12, inset 0.15, side panel 0.18, panel 0.20, button 0.15, hover 0.20, and pressed 0.25. Hover and pressed are lighter than the button, in 0.05 steps: clamping and 8-bit rounding near black shrink a step, and 0.05 keeps the smallest emitted step at 0.047 (exactly 0.04 apart would emit only 0.036).
- The light-side roles use the **light** colour's OKLCH hue:
  - line is the light colour itself;
  - heading (also used for button labels and links) is the light colour, made lighter in steps of 0.01 OKLCH lightness only until it reaches 4.5:1 on a 75% opaque panel over `#D9D9D9`, the lightest tone of the main plate in the standard backgrounds (changed with the user on 2026-12-17; it was the light colour itself before). This changes Blue (`#6EBDF7`), Red (`#FF928E`), and Purple (`#D79EFF`); the other four themes already pass and keep their light colour;
  - text is L 0.88 with chroma min(0.04, light chroma);
  - bright text, and focus, are L 0.95 with chroma min(0.03, light chroma);
  - muted text is half the light colour's chroma, at the light colour's lightness held between 0.72 and 0.78, so it stays dimmer than text;
  - dim line is L 0.60 with chroma min(0.08, light chroma);
  - dot grid is L 0.30 in the dark shades' hue and chroma, and stripe is white at 4% opacity, like the Management application. Both are decoration without meaning and are not in the contrast check. The base colour is not used as a backdrop: the base colours are mid-tones, and the light colour on base reaches only about 3:1 for Red, Green, Yellow, Amber, and Purple.
- The **base** colour keeps its [SPEC-46](SPEC-46-theme-backgrounds-and-colours.md) role: fills for the main action button, the network name bar, and the network chips, with white text (at least 4.59:1 in every theme). The main button's hover and pressed fills darken base by 0.05 and 0.10 OKLCH lightness (smallest emitted step 0.043), never lighten it: lightening Green's base by 0.04 already drops white text to about 3.9:1.
- Every base-filled frame (the main button, the network tiles' name bars, the network chips, and the network name bar) has its outer line in the bright text colour, not the light colour: the light colour on base reaches only 2.96:1 for Amber, while bright text on base and its darkened fills reaches at least 4.01:1 (Green) in every theme.
- Every shade is therefore a darker or lighter version of the theme's colour. The shades have the same roles as the Management application's palette (`HudResources.axaml`): backdrop, panel, side panel, inset, button, hover, pressed, line, dim line, text, bright text, heading, muted text, dot grid, and stripe, plus a **focus** role with the bright text colour's value and a **disabled** role (see below).
- Shades are not picked by hand. A script in `Themes/` reads `themes.json` and derives each theme's shades in OKLCH as above. A colour outside sRGB is brought in by clamping each sRGB channel to [0, 1] after converting from OKLCH, not by reducing chroma; the measured values below assume this. Every check below measures the 8-bit hex values the script emits. It writes one block of CSS custom properties per theme, selected by a `data-theme` attribute. Like the backgrounds, its output is committed, and `npm run themes:check` fails when the output is out of date.
- The generated blocks are the only source of theme colours in the web client. `--theme-base` and `--theme-light` move into them. `NetworkBackground` stops setting them inline and sets `data-theme={networkTheme(theme).name}` on its wrapper instead; that one place themes every network page, every network selection tile, and `/theme-backgrounds-test`.
- CSS custom properties reach only descendants, so the focusable element of a network tile carries the tile's resolved `data-theme` itself: today the tile's `Link` wraps `NetworkBackground`, so the `Link` sets it too. Its focus ring, pressed line, and glow wrapper then use the tile's own theme, not the page's Blue.
- States shown before the network is resolved (network list loading or failed, network not found) use Blue. Once the network is known, every state of its page, including loading and failure states such as character home's session loading and session failure, takes the network's theme: before sign-in inside `NetworkScreen`, and for a signed-in character inside `SignedInScreen` ([SPEC-58](SPEC-58-web-client-layout-and-navigation.md)).
- The `data-theme` value is always the name that `networkTheme()` has resolved, never the raw name from the API. A theme name the client does not know therefore gets the Blue shades, as [SPEC-46](SPEC-46-theme-backgrounds-and-colours.md) requires. The Blue block also applies at the root, so no element is ever left without theme colours.
- Success, warning, and error colours are the same in every theme, so their meaning does not depend on the network. A red error colour cannot stand apart from the Red theme's own red lines (the client's error accent `#ff6b6b` is only about 0.06 ΔE from Red's light colour), so every status message also carries an icon and a word such as "Error" or "Warning"; colour is never its only sign.
- The status colours are success `#3DFFA8` and warning `#FF8A3D`, the Management application's `HudOk` and `HudWarn`, and error `#FF6B6B`, the client's current error accent. They are defined once in `themes.json`, as a top-level `"status": { "success": "#3DFFA8", "warning": "#FF8A3D", "error": "#FF6B6B" }` beside the `themes` array, never as an item of it: the web client, the Management application, and the background script read every `themes` item as a theme, and ignore the new key. The script checks that every `themes` item is a theme with base and light colours; the script emits them into the root block and checks those same values, so the CSS and the check cannot drift apart. Measured on every dark fill in every theme, the lowest is error at 5.67:1.

### Contrast check

The script checks every theme and fails when a pair falls short, so a theme such as Grey (dull light colour), Green (neon light colour), or Yellow cannot ship hard to read.

- **Text, at least 4.5:1:** each text colour (text, bright text, heading, muted text) against each fill it is drawn on (backdrop, panel, side panel, inset, button, hover, pressed), the success, warning, and error colours against each of those fills, and white against base and the main button's hover and pressed fills. The script lists the pairs it checks.
- **Text on see-through boxes, at least 4.5:1:** over `#D9D9D9`, text, bright text, and heading on a 75% panel (lowest: Red heading, 4.50:1), and those, muted text, and the status colours on an 85% message (lowest: error on Blue, 4.52:1). `#D9D9D9` is the lightest tone of the main plate; small highlights in the artwork are lighter, and there a heading can drop to about 4.1:1. A white uploaded image can take a heading on a panel down to 3.89:1 (Red) and the error colour on a message to 4.15:1 (Blue). Muted text and status colours directly on a 75% panel are not checked: on a network's background they sit inside a nested box, which is darker, and elsewhere the page behind the panel is dark.
- **Themes stay apart:** the panel fills (L 0.20) of any two themes differ by at least 0.025 in OKLab (ΔE), a little above the roughly 0.02 that people can just notice. Measured on the emitted hex values, the closest pairs are Green and Yellow (0.032), Yellow and Amber (0.033), and Red and Amber (0.033). The limit is checked at the panel only: at L 0.12, clipping leaves Red and Amber 0.015 apart, so backdrops may look alike, and the theme shows in the lines and headings instead. With a fixed chroma of 0.05, Grey's panel would be the same navy as Blue's.
- **Non-text, at least 3:1:** line, dim line, and focus against each dark fill they touch (a text field's edge is the dim line, and a focused field's edge is focus), and each base-filled frame's line and focus against base and the main button's hover and pressed fills. A control placed inside a base-filled frame, such as the language selector in the network name bar, has a bright text edge, and its edge against base is checked too (at least 4.01:1, Green); the dim line on base would reach only about 1.2:1 on Green and Yellow. All text inside a base-filled frame is white, including the language selector's label and value: bright text on base reaches only 4.01:1 on Green and 4.17:1 on Yellow. The selector has no fill of its own, so its text sits on base and the white-on-base pair covers it. A frame's line is measured against its own inner fill.
- **Disabled controls** have their own role and stay fully opaque, never faded with `opacity`: the inset fill (L 0.15), a dim-line edge instead of the line or bright line, muted text, and a not-allowed cursor. This applies to the main button too. Disabled controls are exempt from the 4.5:1 and 3:1 checks, as WCAG allows, but differ from the enabled button by both edge and text colour.
- **Button states:** button, hover, and pressed differ by at least 0.04 OKLCH lightness on the emitted hex, for the dark buttons and for the main button, and the script checks it. Touch tablets have no hover, so a press is also shown without relying on lightness: on `:active` the outer line switches to the bright text colour. The main button's line is already bright text, so its press shows as the 0.10 darker fill.
- Worked example: the worst case for text is the lightest fill, at L 0.25. With the chroma rule above (0.05, except Grey at 0.009), the light colour (the line, and the heading where it is not made lighter) reaches 4.75:1 on Red (`#361715`), the tightest theme, 5.38:1 on Purple, 6.51:1 on Blue, and 8:1 or more on the others; Grey's fill is a neutral `#1F2226`. On the same fills, the lowest muted text is Red's `#D4908C` at 6.33:1, the lowest text 11.1:1, and the lowest dim line Red's `#AB6D69` at 3.97:1. At L 0.30, Red falls to 4.06:1 and Purple to 4.61:1, so the fills stay at or below 0.25. Unlike the Management application, whose hover and pressed fills reach about 0.33 and 0.44, all button states fit inside that band.

### Which colours a page uses

- A page for one network (sign-in, character home, and every later player page) uses that network's theme.
- Pages where no network has been chosen yet, such as device registration, use Blue, the fallback theme of SPEC-46.
- On network selection each tile uses its own network's theme, and the page around the tiles uses Blue.
- On the registered-device screen ([SPEC-41](SPEC-41-device-registration.md)) each network chip carries its own resolved `data-theme` and is filled with that theme's base colour, like the tiles, while the rest of the page stays Blue. The chips stop setting their colour inline.
- `/api-browser` and `/theatrical-hacking-test` pick up the Blue look through the shared styles, but no work is planned to restyle them. `/theme-backgrounds-test` keeps showing the selected theme's background and colours through `NetworkBackground`'s `data-theme`.

### Frames

The first set of frames, all drawn in CSS:

- a panel with cut corners;
- a frame with corner brackets;
- a panel with a title tab;
- a button with cut corners;
- a text field;
- tick and stripe trims.

Circles, chevrons, and other shapes in the reference picture come later, only when a screen needs them.

- A cut-corner frame is two layers: the shape in the fill colour, and over its edge a hollow ring, 1 pixel wide, in the line colour. The ring is hollow so that the line colour does not show through a see-through fill. `clip-path` alone would cut off the border, and newer CSS such as `corner-shape` is not available on low-cost tablets.
- `clip-path` also cuts away `outline` and `box-shadow`, so neither draws focus or glow on a cut-corner frame. On keyboard focus (`:focus-visible`) the ring switches to the focus colour and grows inward by 2 pixels, inside the clip, with no filter. The 2-pixel ring that changes was fill before and is focus colour after, so the change itself meets 3:1 (focus against every fill is checked); focus is not required to contrast with the 1-pixel line it replaces, because the ring's growth is what shows.
- A frame that is focused and pressed shows both: the 3-pixel focus ring and the pressed fill.
- Glow is a `filter: drop-shadow` on an unclipped wrapper around the frame, used only on hover and keyboard focus, because a constant glow slows low-cost tablets. Glow is never the only sign of focus.
- Boxes (panels, title tabs, the scanner, and status messages inside a panel) are 75% opaque, so the background shows through. A status message or loading box directly on a network's background is 85% opaque, because it holds status colours and muted text. (Both changed with the user on 2026-12-17; every fill that holds text was fully opaque before.) The palette script writes these fills as plain `rgb()` colours (`--hud-panel-box`, `--hud-side-panel-box`, `--hud-inset-box`, `--hud-message-box`), so the opacities live in one place and browsers without `color-mix()` draw them. Buttons, text fields, and base-filled frames stay fully opaque. A background lighter than `#D9D9D9`, such as a white uploaded image, lowers the contrast below what the check measures.
- On a page with a background image (every network page and network selection), all text sits inside a frame, never directly on the image. The backdrop colour holds text only where no image is shown.
- The network's background image ([SPEC-46](SPEC-46-theme-backgrounds-and-colours.md), or the uploaded image) stays behind the frames.

### Text and motion

- No sci-fi font is added. Like the Management application, the web client uses the system font, with headings and buttons in upper case and with wider letter spacing.
- The look itself adds hover, focus, and press effects only. [SPEC-58](SPEC-58-web-client-layout-and-navigation.md) adds the animations of panels, pages and small HUD parts (changed with the user on 2026-12-21; slide and drop animations were ruled out before). With the device's reduced-motion setting on, nothing moves.

### Pages

- Every existing player page moves to the new look: device registration ([SPEC-41](SPEC-41-device-registration.md)), network selection ([WEBFORM-39](legacy-features/webforms/WEBFORM-39-network-selection.md)), network sign-in ([SPEC-43](SPEC-43-network-sign-in.md)), the character home placeholder, and the player shell around them.
- Every later row that adds a player page builds it with these frames and colours.
- In [SPEC-52](SPEC-52-storybook.md) Storybook, the theme switcher goes through the same resolved-name path as the application, with no story-only override:
  - frame stories set `data-theme` from `networkTheme()` of the chosen theme, and show each frame at rest, focused, and pressed;
  - stories of network pages (sign-in, character home, and later pages) give their network the chosen theme in the fake API data, so the page resolves it as usual;
  - pages pinned to Blue (device registration and the page around the network tiles) show Blue whatever the switcher says; the network selection stories include one tile in each of the seven themes.

## Acceptance criteria

- Every player page uses the HUD frames and the theme colours described above; no player page keeps the old flat teal look.
- Switching to a network with another theme changes only the colours: frames, sizes, and layout stay the same.
- The derived shades for all seven themes come from `themes.json` through the script, are committed, and are checked by `npm run themes:check`.
- In every theme, the checked text pairs reach 4.5:1 and the checked non-text pairs reach 3:1.
- Boxes are 75% opaque, messages directly on a network's background are 85% opaque, buttons, text fields, and base-filled frames are fully opaque, and on pages with a background image all text sits inside a frame.
- No player control uses `opacity` for its disabled state; disabled controls use the opaque disabled role.
- Loading and failure states of a known network render in its theme, inside `NetworkScreen` before sign-in and inside `SignedInScreen` for a signed-in character ([SPEC-58](SPEC-58-web-client-layout-and-navigation.md)); states before the network is resolved use Blue.
- `status` is a top-level key of `themes.json`, and the script fails if a `themes` item is not a theme.
- `NetworkBackground` sets the resolved `data-theme` and no inline colours; `/theme-backgrounds-test` still shows each theme's colours.
- Theme colours come only from the generated blocks; no component sets them inline. A network whose theme name the client does not know shows the Blue shades.
- Device registration and the page around the network tiles use Blue; each network tile and each network chip on the registered-device screen uses its own theme.
- The dark shades use the base colour's hue with chroma min(0.05, the light colour's chroma), and the panel fill sits at L 0.20.
- Measured on the emitted hex values, the panel fills of any two themes differ by at least 0.025 OKLab ΔE, and Grey's dark shades are neutral.
- The status colours are defined once in `themes.json`, success, warning, and error text reaches 4.5:1 on every fill in every theme, and every status message has an icon and a word as well as its colour.
- The palette has a focus role. A focused frame shows a 3-pixel ring in the focus colour; focused and pressed together show the ring and the pressed fill.
- The main button's hover and pressed fills darken base, and white text on them reaches 4.5:1 in every theme.
- Glow appears only on hover and focus, and nothing moves with reduced motion on.
- Button, hover, and pressed differ by at least 0.04 OKLCH lightness on the emitted hex in every theme, for the dark buttons and the main button; a pressed dark button also changes its line colour.
- Every base-filled frame has its line in the bright text colour, and that line and focus reach 3:1 against base and the main button's hover and pressed fills.
- A focused cut-corner frame shows a focus indicator inside its clip, without relying on glow.
- Storybook has a story for each frame at rest, focused, and pressed, in every theme. Network page stories show the new look in every theme; pages pinned to Blue show Blue.
- The Management application is unchanged.
- `react-web-client.md` describes the look, the colour roles, the frames, and how to add a theme colour.

## Verification

- `npm run check` and the CI Frontend checks pass, including the palette check and the story render test.
- Tests cover the theme chosen for each page (network theme, Blue before a network is chosen, each tile and each registered-device chip in its own theme), an unknown theme name rendering with the Blue shades, and a few derived shade values.
- Mutation checks: changing a colour in `themes.json` without running the script fails `themes:check`; the contrast check fails on a text pair below 4.5:1, on a line, field edge, control edge on base, or focus indicator below 3:1, on the text colour for base-filled frames switched from white to bright text, on button states closer than 0.04 lightness, and on two themes' panel fills closer than 0.025 ΔE (a fixed chroma of 0.05 for Grey fails it), and on a status colour below 4.5:1 on any fill.
- The tests run in jsdom, which neither applies stylesheets nor draws `clip-path`, so a test reads the shared stylesheet text instead: each cut-corner frame's `:focus-visible` rule sets the ring to the focus custom property and grows it by 2 pixels. That focus is actually visible is checked by eye in the focused frame stories.
- A test renders network selection and checks that each tile's focusable element carries the tile's own resolved `data-theme`.
- A test renders `NetworkBackground` and checks its resolved `data-theme` (an unknown name gives `blue`), replacing the current test of its inline colours.
- A component test renders each network page and network selection and checks that every text element sits inside a frame element.
- The user checks the frames and network pages in Storybook in all seven themes, and the Blue pages in Blue, and approves the look by eye before the row is marked done, as for other visual work.
- The wiki screenshots of the restyled player pages are taken again in English and Italian.
