import { cleanup, fireEvent, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
  characterProductsFeature,
  FakeCharacterProducts,
  manyProducts,
  productsInEveryState,
  sampleProduct,
  type FakeCharacterProduct,
} from '../../stories/fakeApi/fakeCharacterProducts';
import { biochemistryLabFeature, FakeWorkbench } from '../../stories/fakeApi/fakeWorkbench';
import { openPlayerPage, press, type TestLocale } from '../identification/cardPage';

const showAll = { en: 'Show all products', it: 'Mostra tutti i prodotti' } as const;

function openPage(
  stored: readonly FakeCharacterProduct[],
  {
    locale = 'en',
    search = '',
    hasFeature = true,
  }: {
    readonly locale?: TestLocale;
    readonly search?: string;
    readonly hasFeature?: boolean;
  } = {},
): FakeCharacterProducts {
  const products = new FakeCharacterProducts(stored);
  openPlayerPage({
    locale,
    page: `my-products${search}`,
    features: hasFeature ? [characterProductsFeature] : [],
    server: { products },
  });
  return products;
}

async function chooseAll(locale: TestLocale = 'en') {
  fireEvent.click(await screen.findByLabelText(showAll[locale]));
}

function texts(selector: string) {
  return [...document.querySelectorAll(selector)].map((element) => element.textContent);
}

describe('My products page (WEBFORM-23)', () => {
  beforeEach(() => window.localStorage.clear());

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it('lists only the products to collect at first', async () => {
    openPage(productsInEveryState);
    await screen.findByText('Nightshade');

    expect(texts('.product-row-name')).toEqual(['Nightshade', 'Sleeping gas']);
  });

  it('shows no states at first', async () => {
    openPage(productsInEveryState);
    await screen.findByText('Nightshade');

    expect(texts('.product-row-state')).toEqual([]);
  });

  it.each([
    ['en', ['Waiting', 'Printed', 'Handed over', 'Cancelled']],
    ['it', ['In attesa', 'Stampato', 'Consegnato', 'Annullato']],
  ] as const)('shows in %s the state of every product under all', async (locale, states) => {
    openPage(productsInEveryState, { locale });
    await chooseAll(locale);
    await screen.findByText('Red dust');

    expect(texts('.product-row-state')).toEqual(states);
  });

  it('shows the pickup codes', async () => {
    openPage(productsInEveryState);
    await screen.findByText('Nightshade');

    expect(texts('.pickup-code')).toEqual(['K7QM2X', 'B4TR9W']);
  });

  it.each([
    ['en', 'biochemistryLab', 'Biochemistry lab'],
    ['it', 'biochemistryLab', 'Laboratorio biochimico'],
    ['en', 'medicalChemistryLab', 'Medical chemistry lab'],
    ['it', 'medicalChemistryLab', 'Laboratorio di chimica medica'],
    ['en', 'technicalWorkbench', 'Technical workbench'],
    ['it', 'technicalWorkbench', 'Banco tecnico'],
  ] as const)('names in %s the workbench %s', async (locale, workbench, name) => {
    openPage([sampleProduct({ workbench })], { locale });

    expect(await screen.findByText(name)).toBeTruthy();
  });

  it.each([
    ['en', 'You have no products to collect.'],
    ['it', 'Non hai prodotti da ritirare.'],
  ] as const)('says in %s that there is nothing to collect', async (locale, text) => {
    openPage([], { locale });

    expect(await screen.findByText(text)).toBeTruthy();
  });

  it.each([
    ['en', 'You have not made any products yet.'],
    ['it', 'Non hai ancora creato prodotti.'],
  ] as const)('says in %s that nothing was made at all', async (locale, text) => {
    openPage([], { locale });
    await chooseAll(locale);

    expect(await screen.findByText(text)).toBeTruthy();
  });

  it('turns to the next page', async () => {
    openPage(manyProducts(21));
    fireEvent.click(await screen.findByRole('link', { name: 'Next page' }));
    await screen.findByText('Batch 21');

    expect(texts('.product-row-name')).toEqual(['Batch 21']);
  });

  it('turns back to the previous page', async () => {
    openPage(manyProducts(21), { search: '?page=2' });
    fireEvent.click(await screen.findByRole('link', { name: 'Previous page' }));

    expect(await screen.findByText('Batch 1')).toBeTruthy();
  });

  it('shows the last page in place of one after it', async () => {
    openPage(manyProducts(21), { search: '?page=9' });

    expect(await screen.findByText('Batch 21')).toBeTruthy();
  });

  it('starts at the first page when it shows all', async () => {
    openPage(manyProducts(21), { search: '?page=2' });
    await screen.findByText('Batch 21');
    await chooseAll();

    expect(await screen.findByText('Batch 1')).toBeTruthy();
  });

  it('can load again after a failure', async () => {
    const products = openPage(productsInEveryState);
    await screen.findByText('Nightshade');
    products.interrupt('requestLost');
    await chooseAll();
    await press('Retry');

    expect(await screen.findByText('Red dust')).toBeTruthy();
  });

  it('says that there is nothing to collect when the session does not link it', async () => {
    openPage(productsInEveryState, { hasFeature: false });

    expect(await screen.findByText('You have no products to collect.')).toBeTruthy();
  });

  it('shows what was collected before when it is opened from a workbench', async () => {
    openPlayerPage({
      locale: 'en',
      page: 'biochemistry-lab',
      features: [biochemistryLabFeature],
      server: {
        workbenches: [new FakeWorkbench()],
        products: new FakeCharacterProducts(productsInEveryState.slice(2)),
      },
    });
    fireEvent.click(await screen.findByRole('link', { name: 'My products' }));
    await screen.findByText('You have no products to collect.');
    await chooseAll();

    await waitFor(() => expect(texts('.product-row-name')).toEqual(['Truth serum', 'Red dust']));
  });
});
