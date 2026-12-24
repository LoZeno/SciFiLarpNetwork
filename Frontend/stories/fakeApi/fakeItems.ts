import { itemIdentificationRelation, itemImageRelation } from '../../src/api/siren';
import type { Interruption } from './fakeContacts';
import { itemQrCode, sampleQrCode } from './fakeDatapads';
import { errorResponse, sirenResponse } from './sirenResources';

export const itemIdentificationPath = '/api/v1/device/item-identification';

export const itemImagesPath = '/api/v1/device/item-images';

/** Offered on the session of every character. */
export const itemIdentificationFeature = {
  relation: itemIdentificationRelation,
  title: 'Identify item',
  href: itemIdentificationPath,
};

export interface FakeItem {
  /** The QR code of its one card. */
  readonly qrCode: string;
  readonly isCardActive: boolean;
  readonly name: string;
  readonly typeName: string;
  readonly description?: string | undefined;
  readonly effect?: string | undefined;
  readonly charges?: number | undefined;
  readonly expiresOn?: string | undefined;
  readonly imageId?: string | undefined;
}

export function sampleItem(values: Partial<FakeItem> = {}): FakeItem {
  return {
    qrCode: itemQrCode,
    isCardActive: true,
    name: 'Medkit',
    typeName: 'Tool',
    description: 'A small kit.\nIt smells of mint.',
    effect: 'Heals two wounds.',
    charges: 3,
    expiresOn: '2027-05-01',
    imageId: 'image-medkit',
    ...values,
  };
}

/** The server's items as a player identifies them; the card of the sample datapad is known, but is no item. */
export class FakeItems {
  private readonly interruptions = new Map<string, Interruption[]>();

  constructor(private readonly stored: readonly FakeItem[] = []) {}

  /** Interrupts the next request with this method and route: `GET` or `POST /identifications`. */
  interrupt(request: string, interruption: Interruption): this {
    this.interruptions.set(request, [...(this.interruptions.get(request) ?? []), interruption]);
    return this;
  }

  /** @throws a `TypeError`, as `fetch` does, when the request or its answer is lost. */
  answer(method: string, path: string, body: unknown): Response {
    const request = `${method} ${path.slice(itemIdentificationPath.length)}`.trim();
    const interruption = this.interruptions.get(request)?.shift();
    if (typeof interruption === 'object') {
      return errorResponse(interruption.status, interruption.code);
    }
    if (interruption !== undefined) {
      throw new TypeError('Failed to fetch');
    }
    if (request === 'GET') {
      return sirenResponse(identificationResource);
    }
    return request === 'POST /identifications'
      ? this.identify((body as { readonly code?: unknown }).code)
      : errorResponse(404, 'errors.notFound');
  }

  private identify(scanned: unknown): Response {
    const code = String(scanned).trim().toLowerCase();
    const item = this.stored.find(({ qrCode }) => qrCode === code);
    if (item !== undefined) {
      return sirenResponse(itemResource(item));
    }
    return code === sampleQrCode
      ? errorResponse(409, 'errors.notAnItem')
      : errorResponse(404, 'errors.codeNotRecognized');
  }
}

const identificationResource = {
  class: ['item-identification'],
  properties: {},
  links: [{ rel: ['self'], href: itemIdentificationPath }],
  actions: [
    {
      name: 'identify-item',
      title: 'Identify item',
      href: `${itemIdentificationPath}/identifications`,
      method: 'POST',
      type: 'application/json',
      fields: [{ name: 'code', type: 'text' }],
    },
  ],
};

function itemResource({ qrCode: _qrCode, isCardActive, imageId, ...facts }: FakeItem) {
  return {
    class: ['identified-item'],
    properties: { ...facts, isUsedUp: !isCardActive },
    links: [
      { rel: [itemIdentificationRelation], href: itemIdentificationPath },
      ...(imageId === undefined
        ? []
        : [{ rel: [itemImageRelation], href: `${itemImagesPath}/${imageId}` }]),
    ],
  };
}
