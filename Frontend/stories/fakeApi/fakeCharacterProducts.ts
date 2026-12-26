import { characterProductsRelation } from '../../src/api/siren';
import type { ProductState } from '../../src/workbenches/characterProducts';
import type { Interruption } from './fakeContacts';
import { errorResponse, sirenResponse } from './sirenResources';

export const characterProductsPath = '/api/v1/device/workbench-products';

/** Offered on the session of a character with something to collect. */
export const characterProductsFeature = {
  relation: characterProductsRelation,
  title: 'My products',
  href: characterProductsPath,
};

const pageSize = 20;

export interface FakeCharacterProduct {
  readonly name: string;
  readonly workbench: string;
  readonly pickupCode: string;
  readonly state: ProductState;
  readonly madeAtUtc: string;
}

export function sampleProduct(values: Partial<FakeCharacterProduct> = {}): FakeCharacterProduct {
  return {
    name: 'Nightshade',
    workbench: 'biochemistryLab',
    pickupCode: 'K7QM2X',
    state: 'waiting',
    madeAtUtc: '2027-03-06T14:32:00Z',
    ...values,
  };
}

/** One product in each state, newest first. */
export const productsInEveryState: readonly FakeCharacterProduct[] = [
  sampleProduct(),
  sampleProduct({ name: 'Sleeping gas', pickupCode: 'B4TR9W', state: 'printed' }),
  sampleProduct({ name: 'Truth serum', pickupCode: 'H8NC3P', state: 'handedOver' }),
  sampleProduct({ name: 'Red dust', pickupCode: 'Z5VJ6D', state: 'cancelled' }),
];

/** As many products to collect as asked for, to fill more than one page. */
export function manyProducts(count: number): readonly FakeCharacterProduct[] {
  return Array.from({ length: count }, (_, index) =>
    sampleProduct({ name: `Batch ${index + 1}`, pickupCode: `B${10000 + index}` }),
  );
}

/** The server's list of what one character made. */
export class FakeCharacterProducts {
  private readonly interruptions: Interruption[] = [];

  constructor(private readonly stored: readonly FakeCharacterProduct[] = []) {}

  /** Interrupts the next read of the list. */
  interrupt(interruption: Interruption): this {
    this.interruptions.push(interruption);
    return this;
  }

  /** @throws a `TypeError`, as `fetch` does, when the request or its answer is lost. */
  answer({ searchParams }: URL): Response {
    const interruption = this.interruptions.shift();
    if (typeof interruption === 'object') {
      return errorResponse(interruption.status, interruption.code);
    }
    if (interruption !== undefined) {
      throw new TypeError('Failed to fetch');
    }

    const includesAll = searchParams.get('all') === 'true';
    const pageNumber = Number(searchParams.get('page') ?? '1');
    const listed = this.stored.filter(
      ({ state }) => includesAll || state === 'waiting' || state === 'printed',
    );
    const pageCount = Math.max(1, Math.ceil(listed.length / pageSize));
    const link = (relation: string, page: number) => ({
      rel: [relation],
      href: `${characterProductsPath}?all=${includesAll}&page=${page}`,
    });
    return sirenResponse({
      class: ['character-product-collection'],
      properties: { includesAll, pageNumber, pageCount, totalCount: listed.length },
      entities: listed.slice((pageNumber - 1) * pageSize, pageNumber * pageSize).map((product) => ({
        rel: ['item'],
        class: ['character-product'],
        properties: product,
      })),
      links: [
        link('self', pageNumber),
        ...(pageNumber > 1 ? [link('prev', Math.min(pageNumber - 1, pageCount))] : []),
        ...(pageNumber < pageCount ? [link('next', pageNumber + 1)] : []),
      ],
      actions: [
        // Without a type, as the server sends every action that only reads.
        {
          name: 'filter-products',
          title: 'Show all products',
          href: characterProductsPath,
          method: 'GET',
          fields: [{ name: 'all', type: 'checkbox', value: includesAll }],
        },
      ],
    });
  }
}
