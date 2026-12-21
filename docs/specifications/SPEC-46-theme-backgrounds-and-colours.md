# SPEC-46: Theme backgrounds and colours

## Purpose and scope

Every network uses one of seven product-defined themes ([MANAGER-11](legacy-features/manager-tabs/MANAGER-11-networks.md)): Blue, Red, Green, Yellow, Amber, Grey, Purple. A network without an uploaded background image shows its theme's background image, so a newly created network looks finished from the start.

This specification defines each theme's background image and colours, used by the web client ([SPEC-41](SPEC-41-device-registration.md), [WEBFORM-39](legacy-features/webforms/WEBFORM-39-network-selection.md), [SPEC-43](SPEC-43-network-sign-in.md)) and the Management application.

Requested by the user on 2026-12-06, during the backlog grooming after Phase D.

## Source art and ownership

- The backgrounds are vector redraws of the four legacy Holonet3 backgrounds (`Holonet3/Images/Sfondi/*.jpg`, 1600 × 1200 pixels): a brushed-metal plate on the upper left, a coloured grid on the lower right split by a diagonal, a horizontal rod, coloured lights, and a large riveted disc with an emblem, plus a small embossed badge at the top left.
- The user and their colleagues made the original art for Holonet3 and own it. The redraws are released under this repository's licence.
- The legacy emblems are franchise symbols or the legacy "Holonet" name, which the [domain language](../architecture/domain-language-and-scope.md) rules out. Each redraw replaces its emblem with an original, franchise-neutral one. Reference pictures used while discussing the emblems are not copied or traced; every emblem is drawn new.

## Product model

> **Changed by [SPEC-53](SPEC-53-player-hud-look.md) (2026-12-13):** `themes.json` gains a top-level `status` key with the success, warning, and error colours, beside the `themes` array. A second script in `Themes/` derives every theme's HUD shades from its base and light colours and writes them as CSS blocks for the web client; it fails when a theme breaks the contrast or theme-distance checks, so a changed theme colour must pass them. In the web client, `NetworkBackground` sets the resolved `data-theme` instead of inline colours. The rules below are kept as the original model.

Approved with the user on 2026-12-06.

### Backgrounds

| Theme | Based on | Emblem |
|---|---|---|
| Blue | `holonet_new.jpg` | A four-pointed star with concave curved sides |
| Red | `repubblica_new.jpg` | A stylized phoenix with wings spread and its head turned to the left, made of sharp feather shapes |
| Green | `impero_new.jpg` | A heavy war-machine cogwheel: broad teeth and a hard, angular core, for the "perfect war machine" empire of many sci-fi settings |
| Yellow | `fpi_new.jpg` | Three nested octagons with a spoke from every corner to the centre; the 24 sections alternate between raised and sunken |
| Amber | Blue, recoloured | Four-pointed star |
| Grey | Blue, recoloured | Four-pointed star |
| Purple | Blue, recoloured | Four-pointed star |

- The badge at the top left shows the same emblem as the disc, small and embossed.
- Each background is one SVG file. It uses shapes and gradients only, with no SVG filters, so low-cost tablets draw it quickly; the brushed metal is suggested by gradients and is softer than in the originals.
- Raised and sunken parts, such as the octagon sections, are drawn with light and dark gradients.
- A background fills the whole screen without stretching, anchored to the bottom right, so the disc stays visible on a phone held upright.

### Colours

Each theme has a **base** colour (button fills, network names) and a **light** colour (lights, highlights). The first four were sampled from the legacy images: base from the lower grid, light from the lights.

| Theme | Base | Light |
|---|---|---|
| Blue | `#003F59` | `#5EADE6` |
| Red | `#761C1C` | `#E55F5E` |
| Green | `#1E8734` | `#26F425` |
| Yellow | `#77761C` | `#E7E763` |
| Amber | `#8A5A12` | `#F2A93B` |
| Grey | `#4A5058` | `#C8CDD2` |
| Purple | `#5A2A78` | `#B47BE8` |

- Text on a base colour is white. The web client and the Management application use the same values.
- Amber, Grey, and Purple backgrounds use their own base and light colours in place of Blue's.

### Where they are used

- Both clients read the colours and backgrounds from the shared `Themes/` folder; one script generates the seven SVG files from a shared layout, the four emblems, and the colours.
- The web client ships the seven SVG files with its other assets, with no network access needed. Until the network screens arrive (rows 51–55 of [SPEC-22](SPEC-22-implementation-order.md)), the `/theme-backgrounds-test` page shows each theme.
- The Management application's network dialog shows the theme's background when the network has no uploaded image, so administrators see what players see. It shows the uploaded image when there is one. The theme list shows each theme's colours.
- A theme name a client does not know is shown as Blue.
- The Management application draws SVG with `Svg.Controls.Skia.Avalonia` 12.2.0.2, the Avalonia 12 build of `Avalonia.Svg.Skia` (which stops at Avalonia 11). Checked under [SPEC-21](SPEC-21-offline-intranet-operation.md): it and its `Svg.Skia` packages are MIT, except `Svg.Custom` (MS-PL); all are redistributable NuGet packages restored at build time and need no activation. The app gives it only its own bundled files, which reference no external resources.

## Acceptance criteria

- Seven SVG backgrounds exist with the layout, emblems, and recolouring above; none contains a franchise symbol, the "Holonet" name, or a traced copy of a reference picture.
- The SVG files use no filters and fill the screen anchored to the bottom right without stretching.
- The theme colours match the table above in both clients.
- A network without an uploaded image shows its theme's background in the web client and in the Management application's network dialog; an uploaded image replaces it.
- Every asset works offline, and any new dependency is recorded under SPEC-21.

## Verification

- Web client tests cover the background chosen for each theme, the uploaded image taking precedence, and the colour values.
- Management-client tests cover the theme background in the network dialog, the uploaded image taking precedence, and the colour values.
- A test checks that every SVG file has no filter elements.
- The user approves each background by eye before the row is marked done, as for other visual work.
