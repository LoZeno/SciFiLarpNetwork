import english from '../../../Localization/en.json';
import italian from '../../../Localization/it.json';

export const messages = { en: english, it: italian } as const;
export type Locale = keyof typeof messages;
export type MessageKey = keyof typeof english;
export type PluralMessageKey = {
  [Key in MessageKey]: Key extends `${infer Base}.other` ? Base : never;
}[MessageKey];

export function isMessageKey(value: string): value is MessageKey {
  return Object.hasOwn(english, value);
}

/** The text for an error code from the server; a code this client does not know gets the general one. */
export function errorMessageKey(code: string): MessageKey {
  return isMessageKey(code) ? code : 'errors.requestFailed';
}

export function isLocale(value: string | null | undefined): value is Locale {
  return value === 'en' || value === 'it';
}

export function translate(locale: Locale, key: string): string {
  return textIn(locale, key) ?? textIn('en', key) ?? key;
}

/**
 * Returns the plural form of `key` that fits `count` in `locale`, following the CLDR plural rules.
 * A missing form falls back to the locale's `other` form, then to English. `{0}` is left for the caller to fill.
 */
export function translatePlural(
  locale: Locale,
  key: PluralMessageKey | (string & {}),
  count: number,
): string {
  return pluralTextIn(locale, key, count) ?? pluralTextIn('en', key, count) ?? key;
}

function pluralTextIn(locale: Locale, key: string, count: number): string | undefined {
  const form = new Intl.PluralRules(locale).select(count);
  return textIn(locale, `${key}.${form}`) ?? textIn(locale, `${key}.other`);
}

function textIn(locale: Locale, key: string): string | undefined {
  return (messages[locale] as Readonly<Record<string, string>>)[key];
}
