import { fireEvent, screen, waitFor } from '@testing-library/react';
import { expect } from 'vitest';
import { nightRoot1, type FakeInputCard } from '../../stories/fakeApi/fakeWorkbench';
import { press, type TestLocale } from '../identification/cardPage';

export const words = {
  en: {
    scan: 'Scan card',
    type: 'Type card code',
    field: 'Code',
    add: 'Add card',
    make: 'Make',
    reset: 'Reset',
  },
  it: {
    scan: 'Scansiona cartellino',
    type: 'Digita il codice del cartellino',
    field: 'Codice',
    add: 'Aggiungi cartellino',
    make: 'Crea',
    reset: 'Svuota',
  },
} as const;

export async function enter({ code }: Pick<FakeInputCard, 'code'>, locale: TestLocale = 'en') {
  const { type, field, add } = words[locale];
  if (screen.queryByLabelText(field) === null) {
    await press(type);
  }
  fireEvent.change(await screen.findByLabelText(field), { target: { value: code } });
  await press(add);
}

/** Puts cards on the bench, one after the other. */
export async function lay(cards: readonly FakeInputCard[], locale: TestLocale = 'en') {
  for (const [index, card] of cards.entries()) {
    await enter(card, locale);
    await waitFor(() => expect(countOnBench()).toBe(index + 1));
  }
}

/** Each row of the bench: the input, its mark, its count and its button. */
export function bench() {
  return [...document.querySelectorAll('.bench-row')].map((row) => row.textContent);
}

export function countOnBench() {
  return [...document.querySelectorAll('.bench-row-count')]
    .map((count) => Number(count.textContent?.replace('× ', '')))
    .reduce((sum, count) => sum + count, 0);
}

export async function make(
  cards: readonly FakeInputCard[] = [nightRoot1],
  locale: TestLocale = 'en',
) {
  await lay(cards, locale);
  await press(words[locale].make);
}
