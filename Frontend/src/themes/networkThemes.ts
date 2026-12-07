import themesFile from '../../../Themes/themes.json';

/** A network theme's colours and default background (SPEC-46). */
export interface NetworkThemeLook {
  /** The theme's stable API name, such as `blue`. */
  readonly name: string;
  /** Button fills and network names; text on it is white. */
  readonly base: string;
  /** Lights and highlights. */
  readonly light: string;
  /** URL of the theme's bundled SVG background. */
  readonly background: string;
}

const backgroundFiles = import.meta.glob<string>('../../../Themes/backgrounds/*.svg', {
  eager: true,
  query: '?url',
  import: 'default',
});

export const defaultNetworkThemeName = 'blue';

export const networkThemes: readonly NetworkThemeLook[] = themesFile.themes.map(
  ({ name, base, light }) => ({ name, base, light, background: backgroundUrl(name) }),
);

/** Returns the named theme, or Blue when the name is unknown. */
export function networkTheme(name: string): NetworkThemeLook {
  return (
    networkThemes.find((theme) => theme.name === name) ??
    networkThemes.find((theme) => theme.name === defaultNetworkThemeName) ??
    missingDefaultTheme()
  );
}

/** Returns the network's uploaded image when it has one, otherwise its theme's background. */
export function networkBackgroundUrl(themeName: string, uploadedImageUrl?: string): string {
  return uploadedImageUrl ?? networkTheme(themeName).background;
}

function backgroundUrl(themeName: string): string {
  const url = backgroundFiles[`../../../Themes/backgrounds/${themeName}.svg`];
  if (url === undefined) {
    throw new Error(`The ${themeName} theme has no background file.`);
  }
  return url;
}

function missingDefaultTheme(): never {
  throw new Error(`The ${defaultNetworkThemeName} theme is missing from themes.json.`);
}
