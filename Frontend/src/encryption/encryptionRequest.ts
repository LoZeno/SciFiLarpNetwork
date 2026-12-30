import { ApiError, type ActionValue, type ApiClient } from '../api/client';
import type { SirenAction, SirenEntity } from '../api/siren';
import { linkHref } from '../device/deviceApi';
import { unreadable } from '../identification/cardIdentification';
import { findAction } from '../networks/characterSession';
import { readChoices, type EncryptionChoice } from './encryptionGame';

/** What is encrypted, as the server names it. */
export type EncryptedItemKind = 'file' | 'folder' | 'message' | 'inbox' | 'storage';

const itemKinds: readonly unknown[] = [
  'file',
  'folder',
  'message',
  'inbox',
  'storage',
] satisfies readonly EncryptedItemKind[];

/** The highest level on an item's path, before and after a change. */
export interface LevelChange {
  readonly levelBefore: number;
  readonly levelAfter: number;
}

/** What an approved level does to what is encrypted, and the version of it that this was worked out for. */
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
  /** It is over because nobody confirmed it in time, and not because it was used or cancelled. */
  readonly hasRunOut: boolean;
  /** The rest of its time by the server's clock when it was read; 0 once it is over. */
  readonly secondsLeft: number;
  /** The level the helper gave; `null` until it is approved. */
  readonly level: number | null;
  /** A helper has opened it, so their game may be under way. */
  readonly isStarted: boolean;
  /** `null` for a message, and when what is encrypted, or the folder it was to go into, is no longer there. */
  readonly comparison: EncryptionComparison | null;
  readonly cancel: SirenAction;
  /** **Approve it myself**, for an owner who can be their own helper. */
  readonly openOwn: SirenAction | null;
}

/** A request a helper opened, who may be its owner: never what is encrypted, nor whose character it is. */
export interface OpenedEncryptionRequest {
  readonly encryptionRequestId: string;
  readonly gameId: string;
  readonly itemKind: EncryptedItemKind;
  /** It is for moving something into an encrypted folder. */
  readonly isMove: boolean;
  /** `null` when the owner has no inbox on this network. */
  readonly ownerInboxName: string | null;
  /** The levels the helper can give; only the folder's own for a move into an encrypted folder. */
  readonly choices: readonly EncryptionChoice[];
  readonly maxKeystrokesPerSecond: number;
  readonly approve: SirenAction;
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

/** A request kept from before, which may be over by now. */
export async function resumeEncryptionRequest(
  client: ApiClient,
  { href, cancel }: Pick<EncryptionRequest, 'href' | 'cancel'>,
): Promise<EncryptionRequest> {
  try {
    return await readEncryptionRequest(client, href);
  } catch (error: unknown) {
    if (error instanceof ApiError && error.status === 404) {
      return {
        encryptionRequestId: '',
        href,
        code: '',
        state: 'over',
        hasRunOut: false,
        secondsLeft: 0,
        level: null,
        isStarted: true,
        comparison: null,
        cancel,
        openOwn: null,
      };
    }
    throw error;
  }
}

/** A request that cannot be cancelled only runs out by itself, so a failure is not reported. */
export function cancelEncryptionRequest(
  client: ApiClient,
  { cancel }: Pick<EncryptionRequest, 'cancel'>,
): void {
  client.submitAction(cancel, {}, { mayGiveUp: true }).catch(() => undefined);
}

export async function openEncryptionRequest(
  client: ApiClient,
  open: SirenAction,
  code: string,
): Promise<OpenedEncryptionRequest> {
  const entity = await client.submitAction(open, { code }, { mayGiveUp: true });
  const {
    encryptionRequestId,
    gameId,
    itemKind,
    isMove,
    ownerInboxName,
    choices,
    maxKeystrokesPerSecond,
  } = entity?.properties ?? {};
  const approve = entity === null ? null : findAction(entity, 'approve-encryption-request');
  if (
    typeof encryptionRequestId !== 'string' ||
    typeof gameId !== 'string' ||
    typeof maxKeystrokesPerSecond !== 'number' ||
    approve === null
  ) {
    throw unreadable();
  }
  return {
    encryptionRequestId,
    gameId,
    itemKind: readItemKind(itemKind),
    isMove: isMove === true,
    ownerInboxName: typeof ownerInboxName === 'string' ? ownerInboxName : null,
    choices: readChoices(choices),
    maxKeystrokesPerSecond,
    approve,
  };
}

/** The level a refused helper lacks, for the text that says so; empty for another error. */
export function neededLevel(error: unknown): string {
  return error instanceof ApiError ? (error.details.neededLevels?.[0] ?? '') : '';
}

/** @param requestId The same one again after a lost answer, so that the server answers with the first result. */
export async function approveEncryption(
  client: ApiClient,
  action: SirenAction,
  requestId: string,
  level: number,
): Promise<void> {
  await client.submitAction(action, { requestId, level }, { mayGiveUp: true });
}

/** @throws when `value` is none of the kinds. */
function readItemKind(value: unknown): EncryptedItemKind {
  if (itemKinds.includes(value)) {
    return value as EncryptedItemKind;
  }
  throw unreadable();
}

function readRequest(entity: SirenEntity | null): EncryptionRequest {
  if (entity === null) {
    throw unreadable();
  }
  const { encryptionRequestId, code, state, secondsLeft, level, isStarted, comparison } =
    entity.properties ?? {};
  const href = linkHref(entity, 'self');
  const cancel = findAction(entity, 'cancel-encryption-request');
  if (
    typeof encryptionRequestId !== 'string' ||
    typeof code !== 'string' ||
    typeof secondsLeft !== 'number' ||
    href === null ||
    cancel === null
  ) {
    throw unreadable();
  }
  return {
    encryptionRequestId,
    href,
    code,
    state: state === 'open' || state === 'approved' ? state : 'over',
    hasRunOut: state === 'expired',
    secondsLeft,
    level: typeof level === 'number' ? level : null,
    isStarted: isStarted === true,
    comparison: readComparison(comparison),
    cancel,
    openOwn: findAction(entity, 'open-encryption-request'),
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
