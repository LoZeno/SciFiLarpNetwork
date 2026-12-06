import { describe, expect, it } from 'vitest';
import { formatDate, formatDateTime, formatNumber } from '../../src/i18n/LocaleProvider';
import { isLocale, isMessageKey, translate, translatePlural } from '../../src/i18n/messages';

describe('localization helpers', () => {
  it.each([
    ['locale', 'it', true],
    ['locale', 'fr', false],
    ['message key', 'common.retry', true],
    ['message key', 'missing.key', false],
  ])('recognizes supported %s values', (kind, value, expected) => {
    const result = kind === 'locale' ? isLocale(value) : isMessageKey(value);

    expect(result).toBe(expected);
  });

  it.each([
    ['common.retry', 'Riprova'],
    ['missing.key', 'missing.key'],
  ])('translates %s in Italian', (key, expected) => {
    expect(translate('it', key)).toBe(expected);
  });

  it.each([
    ['en', 0, 'Print {0} new cards? Each card is a new copy with its own QR code.'],
    ['en', 1, 'Print 1 new card? The card is a new copy with its own QR code.'],
    ['en', 2, 'Print {0} new cards? Each card is a new copy with its own QR code.'],
    [
      'it',
      0,
      'Stampare {0} nuovi cartellini? Ogni cartellino è una nuova copia con il proprio codice QR.',
    ],
    [
      'it',
      1,
      'Stampare 1 nuovo cartellino? Il cartellino è una nuova copia con il proprio codice QR.',
    ],
    [
      'it',
      2,
      'Stampare {0} nuovi cartellini? Ogni cartellino è una nuova copia con il proprio codice QR.',
    ],
  ] as const)('picks the %s plural form for %i', (locale, count, expected) => {
    expect(translatePlural(locale, 'items.confirmPrint', count)).toBe(expected);
  });

  it('uses the other form when the locale has no text for the picked form', () => {
    expect(translatePlural('it', 'items.confirmPrint', 1_000_000)).toBe(
      'Stampare {0} nuovi cartellini? Ogni cartellino è una nuova copia con il proprio codice QR.',
    );
  });

  it('returns an unknown plural key unchanged', () => {
    expect(translatePlural('it', 'missing.key', 1)).toBe('missing.key');
  });

  it('formats numbers using the selected locale', () => {
    expect(formatNumber(1234567.5, 'it')).toBe('1.234.567,5');
  });

  it('formats dates using the selected locale', () => {
    expect(formatDate(new Date('2026-03-04T12:00:00Z'), 'it')).not.toBe('');
  });

  it('formats date-times using the selected locale', () => {
    expect(formatDateTime(new Date('2026-03-04T12:00:00Z'), 'it')).not.toBe('');
  });
});
