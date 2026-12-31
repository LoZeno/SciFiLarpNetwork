import type { ApiClient } from '../api/client';
import { hackingSessionRelation, remoteNetworksRelation, type SirenAction } from '../api/siren';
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
  readonly remoteHacking: RemoteHacking | null;
}

/** Hacking other networks through a bridge (SPEC-50). */
export interface RemoteHacking {
  readonly networksHref: string;
  /** Where the breach that is open, if any, is read. */
  readonly sessionHref: string;
}

export async function loadComputerScreen(client: ApiClient, href: string): Promise<ComputerScreen> {
  const entity = await client.getResource(href);
  const openRequest = findAction(entity, 'open-encryption-request');
  const openDatapadToEncrypt = findAction(entity, 'open-datapad-to-encrypt');
  const openDatapad = findAction(entity, 'open-datapad');
  const networksHref = linkHref(entity, remoteNetworksRelation);
  const sessionHref = linkHref(entity, hackingSessionRelation);
  const remoteHacking =
    networksHref === null || sessionHref === null ? null : { networksHref, sessionHref };
  if (
    openRequest === null &&
    openDatapadToEncrypt === null &&
    openDatapad === null &&
    remoteHacking === null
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
    remoteHacking,
  };
}

function numberOrNone(value: unknown): number | undefined {
  return typeof value === 'number' ? value : undefined;
}
