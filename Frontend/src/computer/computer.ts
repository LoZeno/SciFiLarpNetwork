import type { ApiClient } from '../api/client';
import type { SirenAction } from '../api/siren';
import { unreadable } from '../identification/cardIdentification';
import { findAction } from '../networks/characterSession';

/** Each section of the screen shows only with its action, which the server sends by the character's skills. */
export interface ComputerScreen {
  readonly openRequest: SirenAction | null;
  readonly requestCodeLength: number | undefined;
  readonly openDatapadToEncrypt: SirenAction | null;
  readonly openDatapad: SirenAction | null;
  /** Long enough for a QR code, which a scanner that works as a keyboard types into the field. */
  readonly maximumDatapadCodeLength: number | undefined;
}

export async function loadComputerScreen(client: ApiClient, href: string): Promise<ComputerScreen> {
  const entity = await client.getResource(href);
  const openRequest = findAction(entity, 'open-encryption-request');
  const openDatapadToEncrypt = findAction(entity, 'open-datapad-to-encrypt');
  const openDatapad = findAction(entity, 'open-datapad');
  if (openRequest === null && openDatapadToEncrypt === null && openDatapad === null) {
    throw unreadable();
  }
  const { requestCodeLength, maximumDatapadCodeLength } = entity.properties ?? {};
  return {
    openRequest,
    requestCodeLength: numberOrNone(requestCodeLength),
    openDatapadToEncrypt,
    openDatapad,
    maximumDatapadCodeLength: numberOrNone(maximumDatapadCodeLength),
  };
}

function numberOrNone(value: unknown): number | undefined {
  return typeof value === 'number' ? value : undefined;
}
