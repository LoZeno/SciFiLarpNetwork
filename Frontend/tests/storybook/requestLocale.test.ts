import { describe, expect, it } from 'vitest';
import { requestLocale } from '../../stories/fakeApi/sirenResources';

describe('requestLocale', () => {
  it.each([
    ['it', 'it'],
    ['it-IT', 'it'],
    ['it;q=0.9', 'it'],
    ['en-GB', 'en'],
    ['de', 'en'],
    [null, 'en'],
  ])('reads %s as %s', (header, locale) => {
    expect(requestLocale(header)).toBe(locale);
  });
});
