import { describe, expect, it } from 'vitest';
import themesJson from '../../../Themes/themes.json?raw';
import { fromOklch, oklch } from '../../../Themes/colour.mjs';
import {
  checkPalettes,
  derivePalette,
  derivePalettes,
  readThemesFile,
  renderPaletteCss,
  type Palette,
  type PaletteCheck,
  type PaletteRole,
  type StatusColours,
} from '../../../Themes/palette.mjs';

const themesFile = readThemesFile(themesJson);
const palettes = derivePalettes(themesFile.themes);

function paletteOf(name: string): Palette {
  const palette = palettes[name];
  if (palette === undefined) {
    throw new Error(`No ${name} palette.`);
  }
  return palette;
}

function withRole(themeName: string, role: PaletteRole, colour: string) {
  return { ...palettes, [themeName]: { ...paletteOf(themeName), [role]: colour } };
}

function failedKinds(checks: readonly PaletteCheck[]): string[] {
  return [...new Set(checks.filter((check) => !check.passed).map((check) => check.kind))];
}

describe('readThemesFile', () => {
  it('reads the status colours from the top-level key', () => {
    expect(themesFile.status).toEqual({
      success: '#3DFFA8',
      warning: '#FF8A3D',
      error: '#FF6B6B',
    });
  });

  it('refuses a themes item that is not a theme', () => {
    const text = JSON.stringify({
      themes: [{ name: 'status', success: '#3DFFA8' }],
      status: themesFile.status,
    });

    expect(() => readThemesFile(text)).toThrow('themes[0] is not a theme');
  });

  it('refuses a file without a status colour', () => {
    const text = JSON.stringify({
      themes: themesFile.themes,
      status: { success: '#3DFFA8', warning: '#FF8A3D' },
    });

    expect(() => readThemesFile(text)).toThrow('status.error is not a hex colour');
  });
});

describe('derivePalette', () => {
  it.each([
    ['blue', 'panel', '#001929'],
    ['red', 'pressed', '#361715'],
    ['red', 'mutedText', '#D4908C'],
    ['red', 'dimLine', '#AB6D69'],
    ['grey', 'pressed', '#1F2226'],
    ['green', 'mainHover', '#007824'],
    ['blue', 'heading', '#6EBDF7'],
    ['red', 'heading', '#FF928E'],
    ['purple', 'heading', '#D79EFF'],
  ] as const)('gives %s the %s colour %s', (themeName, role, colour) => {
    expect(paletteOf(themeName)[role]).toBe(colour);
  });

  it.each(['green', 'yellow', 'amber', 'grey'])(
    'keeps the light colour for %s headings, which already read well',
    (themeName) => {
      expect(paletteOf(themeName).heading).toBe(paletteOf(themeName).light);
    },
  );

  it('keeps the light colour for lines when the heading is lighter', () => {
    expect(paletteOf('red').line).toBe('#E55F5E');
  });

  it('keeps Grey’s dark shades neutral', () => {
    expect(oklch(paletteOf('grey').panel).chroma).toBeLessThan(0.01);
  });

  it('puts the panel fill at OKLCH lightness 0.20', () => {
    expect(oklch(paletteOf('blue').panel).lightness).toBeCloseTo(0.2, 2);
  });

  it('uses the base colour’s hue for the dark shades', () => {
    const red = themesFile.themes.find((theme) => theme.name === 'red');
    const baseHue = oklch(red?.base ?? '').hue;

    expect(oklch(paletteOf('red').panel).hue).toBeCloseTo(baseHue, 1);
  });

  it('draws white text on base-filled frames', () => {
    expect(derivePalette({ name: 'any', base: '#003F59', light: '#5EADE6' }).onMain).toBe(
      '#FFFFFF',
    );
  });
});

describe('checkPalettes', () => {
  it('passes every rule for the shipped themes', () => {
    expect(failedKinds(checkPalettes(palettes, themesFile.status))).toEqual([]);
  });

  it.each([
    ['text', 'green', 'onMain', '#E3F4E2'],
    ['non-text', 'blue', 'line', '#1E3A4F'],
    ['non-text', 'red', 'dimLine', '#5A3A38'],
    ['non-text', 'blue', 'focus', '#1E3A4F'],
    ['non-text', 'amber', 'mainLine', '#F2A93B'],
    ['see-through text', 'red', 'heading', '#E55F5E'],
    ['see-through text', 'red', 'mutedText', '#B07A77'],
    ['lightness step', 'blue', 'hover', '#000F20'],
    ['lightness step', 'green', 'mainPressed', '#00731D'],
  ] as const)('fails a %s check when %s’s %s is %s', (kind, themeName, role, colour) => {
    expect(
      failedKinds(checkPalettes(withRole(themeName, role, colour), themesFile.status)),
    ).toEqual([kind]);
  });

  it('fails when Grey’s dark shades use a fixed chroma of 0.05', () => {
    const grey = themesFile.themes.find((theme) => theme.name === 'grey');
    const navyPanel = fromOklch(0.2, 0.05, oklch(grey?.base ?? '').hue);

    expect(
      failedKinds(checkPalettes(withRole('grey', 'panel', navyPanel), themesFile.status)),
    ).toEqual(['theme distance']);
  });

  it('fails when a status colour is below 4.5:1 on a fill', () => {
    const status: StatusColours = { ...themesFile.status, error: '#A03838' };

    expect(failedKinds(checkPalettes(palettes, status))).toContain('text');
  });

  it('fails when a status colour is below 4.5:1 only on a see-through message', () => {
    const status: StatusColours = { ...themesFile.status, error: '#F56262' };

    expect(failedKinds(checkPalettes(palettes, status))).toEqual(['see-through text']);
  });
});

describe('renderPaletteCss', () => {
  it('applies the Blue block at the root', () => {
    expect(renderPaletteCss(themesFile)).toContain(":root,\n[data-theme='blue'] {");
  });

  it.each([
    ['panels', '--hud-panel-box: rgb(0 25 41 / 75%);'],
    ['title tabs', '--hud-side-panel-box: rgb(0 20 36 / 75%);'],
    ['insets', '--hud-inset-box: rgb(0 13 29 / 75%);'],
    ['loose messages', '--hud-message-box: rgb(0 25 41 / 85%);'],
  ])('writes the see-through fill of %s as a plain colour', (_name, declaration) => {
    expect(renderPaletteCss(themesFile)).toContain(declaration);
  });
});
