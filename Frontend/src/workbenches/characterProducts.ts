import type { ApiClient } from '../api/client';
import type { SirenEntity } from '../api/siren';
import { linkHref } from '../device/deviceApi';
import { unreadable } from '../identification/cardIdentification';
import { myProductsPath } from '../networks/characterFeatures';
import { networkSelectionPath } from '../networks/deviceNetworks';

const states = ['waiting', 'printed', 'handedOver', 'cancelled'] as const;

export type ProductState = (typeof states)[number];

/** One product the character made at any workbench. */
export interface CharacterProduct {
  readonly name: string;
  /** The workbench it was made at, as the server names it. */
  readonly workbench: string;
  readonly pickupCode: string;
  readonly state: ProductState;
  readonly madeAtUtc: string;
}

/** Which page of the list is shown, as the page's address keeps it. */
export interface ProductPlace {
  /** Also those that nobody can collect any more. */
  readonly includesAll: boolean;
  readonly pageNumber: number;
}

export interface ProductPage {
  readonly pageNumber: number;
  readonly pageCount: number;
  readonly products: readonly CharacterProduct[];
  readonly hasPrevious: boolean;
  readonly hasNext: boolean;
}

/** What a workbench passes on, because the session links My products only while there is something to collect. */
export interface MyProductsState {
  readonly productsHref: string;
}

export function myProductsAddress(networkCode: string): string {
  return `${networkSelectionPath}/${encodeURIComponent(networkCode)}/${myProductsPath}`;
}

export function readMyProductsState(state: unknown): string | null {
  return typeof state === 'object' &&
    state !== null &&
    'productsHref' in state &&
    typeof state.productsHref === 'string'
    ? state.productsHref
    : null;
}

export function readProductPlace(search: URLSearchParams): ProductPlace {
  const page = Number(search.get('page'));
  return {
    includesAll: search.get('all') === 'true',
    pageNumber: Number.isInteger(page) && page > 0 ? page : 1,
  };
}

/** The address, after the page's own path or the resource's, of a page of the list. */
export function productSearch({ includesAll, pageNumber }: ProductPlace): string {
  return `?all=${includesAll}&page=${pageNumber}`;
}

export async function loadProductPage(
  client: ApiClient,
  href: string,
  place: ProductPlace,
): Promise<ProductPage> {
  const entity = await client.getResource(`${href}${productSearch(place)}`);
  const { pageNumber, pageCount } = entity.properties ?? {};
  if (typeof pageNumber !== 'number' || typeof pageCount !== 'number') {
    throw unreadable();
  }
  return {
    pageNumber,
    pageCount,
    products: (entity.entities ?? []).map(readProduct),
    hasPrevious: linkHref(entity, 'prev') !== null,
    hasNext: linkHref(entity, 'next') !== null,
  };
}

function readProduct({ properties = {} }: SirenEntity): CharacterProduct {
  const { name, workbench, pickupCode, state: sentState, madeAtUtc } = properties;
  const state = states.find((known) => known === sentState);
  if (
    typeof name !== 'string' ||
    typeof workbench !== 'string' ||
    typeof pickupCode !== 'string' ||
    typeof madeAtUtc !== 'string' ||
    state === undefined
  ) {
    throw unreadable();
  }
  return { name, workbench, pickupCode, state, madeAtUtc };
}
