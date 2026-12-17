import { blendOver, contrastRatio, fromOklch, isHex, oklabDistance, oklch } from "./colour.mjs";

export const defaultThemeName = "blue";

/** The fills text and lines are drawn on in the dark part of a page (SPEC-53). */
export const darkFills = ["backdrop", "panel", "sidePanel", "inset", "button", "hover", "pressed"];

/** The fills of the main button and every other base-filled frame. */
export const mainFills = ["main", "mainHover", "mainPressed"];

const minimumTextContrast = 4.5;
const minimumNonTextContrast = 3;
const minimumLightnessStep = 0.04;
const minimumThemeDistance = 0.025;

/** The opacity of boxes in the web client's hud.css, and the lightest silver of the standard backgrounds. */
const boxOpacity = 0.75;
const lightestBackground = "#D9D9D9";
const headingLightnessStep = 0.01;

const darkLightness = {
  backdrop: 0.12,
  inset: 0.15,
  sidePanel: 0.18,
  panel: 0.2,
  button: 0.15,
  hover: 0.2,
  pressed: 0.25,
  dotGrid: 0.3,
};

/**
 * Reads `themes.json`: its `themes` items must each be a theme with a name and base and light hex colours, and its
 * top-level `status` must give the success, warning, and error colours.
 * @throws {Error} listing every item that is not as required.
 */
export function readThemesFile(text) {
  const file = JSON.parse(text);
  const problems = [
    ...(Array.isArray(file.themes) ? file.themes : [null]).flatMap(themeProblems),
    ...statusProblems(file.status),
  ];
  if (problems.length > 0) {
    throw new Error(`themes.json is not valid:\n- ${problems.join("\n- ")}`);
  }
  return { themes: file.themes, status: file.status };
}

function themeProblems(item, index) {
  const isTheme =
    typeof item === "object" &&
    item !== null &&
    typeof item.name === "string" &&
    /^[a-z]+$/.test(item.name) &&
    isHex(item.base) &&
    isHex(item.light);
  return isTheme ? [] : [`themes[${index}] is not a theme with a name and base and light colours`];
}

function statusProblems(status) {
  return ["success", "warning", "error"]
    .filter((name) => !isHex(status?.[name]))
    .map((name) => `status.${name} is not a hex colour`);
}

const seeThroughPanel = (panel) => blendOver(panel, boxOpacity, lightestBackground);

/** The light colour, made lighter only as far as needed to read on a see-through panel over a light background. */
function headingColour(lightHex, panel) {
  const light = oklch(lightHex);
  const fill = seeThroughPanel(panel);
  let heading = lightHex.toUpperCase();
  let lightness = light.lightness;
  while (contrastRatio(heading, fill) < minimumTextContrast && lightness < 1) {
    lightness += headingLightnessStep;
    heading = fromOklch(lightness, light.chroma, light.hue);
  }
  return heading;
}

/** Derives every colour role of one theme from its base and light colours (SPEC-53). */
export function derivePalette(theme) {
  const base = oklch(theme.base);
  const light = oklch(theme.light);
  const darkChroma = Math.min(0.05, light.chroma);
  const dark = (lightness) => fromOklch(lightness, darkChroma, base.hue);
  const lightSide = (lightness, chroma) => fromOklch(lightness, chroma, light.hue);
  const brightText = lightSide(0.95, Math.min(0.03, light.chroma));
  const mutedText = lightSide(
    Math.min(0.78, Math.max(0.72, light.lightness)),
    light.chroma / 2,
  );
  const dimLine = lightSide(0.6, Math.min(0.08, light.chroma));
  const inset = dark(darkLightness.inset);
  const panel = dark(darkLightness.panel);

  return {
    base: theme.base.toUpperCase(),
    light: theme.light.toUpperCase(),
    backdrop: dark(darkLightness.backdrop),
    panel,
    sidePanel: dark(darkLightness.sidePanel),
    inset,
    button: dark(darkLightness.button),
    hover: dark(darkLightness.hover),
    pressed: dark(darkLightness.pressed),
    dotGrid: dark(darkLightness.dotGrid),
    line: theme.light.toUpperCase(),
    dimLine,
    text: lightSide(0.88, Math.min(0.04, light.chroma)),
    brightText,
    heading: headingColour(theme.light, panel),
    mutedText,
    focus: brightText,
    disabledFill: inset,
    disabledLine: dimLine,
    disabledText: mutedText,
    main: theme.base.toUpperCase(),
    mainHover: fromOklch(base.lightness - 0.05, base.chroma, base.hue),
    mainPressed: fromOklch(base.lightness - 0.1, base.chroma, base.hue),
    mainLine: brightText,
    onMain: "#FFFFFF",
  };
}

