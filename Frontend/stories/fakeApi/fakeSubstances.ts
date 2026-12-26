import { substanceIdentificationRelation, substanceImageRelation } from '../../src/api/siren';
import {
  FakeCardIdentification,
  identificationResource,
  type FakeCard,
} from './fakeCardIdentification';
import { sampleQrCode } from './fakeDatapads';
import { errorResponse, sirenResponse } from './sirenResources';

export const substanceIdentificationPath = '/api/v1/device/substance-identification';

export const substanceImagesPath = '/api/v1/device/substance-images';

/** Offered on the session of a character that can identify substances. */
export const substanceIdentificationFeature = {
  relation: substanceIdentificationRelation,
  title: 'Identify substance',
  href: substanceIdentificationPath,
};

export const substanceQrCode = 'bbbbccccddddeeeeffff000011112222';

/** The code printed on the sample substance's card. */
export const substancePrintedCode = 'EJ7P-4VJM-UHYU';

/** The QR code of the card of a toxin, which only a character with Gives Toxin Identification can read. */
export const toxinQrCode = 'ccccddddeeeeffff0000111122223333';

/** The code printed on the toxin's card. */
export const toxinPrintedCode = 'KJP4-XU6B-AEQU';

export interface FakeSubstance extends FakeCard {
  readonly isCardActive: boolean;
  readonly name: string;
  readonly typeName: string;
  readonly role: 'ingredient' | 'medicine' | 'toxin' | 'drug';
  readonly description?: string | undefined;
  readonly effect?: string | undefined;
  readonly useMode: 'inert' | 'contact' | 'ingestion' | 'inhalation' | 'injection';
  readonly efficacy: number;
  readonly expiresOn?: string | undefined;
  readonly imageId?: string | undefined;
}

export function sampleSubstance(values: Partial<FakeSubstance> = {}): FakeSubstance {
  return {
    qrCode: substanceQrCode,
    printedCode: substancePrintedCode,
    isCardActive: true,
    name: 'Antidote',
    typeName: 'Serum',
    role: 'medicine',
    description: 'A clear liquid.\nIt smells of mint.',
    effect: 'Ends one poisoning.',
    useMode: 'injection',
    efficacy: 3,
    expiresOn: '2027-05-01',
    imageId: 'image-antidote',
    ...values,
  };
}

export function sampleToxin(): FakeSubstance {
  return sampleSubstance({
    qrCode: toxinQrCode,
    printedCode: toxinPrintedCode,
    name: 'Nightshade',
    typeName: 'Poison',
    role: 'toxin',
    description: 'A dark powder in a paper sachet.',
    effect: 'Whoever swallows it falls asleep for ten minutes.',
    useMode: 'ingestion',
  });
}

/** What a player learns of a substance, as the server sends it. */
export function substanceFacts({
  qrCode: _qrCode,
  printedCode: _printedCode,
  isCardActive,
  imageId: _imageId,
  ...facts
}: FakeSubstance) {
  return { ...facts, isUsedUp: !isCardActive };
}

export function substanceImageLinks({ imageId }: FakeSubstance) {
  return imageId === undefined
    ? []
    : [{ rel: [substanceImageRelation], href: `${substanceImagesPath}/${imageId}` }];
}

export type FakeSubstances = FakeCardIdentification<FakeSubstance>;

type SubstanceRole = FakeSubstance['role'];

/** The roles a character with Gives Chemical Identification reads. */
export const chemicalRoles: readonly SubstanceRole[] = ['ingredient', 'medicine'];

/** The roles a character with Gives Toxin Identification reads. */
export const toxinRoles: readonly SubstanceRole[] = ['ingredient', 'toxin', 'drug'];

/**
 * The server's substances as a character who reads these roles identifies them; the card of the sample datapad is
 * known, but is no substance.
 */
export function fakeSubstances(
  stored?: readonly FakeSubstance[],
  readableRoles: readonly SubstanceRole[] = chemicalRoles,
): FakeSubstances {
  return new FakeCardIdentification(
    {
      path: substanceIdentificationPath,
      resource: identificationResource(substanceIdentificationPath, 'substance-identification', {
        name: 'identify-substance',
        title: 'Identify substance',
      }),
      identify: (substance) =>
        readableRoles.includes(substance.role)
          ? sirenResponse(substanceResource(substance))
          : errorResponse(403, 'errors.substanceNotIdentifiable'),
      otherCard: { qrCode: sampleQrCode, error: 'errors.notASubstance' },
    },
    stored,
  );
}

function substanceResource(substance: FakeSubstance) {
  return {
    class: ['identified-substance'],
    properties: substanceFacts(substance),
    links: [
      { rel: [substanceIdentificationRelation], href: substanceIdentificationPath },
      ...substanceImageLinks(substance),
    ],
  };
}
