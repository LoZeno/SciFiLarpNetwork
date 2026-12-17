export function isHex(value: unknown): boolean;
export function oklab(hex: string): [number, number, number];
export function oklch(hex: string): { lightness: number; chroma: number; hue: number };
export function fromOklch(lightness: number, chroma: number, hue: number): string;
export function blendOver(fill: string, opacity: number, behind: string): string;
export function seeThroughCss(hex: string, opacity: number): string;
export function contrastRatio(first: string, second: string): number;
export function oklabDistance(first: string, second: string): number;
