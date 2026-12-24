import { ApiError, type ApiClient } from '../api/client';
import { itemImageRelation, type SirenAction, type SirenEntity } from '../api/siren';
import { linkHref, resolveApiAddress } from '../device/deviceApi';
import { findAction } from '../networks/characterSession';

export interface IdentifiedItem {
  readonly name: string;
  readonly typeName: string;
  readonly description: string | null;
  readonly effect: string | null;
  readonly charges: number | null;
  /** A date without a time, such as `2027-05-01`. */
  readonly expiresOn: string | null;
  /** The scanned card is deactivated. */
  readonly isUsedUp: boolean;
  /** Where the browser loads the picture; `null` without one. */
  readonly pictureAddress: string | null;
}

/** Reads the action that identifies an item. */
export async function loadIdentification(client: ApiClient, href: string): Promise<SirenAction> {
  const identify = findAction(await client.getResource(href), 'identify-item');
  if (identify === null) {
    throw unreadable();
  }
  return identify;
}

/** @param code What the scanner read; the server tells whether it is the QR code of an item card. */
export async function identifyItem(
  client: ApiClient,
  action: SirenAction,
  code: string,
): Promise<IdentifiedItem> {
  const entity = await client.submitAction(action, { code }, { mayGiveUp: true });
  if (entity === null) {
    throw unreadable();
  }
  return readItem(entity);
}

function readItem(entity: SirenEntity): IdentifiedItem {
  const { name, typeName, description, effect, charges, expiresOn, isUsedUp } =
    entity.properties ?? {};
  if (typeof name !== 'string' || typeof typeName !== 'string' || typeof isUsedUp !== 'boolean') {
    throw unreadable();
  }
  const picture = linkHref(entity, itemImageRelation);
  return {
    name,
    typeName,
    description: typeof description === 'string' ? description : null,
    effect: typeof effect === 'string' ? effect : null,
    charges: typeof charges === 'number' ? charges : null,
    expiresOn: typeof expiresOn === 'string' ? expiresOn : null,
    isUsedUp,
    pictureAddress: picture === null ? null : resolveApiAddress(picture),
  };
}

function unreadable(): ApiError {
  return new ApiError(500, 'errors.requestFailed');
}
