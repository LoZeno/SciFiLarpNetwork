import { cleanup, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it } from 'vitest';
import { LocaleProvider, useLocale } from '../../src/i18n/LocaleProvider';

const preferenceKey = 'scifi-larp-network.locale';

function ShowLocale() {
  const { locale } = useLocale();
  return <p>{locale}</p>;
}

describe('LocaleProvider', () => {
  afterEach(() => {
    cleanup();
    window.localStorage.clear();
  });

  it('starts in the stored language when no initial language is given', () => {
    window.localStorage.setItem(preferenceKey, 'it');

    render(
      <LocaleProvider>
        <ShowLocale />
      </LocaleProvider>,
    );

    expect(screen.getByText('it')).toBeDefined();
  });

  it('starts in the initial language instead of the stored one', () => {
    window.localStorage.setItem(preferenceKey, 'en');

    render(
      <LocaleProvider initialLocale="it">
        <ShowLocale />
      </LocaleProvider>,
    );

    expect(screen.getByText('it')).toBeDefined();
  });
});
