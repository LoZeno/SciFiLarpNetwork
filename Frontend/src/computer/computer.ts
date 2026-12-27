import type { ApiClient } from '../api/client';
import type { SirenAction } from '../api/siren';
import { unreadable } from '../identification/cardIdentification';
import { findAction } from '../networks/characterSession';

export interface ComputerScreen {
  readonly open: SirenAction;
  readonly requestCodeLength: number | undefined;
}

export async function loadComputerScreen(client: ApiClient, href: string): Promise<ComputerScreen> {
  const entity = await client.getResource(href);
  const open = findAction(entity, 'open-encryption-request');
  if (open === null) {
    throw unreadable();
  }
  const requestCodeLength = entity.properties?.requestCodeLength;
  return {
    open,
    requestCodeLength: typeof requestCodeLength === 'number' ? requestCodeLength : undefined,
  };
}
