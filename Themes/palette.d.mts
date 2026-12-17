export interface Theme {
  readonly name: string;
  readonly base: string;
  readonly light: string;
}

export interface StatusColours {
  readonly success: string;
  readonly warning: string;
  readonly error: string;
}

export interface ThemesFile {
  readonly themes: readonly Theme[];
  readonly status: StatusColours;
}

export type PaletteRole =
  | 'base'
  | 'light'
  | 'backdrop'
  | 'panel'
  | 'sidePanel'
  | 'inset'
  | 'button'
  | 'hover'
  | 'pressed'
  | 'dotGrid'
  | 'line'
  | 'dimLine'
  | 'text'
  | 'brightText'
  | 'heading'
  | 'mutedText'
  | 'focus'
  | 'disabledFill'
  | 'disabledLine'
  | 'disabledText'
  | 'main'
  | 'mainHover'
  | 'mainPressed'
  | 'mainLine'
  | 'onMain';

export type Palette = Readonly<Record<PaletteRole, string>>;

export interface PaletteCheck {
  readonly kind: 'text' | 'see-through text' | 'non-text' | 'lightness step' | 'theme distance';
  readonly subject: string;
  readonly value: number;
  readonly minimum: number;
  readonly passed: boolean;
}

export const defaultThemeName: string;
export const darkFills: readonly PaletteRole[];
export const mainFills: readonly PaletteRole[];
export function readThemesFile(text: string): ThemesFile;
export function derivePalette(theme: Theme): Palette;
export function derivePalettes(themes: readonly Theme[]): Readonly<Record<string, Palette>>;
export function checkPalettes(
  palettes: Readonly<Record<string, Palette>>,
  status: StatusColours,
): readonly PaletteCheck[];
export function renderPaletteCss(themesFile: ThemesFile): string;
