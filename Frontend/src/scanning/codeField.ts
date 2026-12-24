import type { MessageKey } from '../i18n/messages';

/**
 * The scanner's own text field: `manual` for codes people can type; `scannerInput` for cards that print only a QR code,
 * where only a scanner that works as a keyboard fills it and nobody is asked to type; `none` for a screen that has its
 * own field.
 */
export type CodeField = 'manual' | 'scannerInput' | 'none';

export const scannerDescriptions: Readonly<Record<CodeField, MessageKey>> = {
  manual: 'scanner.description',
  scannerInput: 'scanner.descriptionWithScannerInput',
  none: 'scanner.descriptionWithoutManualEntry',
};

const textsWithScannerInput: Readonly<Record<string, MessageKey>> = {
  'scanner.secureContextRequired': 'scanner.secureContextRequiredWithScannerInput',
  'scanner.unsupported': 'scanner.unsupportedWithScannerInput',
  'scanner.noCamera': 'scanner.noCameraWithScannerInput',
  'scanner.unreadable': 'scanner.unreadableWithScannerInput',
};

/** The status text for the field shown: the usual ones tell players to type the code when the camera does not help. */
export function scannerStatusKey(codeField: CodeField, statusKey: string): string {
  return codeField === 'scannerInput' ? (textsWithScannerInput[statusKey] ?? statusKey) : statusKey;
}
