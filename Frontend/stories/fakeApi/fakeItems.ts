import { itemIdentificationRelation, itemImageRelation } from '../../src/api/siren';
import {
  FakeCardIdentification,
  identificationResource,
  type FakeCard,
} from './fakeCardIdentification';
import { itemQrCode, sampleQrCode } from './fakeDatapads';
import { sirenResponse } from './sirenResources';

export const itemIdentificationPath = '/api/v1/device/item-identification';

export const itemImagesPath = '/api/v1/device/item-images';

/** Offered on the session of every character. */
export const itemIdentificationFeature = {
  relation: itemIdentificationRelation,
  title: 'Identify item',
  href: itemIdentificationPath,
};

/** The code printed on the sample item's card. */
export const itemPrintedCode = '7MJR-UKTX-YC5E';

export interface FakeItem extends FakeCard {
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
    printedCode: itemPrintedCode,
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

export type FakeItems = FakeCardIdentification<FakeItem>;

/** The server's items as a player identifies them; the card of the sample datapad is known, but is no item. */
export function fakeItems(stored?: readonly FakeItem[]): FakeItems {
  return new FakeCardIdentification(
    {
      path: itemIdentificationPath,
      resource: identificationResource(itemIdentificationPath, 'item-identification', {
        name: 'identify-item',
        title: 'Identify item',
      }),
      identify: (item) => sirenResponse(itemResource(item)),
      otherCard: { qrCode: sampleQrCode, error: 'errors.notAnItem' },
    },
    stored,
  );
}

function itemResource({
  qrCode: _qrCode,
  printedCode: _printedCode,
  isCardActive,
  imageId,
  ...facts
}: FakeItem) {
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