/** Derives the palette of every theme, keyed by theme name. */
export function derivePalettes(themes) {
  return Object.fromEntries(themes.map((theme) => [theme.name, derivePalette(theme)]));
}

function contrastChecks(kind, minimum, themeName, palette, foregrounds, backgrounds) {
  return foregrounds.flatMap(([foreground, colour]) =>
    backgrounds.map((background) => ({
      kind,
      subject: `${themeName}: ${foreground} on ${background}`,
      value: contrastRatio(colour, palette[background]),
      minimum,
    })),
  );
}

function roles(palette, names) {
  return names.map((name) => [name, palette[name]]);
}

function statusColours(status) {
  return Object.entries(status).map(([name, colour]) => [`status ${name}`, colour]);
}

function themeChecks(themeName, palette, status) {
  const lightness = (role) => oklch(palette[role]).lightness;
  const step = (lighter, darker) => ({
    kind: "lightness step",
    subject: `${themeName}: ${lighter} above ${darker}`,
    value: lightness(lighter) - lightness(darker),
    minimum: minimumLightnessStep,
  });
  const text = (foregrounds, backgrounds) =>
    contrastChecks("text", minimumTextContrast, themeName, palette, foregrounds, backgrounds);
  const nonText = (foregrounds, backgrounds) =>
    contrastChecks("non-text", minimumNonTextContrast, themeName, palette, foregrounds, backgrounds);

  return [
    ...text(roles(palette, ["text", "brightText", "heading", "mutedText"]), darkFills),
    ...text(statusColours(status), darkFills),
    ...text(roles(palette, ["onMain"]), mainFills),
    {
      kind: "see-through text",
      subject: `${themeName}: heading on panel over the lightest standard background`,
      value: contrastRatio(palette.heading, seeThroughPanel(palette.panel)),
      minimum: minimumTextContrast,
    },
    ...nonText(roles(palette, ["line", "dimLine", "focus"]), darkFills),
    ...nonText(roles(palette, ["mainLine", "focus"]), mainFills),
    step("hover", "button"),
    step("pressed", "hover"),
    step("main", "mainHover"),
    step("mainHover", "mainPressed"),
  ];
}

function distanceChecks(palettes) {
  const names = Object.keys(palettes);
  return names.flatMap((first, index) =>
    names.slice(index + 1).map((second) => ({
      kind: "theme distance",
      subject: `${first} panel and ${second} panel`,
      value: oklabDistance(palettes[first].panel, palettes[second].panel),
      minimum: minimumThemeDistance,
    })),
  );
}

/**
 * Measures every SPEC-53 rule on the emitted hex colours: text contrast, heading contrast on a see-through panel,
 * non-text contrast, button lightness steps,
 * and the distance between themes' panels. Each check reports its value, its minimum, and whether it passed.
 */
export function checkPalettes(palettes, status) {
  return [
    ...Object.entries(palettes).flatMap(([name, palette]) => themeChecks(name, palette, status)),
    ...distanceChecks(palettes),
  ].map((check) => ({ ...check, passed: check.value >= check.minimum }));
}

const kebab = (name) => name.replace(/[A-Z]/g, (letter) => `-${letter.toLowerCase()}`);

function declarations(palette) {
  const { base, light, ...hudRoles } = palette;
  return [
    `  --theme-base: ${base};`,
    `  --theme-light: ${light};`,
    ...Object.entries(hudRoles).map(([role, colour]) => `  --hud-${kebab(role)}: ${colour};`),
  ];
}

/** The generated stylesheet: one block of custom properties per theme, selected by `data-theme`. */
export function renderPaletteCss(themesFile) {
  const palettes = derivePalettes(themesFile.themes);
  const shared = [
    ":root {",
    ...Object.entries(themesFile.status).map(
      ([name, colour]) => `  --status-${name}: ${colour.toUpperCase()};`,
    ),
    "  --hud-stripe: rgb(255 255 255 / 4%);",
    "}",
  ];
  const blocks = Object.entries(palettes).map(([name, palette]) => {
    const selector =
      name === defaultThemeName ? `:root,\n[data-theme='${name}']` : `[data-theme='${name}']`;
    return [`${selector} {`, ...declarations(palette), "}"].join("\n");
  });
  const sections = [
    "/* Generated by Themes/build-palette.mjs from Themes/themes.json (SPEC-53). Do not edit. */",
    shared.join("\n"),
    ...blocks,
  ];
  return `${sections.join("\n\n")}\n`;
}
