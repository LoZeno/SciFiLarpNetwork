import { describe, expect, it } from 'vitest';
import { networkBackgroundUrl, networkTheme, networkThemes } from '../../src/themes/networkThemes';

const backgroundFiles = Object.entries(
  import.meta.glob<string>('../../../Themes/backgrounds/*.svg', {
    eager: true,
    query: '?raw',
    import: 'default',
  }),
).map(([path, svg]) => ({ file: path.slice(path.lastIndexOf('/') + 1), svg }));

describe('network themes', () => {
  it('have the SPEC-46 colours', () => {
    const colours = networkThemes.map(({ name, base, light }) => ({ name, base, light }));

    expect(colours).toEqual([
      { name: 'blue', base: '#003F59', light: '#5EADE6' },
      { name: 'red', base: '#761C1C', light: '#E55F5E' },
      { name: 'green', base: '#1E8734', light: '#26F425' },
      { name: 'yellow', base: '#77761C', light: '#E7E763' },
      { name: 'amber', base: '#8A5A12', light: '#F2A93B' },
      { name: 'grey', base: '#4A5058', light: '#C8CDD2' },
      { name: 'purple', base: '#5A2A78', light: '#B47BE8' },
    ]);
  });

  it.each(['blue', 'red', 'green', 'yellow', 'amber', 'grey', 'purple'])(
    'gives a network with the %s theme and no uploaded image that theme’s background',
    (themeName) => {
      expect(networkBackgroundUrl(themeName)).toMatch(new RegExp(`/${themeName}\\.svg`));
    },
  );

  it('prefers the uploaded image over the theme background', () => {
    expect(networkBackgroundUrl('red', '/api/v1/network-images/42')).toBe(
      '/api/v1/network-images/42',
    );
  });

  it('falls back to Blue for an unknown theme', () => {
    expect(networkTheme('unknown').name).toBe('blue');
  });
});

describe('theme background files', () => {
  it('contain no SVG filters', () => {
    const withFilters = backgroundFiles.filter(({ svg }) => /<filter\b|\sfilter=/i.test(svg));

    expect(withFilters.map(({ file }) => file)).toEqual([]);
  });

  it('fill the screen anchored to the bottom right without stretching', () => {
    const anchors = backgroundFiles.map(
      ({ svg }) => /preserveAspectRatio="([^"]+)"/.exec(svg)?.[1],
    );

    expect(anchors).toEqual(backgroundFiles.map(() => 'xMaxYMax slice'));
  });

  it('exist for every theme', () => {
    const files = backgroundFiles.map(({ file }) => file).sort();

    expect(files).toEqual(networkThemes.map(({ name }) => `${name}.svg`).sort());
  });
});
