import type { ApiClient } from '../api/client';
import type { SirenAction } from '../api/siren';
import { readItemKind, type EncryptedItemKind } from '../encryption/encryptionRequest';
import { unreadable } from '../identification/cardIdentification';
import { findAction } from '../networks/characterSession';

export interface ComputerScreen {
  readonly open: SirenAction;
  readonly requestCodeLength: number | undefined;
}

/** A request a helper opened: never what is encrypted, nor whose character it is. */
export interface OpenedEncryptionRequest {
  readonly itemKind: EncryptedItemKind;
  /** `null` when the owner has no inbox on this network. */
  readonly ownerInboxName: string | null;
  /** The level the helper gives, and how many keys the minigame asks for. */
  readonly level: number;
  readonly approve: SirenAction;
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

export async function openEncryptionRequest(
  client: ApiClient,
  { open }: ComputerScreen,
  code: string,
): Promise<OpenedEncryptionRequest> {
  const entity = await client.submitAction(open, { code }, { mayGiveUp: true });
  const { itemKind, ownerInboxName, level } = entity?.properties ?? {};
  const approve = entity === null ? null : findAction(entity, 'approve-encryption-request');
  if (typeof level !== 'number' || approve === null) {
    throw unreadable();
  }
  return {
    itemKind: readItemKind(itemKind),
    ownerInboxName: typeof ownerInboxName === 'string' ? ownerInboxName : null,
    level,
    approve,
  };
}
