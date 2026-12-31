import type { ApiClient } from '../api/client';
import {
  breachNewsRelation,
  breachNodesRelation,
  type SirenAction,
  type SirenEntity,
} from '../api/siren';
import { linkHref } from '../device/deviceApi';
import { unreadable } from '../identification/cardIdentification';
import { findAction } from '../networks/characterSession';

/** What a hacker finds in a network they have breached (SPEC-68). */
export interface Breach {
  /** The datapad that takes the copies; `null` until one is chosen. */
  readonly datapadName: string | null;
  readonly chooseDatapad: SirenAction;
  /** Where its inboxes and Storages are listed. */
  readonly nodesHref: string;
  /** Where its active stories are listed. */
  readonly newsHref: string;
}

function readBreach(entity: SirenEntity | null): Breach {
  const chooseDatapad = entity === null ? null : findAction(entity, 'choose-datapad');
  const nodesHref = entity === null ? null : linkHref(entity, breachNodesRelation);
  const newsHref = entity === null ? null : linkHref(entity, breachNewsRelation);
  if (entity === null || chooseDatapad === null || nodesHref === null || newsHref === null) {
    throw unreadable();
  }
  const { datapadName } = entity.properties ?? {};
  return {
    datapadName: typeof datapadName === 'string' ? datapadName : null,
    chooseDatapad,
    nodesHref,
    newsHref,
  };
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
