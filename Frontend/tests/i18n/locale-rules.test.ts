import { describe, expect, it } from 'vitest';
import { validateLocaleResources } from '../../../Localization/locale-rules.mjs';

type Resource = Record<string, string>;

const validEnglish: Resource = {
  'common.save': 'Save',
  'items.count.one': '1 item',
  'items.count.other': '{0} items',
};
const validItalian: Resource = {
  'common.save': 'Salva',
  'items.count.one': '1 oggetto',
  'items.count.other': '{0} oggetti',
};

function validate(english: Resource, italian: Resource, extra: [string, Resource][] = []): number {
  return validateLocaleResources(
    new Map<string, unknown>([['en.json', english], ['it.json', italian], ...extra]),
  );
}

describe('locale resource rules', () => {
  it('accepts plural groups with every form their languages need', () => {
    expect(validate(validEnglish, validItalian)).toBe(3);
  });

  it('accepts a form the language uses beyond the required ones', () => {
    expect(validate(validEnglish, { ...validItalian, 'items.count.many': '{0} di oggetti' })).toBe(
      3,
    );
  });

  it('accepts the extra forms a language like Polish needs', () => {
    const polish = {
      'common.save': 'Zapisz',
      'items.count.one': '1 przedmiot',
      'items.count.few': '{0} przedmioty',
      'items.count.many': '{0} przedmiotów',
      'items.count.other': '{0} przedmiotu',
    };

    expect(validate(validEnglish, validItalian, [['pl.json', polish]])).toBe(3);
  });

  it.each([
    [
      'a plural form without other',
      { ...validEnglish, 'items.total.one': '1 in total' },
      validItalian,
      'English locale has the plural form "items.total.one" without "items.total.other".',
    ],
    [
      'a plural base that is also a plain key',
      { ...validEnglish, 'items.count': 'Items' },
      validItalian,
      'English locale has "items.count" both as a plain key and as a plural group.',
    ],
    [
      'a locale missing a required form',
      validEnglish,
      { 'common.save': 'Salva', 'items.count.other': '{0} oggetti' },
      'it.json is missing plural forms for "items.count": one.',
    ],
    [
      'a locale missing the other form',
      validEnglish,
      { 'common.save': 'Salva', 'items.count.one': '1 oggetto' },
      'it.json is missing plural forms for "items.count": other.',
    ],
    [
      'a form the language does not use',
      validEnglish,
      { ...validItalian, 'items.count.few': '{0} oggetti' },
      'it.json has plural forms its language does not use for "items.count": few.',
    ],
    [
      'a plural group English does not have',
      validEnglish,
      { ...validItalian, 'items.total.one': '1 in totale', 'items.total.other': '{0} in totale' },
      'it.json keys differ from en.json. Missing: none; extra: items.total.one, items.total.other.',
    ],
    [
      'a missing plain key',
      validEnglish,
      { 'items.count.one': '1 oggetto', 'items.count.other': '{0} oggetti' },
      'it.json keys differ from en.json. Missing: common.save; extra: none.',
    ],
    [
      'an empty translation',
      validEnglish,
      { ...validItalian, 'common.save': ' ' },
      'it.json contains a missing or empty translation for "common.save".',
    ],
    [
      'a non-namespaced key',
      { ...validEnglish, save: 'Save' },
      validItalian,
      'English locale contains a non-namespaced translation key: "save".',
    ],
  ])('rejects %s', (_case, english, italian, message) => {
    expect(() => validate(english, italian)).toThrow(message);
  });

  it('rejects a missing required locale', () => {
    expect(() => validateLocaleResources(new Map([['en.json', validEnglish]]))).toThrow(
      'Required locale resource is missing: it.json',
    );
  });
});
