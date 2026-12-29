import type { ApiClient } from '../api/client';
import type { SirenAction, SirenEntity } from '../api/siren';
import { unreadable } from '../identification/cardIdentification';
import { findAction } from '../networks/characterSession';

/** What a hacker finds in a network they have breached (SPEC-68). */
export interface Breach {
  /** The datapad that takes the copies; `null` until one is chosen. */
  readonly datapadName: string | null;
  readonly chooseDatapad: SirenAction;
}

function readBreach(entity: SirenEntity | null): Breach {
  const chooseDatapad = entity === null ? null : findAction(entity, 'choose-datapad');
  if (entity === null || chooseDatapad === null) {
    throw unreadable();
  }
  const { datapadName } = entity.properties ?? {};
  return { datapadName: typeof datapadName === 'string' ? datapadName : null, chooseDatapad };
}

export async function loadBreach(client: ApiClient, href: string): Promise<Breach> {
  return readBreach(await client.getResource(href));
}

/** Chooses the datapad of the copies, or changes it, by the code on its card. */
export async function chooseDatapad(
  client: ApiClient,
  { chooseDatapad: action }: Breach,
  accessCode: string,
): Promise<Breach> {
  return readBreach(await client.submitAction(action, { accessCode }, { mayGiveUp: true }));
}
