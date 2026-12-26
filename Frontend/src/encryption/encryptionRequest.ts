import type { ActionValue, ApiClient } from '../api/client';
import type { SirenAction, SirenEntity } from '../api/siren';
import { linkHref } from '../device/deviceApi';
import { unreadable } from '../identification/cardIdentification';
import { findAction } from '../networks/characterSession';

/** What is encrypted, as the server names it. */
export type EncryptedItemKind = 'file' | 'folder' | 'message';

/** The highest level on an item's path, before and after a change. */
export interface LevelChange {
  readonly levelBefore: number;
  readonly levelAfter: number;
}

/** What an approved level does to a folder or file, and the version of the item it was worked out for. */
export interface EncryptionComparison extends LevelChange {
  readonly version: number;
}

/** An owner's encryption request (WEBFORM-22), as the server last described it. */
export interface EncryptionRequest {
  readonly encryptionRequestId: string;
  readonly href: string;
  /** What a helper types or scans on the Computer screen. */
  readonly code: string;
  readonly state: 'open' | 'approved' | 'over';
  /** The level the helper gave; `null` until it is approved. */
  readonly level: number | null;
  /** `null` for a message, and for a folder or file that was removed. */
  readonly comparison: EncryptionComparison | null;
  readonly cancel: SirenAction;
  /** **Approve it myself**, for an owner who can be their own helper. */
  readonly own: { readonly level: number; readonly approve: SirenAction } | null;
}

export async function requestEncryption(
  client: ApiClient,
  action: SirenAction,
  values: Readonly<Record<string, ActionValue>> = {},
): Promise<EncryptionRequest> {
  return readRequest(await client.submitAction(action, values, { mayGiveUp: true }));
}

export async function readEncryptionRequest(
  client: ApiClient,
  href: string,
): Promise<EncryptionRequest> {
  return readRequest(await client.getResource(href));
}

/** A request that cannot be cancelled only runs out by itself, so a failure is not reported. */
export function cancelEncryptionRequest(client: ApiClient, { cancel }: EncryptionRequest): void {
  client.submitAction(cancel, {}, { mayGiveUp: true }).catch(() => undefined);
}

/** @param requestId The same one again after a lost answer, so that the server answers with the first result. */
export async function approveEncryption(
  client: ApiClient,
  action: SirenAction,
  requestId: string,
): Promise<void> {
  await client.submitAction(action, { requestId }, { mayGiveUp: true });
}

/** @throws when `value` is none of the kinds. */
export function readItemKind(value: unknown): EncryptedItemKind {
  if (value === 'file' || value === 'folder' || value === 'message') {
    return value;
  }
  throw unreadable();
}

function readRequest(entity: SirenEntity | null): EncryptionRequest {
  if (entity === null) {
    throw unreadable();
  }
  const { encryptionRequestId, code, state, level, ownLevel, comparison } = entity.properties ?? {};
  const href = linkHref(entity, 'self');
  const cancel = findAction(entity, 'cancel-encryption-request');
  if (
    typeof encryptionRequestId !== 'string' ||
    typeof code !== 'string' ||
    href === null ||
    cancel === null
  ) {
    throw unreadable();
  }
  const approve = findAction(entity, 'approve-encryption-request');
  return {
    encryptionRequestId,
    href,
    code,
    state: state === 'open' || state === 'approved' ? state : 'over',
    level: typeof level === 'number' ? level : null,
    comparison: readComparison(comparison),
    cancel,
    own: approve !== null && typeof ownLevel === 'number' ? { level: ownLevel, approve } : null,
  };
}

function readComparison(value: unknown): EncryptionComparison | null {
  const { itemVersion, levelBefore, levelAfter } = (value ?? {}) as Readonly<
    Record<string, unknown>
  >;
  return typeof itemVersion === 'number' &&
    typeof levelBefore === 'number' &&
    typeof levelAfter === 'number'
    ? { version: itemVersion, levelBefore, levelAfter }
    : null;
}
