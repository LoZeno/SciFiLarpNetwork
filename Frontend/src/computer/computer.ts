import type { ApiClient } from '../api/client';
import { remoteNetworksRelation, type SirenAction } from '../api/siren';
import { linkHref } from '../device/deviceApi';
import { unreadable } from '../identification/cardIdentification';
import { findAction } from '../networks/characterSession';

/** Each section of the screen shows only with its action or address, which the server sends by the character's skills. */
export interface ComputerScreen {
  readonly openRequest: SirenAction | null;
  readonly requestCodeLength: number | undefined;
  readonly openDatapadToEncrypt: SirenAction | null;
  readonly openDatapad: SirenAction | null;
  /** Long enough for a QR code, which a scanner that works as a keyboard types into the field. */
  readonly maximumDatapadCodeLength: number | undefined;
  /** The networks that can be hacked through a bridge (SPEC-50). */
  readonly remoteNetworksHref: string | null;
}

export async function loadComputerScreen(client: ApiClient, href: string): Promise<ComputerScreen> {
  const entity = await client.getResource(href);
  const openRequest = findAction(entity, 'open-encryption-request');
  const openDatapadToEncrypt = findAction(entity, 'open-datapad-to-encrypt');
  const openDatapad = findAction(entity, 'open-datapad');
  const remoteNetworksHref = linkHref(entity, remoteNetworksRelation);
  if (
    openRequest === null &&
    openDatapadToEncrypt === null &&
    openDatapad === null &&
    remoteNetworksHref === null
  ) {
    throw unreadable();
  }
  const { requestCodeLength, maximumDatapadCodeLength } = entity.properties ?? {};
  return {
    openRequest,
    requestCodeLength: numberOrNone(requestCodeLength),
    openDatapadToEncrypt,
    openDatapad,
    maximumDatapadCodeLength: numberOrNone(maximumDatapadCodeLength),
    remoteNetworksHref,
  };
}

function numberOrNone(value: unknown): number | undefined {
  return typeof value === 'number' ? value : undefined;
}
