import { ApiError, type ActionValue } from '../api/client';
import type { ClientRequests, RecordCommand, SettledCommand } from '../api/clientRequests';
import type { SirenAction } from '../api/siren';
import { linkHref } from '../device/deviceApi';
import type { EncryptionComparison, LevelChange } from '../encryption/encryptionRequest';
import { itemActions, readSaved, type StorageItemActions } from './storage';

export type StorageItemKind = 'file' | 'folder';

/** The folder or file a form, a move or a removal is about, as far as this client knows what the server holds. */
export type StorageTarget =
  | {
      readonly state: 'new';
      readonly item: StorageItemKind;
      /** Tells this new item from another one typed later. */
      readonly subject: string;
      readonly add: SirenAction;
      readonly parentFolderId: string | null;
    }
  | ExistingStorageItem;

export interface ExistingStorageItem {
  readonly state: 'existing';
  readonly item: StorageItemKind;
  readonly subject: string;
  readonly itemId: string;
  readonly version: number;
  readonly actions: StorageItemActions;
}

/** The player's own earlier removal turned out to have worked, so there is nothing left to change. */
export const alreadyRemoved = 'removed';

export interface SavedStorageItem {
  readonly itemId: string;
  /** The item's version after this save. */
  readonly version: number;
  /** The item's address in the API. */
  readonly href: string;
}

/** What is typed for the item: a folder's name, or a file's title and body. */
export type StorageItemValues =
  { readonly name: string } | { readonly title: string; readonly body: string };

export function existingItem(
  item: StorageItemKind,
  itemId: string,
  version: number,
  actions: StorageItemActions,
): ExistingStorageItem {
  return { state: 'existing', item, subject: itemId, itemId, version, actions };
}

/**
 * Saves the typed folder or file. When an earlier request's answer was lost, it first learns what that request did, so
 * nothing is added twice and the player's own change never makes this one stale.
 * @param onSettled Receives what the server holds now, to be used when saving has to be tried again.
 */
export async function saveItem(
  requests: ClientRequests,
  target: StorageTarget,
  values: StorageItemValues,
  onSettled: (target: StorageTarget) => void,
): Promise<SavedStorageItem | typeof alreadyRemoved> {
  const current = await settled(requests, target, saveCommand(target, values));
  if (current === alreadyRemoved) {
    return alreadyRemoved;
  }

  onSettled(current);
  const answer = await requests.send(saveCommand(current, values));
  const href = linkHref(answer, 'item');
  if (href === null) {
    throw new ApiError(500, 'errors.requestFailed');
  }
  return { ...readSaved(answer), href };
}

/**
 * @param parentFolderId The folder to move into; `null` for the top of the Storage.
 * @param levels The levels the player was shown; the server refuses the move when they are others now.
 * @param encryptionRequestId The approved request that lets a file into an encrypted folder.
 */
export async function moveItem(
  requests: ClientRequests,
  target: ExistingStorageItem,
  parentFolderId: string | null,
  levels: LevelChange,
  onSettled: (target: ExistingStorageItem) => void,
  encryptionRequestId: string | null = null,
): Promise<typeof alreadyRemoved | number> {
  const command = (moved: ExistingStorageItem) =>
    moveCommand(moved, parentFolderId, levels, encryptionRequestId);
  const current = await settled(requests, target, command(target));
  if (current === alreadyRemoved || current.state === 'new') {
    return alreadyRemoved;
  }

  onSettled(current);
  return readSaved(await requests.send(command(current))).version;
}

/**
 * Confirms an approved encryption request, which saves its level on the item.
 * @param comparison What the player was shown; the server refuses the confirmation when it is out of date.
 * @returns the item's version after the encryption.
 */
export async function encryptItem(
  requests: ClientRequests,
  target: ExistingStorageItem,
  encryptionRequestId: string,
  { version, levelBefore, levelAfter }: EncryptionComparison,
): Promise<number> {
  const command: RecordCommand = {
    kind: target.item === 'file' ? 'encryptFile' : 'encryptFolder',
    subject: target.subject,
    action: target.actions.encrypt,
    values: { encryptionRequestId, version, levelBefore, levelAfter },
  };
  await requests.settle(command);
  return readSaved(await requests.send(command)).version;
}

export async function removeItem(
  requests: ClientRequests,
  target: ExistingStorageItem,
  onSettled: (target: ExistingStorageItem) => void,
): Promise<void> {
  const current = await settled(requests, target, removeCommand(target));
  if (current === alreadyRemoved || current.state === 'new') {
    return;
  }

  onSettled(current);
  await requests.send(removeCommand(current));
}

async function settled(
  requests: ClientRequests,
  target: StorageTarget,
  command: RecordCommand,
): Promise<StorageTarget | typeof alreadyRemoved> {
  const earlier = await requests.settle(command);
  return earlier === null ? target : afterSettled(target, earlier);
}

function saveCommand(target: StorageTarget, values: StorageItemValues): RecordCommand {
  const kind = target.item === 'file' ? 'File' : 'Folder';
  return target.state === 'new'
    ? {
        kind: `add${kind}`,
        subject: target.subject,
        action: target.add,
        values: { ...values, ...parent(target.parentFolderId) },
      }
    : {
        kind: target.item === 'file' ? 'editFile' : 'renameFolder',
        subject: target.subject,
        action: target.actions.change,
        values: { version: target.version, ...values },
      };
}

function moveCommand(
  target: ExistingStorageItem,
  parentFolderId: string | null,
  { levelBefore, levelAfter }: LevelChange,
  encryptionRequestId: string | null,
): RecordCommand {
  return {
    kind: target.item === 'file' ? 'moveFile' : 'moveFolder',
    subject: target.subject,
    action: target.actions.move,
    values: {
      version: target.version,
      ...parent(parentFolderId),
      levelBefore,
      levelAfter,
      ...(encryptionRequestId === null ? {} : { encryptionRequestId }),
    },
  };
}

function removeCommand(target: ExistingStorageItem): RecordCommand {
  return {
    kind: target.item === 'file' ? 'removeFile' : 'removeFolder',
    subject: target.subject,
    action: target.actions.remove,
    values: { version: target.version },
  };
}

/** The top of the Storage is sent as no folder at all. */
function parent(folderId: string | null): Readonly<Record<string, ActionValue>> {
  return folderId === null ? {} : { parentFolderId: folderId };
}

/** What `target` became through the player's own earlier request, when that request was about the same item. */
function afterSettled(
  target: StorageTarget,
  { command, result }: SettledCommand,
): StorageTarget | typeof alreadyRemoved {
  const { itemId, version } = readSaved(result);
  const isSameItem =
    command.subject === target.subject || (target.state === 'existing' && target.itemId === itemId);
  if (!isSameItem) {
    return target;
  }

  if (command.kind.startsWith('remove')) {
    return alreadyRemoved;
  }

  const knownVersion = target.state === 'existing' ? target.version : 0;
  return {
    state: 'existing',
    item: target.item,
    subject: target.subject,
    itemId,
    version: Math.max(version, knownVersion),
    actions: itemActions(result, target.item),
  };
}
