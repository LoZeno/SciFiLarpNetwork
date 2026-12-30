import type { ApiClient } from '../api/client';
import { encryptionLevelsRelation, type SirenAction, type SirenEntity } from '../api/siren';
import { readDatapadTree } from '../datapads/datapads';
import { linkHref } from '../device/deviceApi';
import { readChoices, type EncryptionChoice } from '../encryption/encryptionGame';
import { unreadable } from '../identification/cardIdentification';
import { findAction } from '../networks/characterSession';
import type { ComputerDatapad } from './useComputerDatapad';

/** A datapad in **Encrypt a datapad** (SPEC-67): its names and locks, never the text of a file. */
export interface DatapadToEncrypt extends ComputerDatapad {
  /** Where to read the levels the datapad itself can get; `null` when it cannot be encrypted. */
  readonly levelsHref: string | null;
  /** The same for each folder and file that can be encrypted, by its id. */
  readonly itemLevelsHrefs: ReadonlyMap<string, string>;
}

/** The levels an item can get, and the numbers its minigame goes by. */
export interface OfferedLevels {
  readonly choices: readonly EncryptionChoice[];
  readonly maxKeystrokesPerSecond: number;
  /** The game to go on with; `null` before it starts. */
  readonly gameId: string | null;
  /** `null` when no level is left for the player to give. */
  readonly encrypt: {
    readonly start: SirenAction;
    readonly save: SirenAction;
    readonly version: number;
  } | null;
}

/** @param code The access code, or the QR code of a card; the server tells them apart. */
export async function openDatapadToEncrypt(
  client: ApiClient,
  action: SirenAction,
  code: string,
): Promise<DatapadToEncrypt> {
  return readDatapad(await client.submitAction(action, { accessCode: code }, { mayGiveUp: true }));
}

export async function loadDatapadToEncrypt(
  client: ApiClient,
  href: string,
): Promise<DatapadToEncrypt> {
  return readDatapad(await client.getResource(href));
}

export async function loadEncryptionLevels(
  client: ApiClient,
  href: string,
): Promise<OfferedLevels> {
  return readLevels(await client.getResource(href));
}

/**
 * Starts the game on the server, which counts its time, or goes on with the one started before (SPEC-73).
 * @param playedSeconds How much of that one was played, so that the server can tell whether a new one is over sooner.
 */
export async function startDatapadEncryption(
  client: ApiClient,
  { start, version }: NonNullable<OfferedLevels['encrypt']>,
  playedSeconds: number,
): Promise<OfferedLevels> {
  const entity = await client.submitAction(start, { version, playedSeconds }, { mayGiveUp: true });
  if (entity === null) {
    throw unreadable();
  }
  return readLevels(entity);
}

/** @param requestId The same one again after a lost answer, so that the server answers with the first result. */
export async function encryptDatapadItem(
  client: ApiClient,
  { save, version }: NonNullable<OfferedLevels['encrypt']>,
  requestId: string,
  level: number,
): Promise<void> {
  await client.submitAction(save, { requestId, level, version }, { mayGiveUp: true });
}

function readLevels(entity: SirenEntity): OfferedLevels {
  const { choices, maxKeystrokesPerSecond, gameId } = entity.properties ?? {};
  if (typeof maxKeystrokesPerSecond !== 'number') {
    throw unreadable();
  }
  return {
    choices: readChoices(choices),
    maxKeystrokesPerSecond,
    gameId: typeof gameId === 'string' ? gameId : null,
    encrypt: readEncrypt(entity),
  };
}

function readEncrypt(entity: SirenEntity): OfferedLevels['encrypt'] {
  const start = findAction(entity, 'start-datapad-encryption');
  const save = findAction(entity, 'encrypt-datapad-item');
  if (start === null || save === null) {
    return null;
  }
  const version = save.fields?.find(({ name }) => name === 'version')?.value;
  if (typeof version !== 'number') {
    throw unreadable();
  }
  return { start, save, version };
}

function readDatapad(entity: SirenEntity | null): DatapadToEncrypt {
  const href = entity === null ? null : linkHref(entity, 'self');
  if (entity === null || href === null) {
    throw unreadable();
  }
  return {
    ...readDatapadTree(entity),
    href,
    levelsHref: linkHref(entity, encryptionLevelsRelation),
    itemLevelsHrefs: new Map((entity.entities ?? []).flatMap(readItemLevels)),
  };
}

function readItemLevels(item: SirenEntity): readonly (readonly [string, string])[] {
  const { folderId, fileId } = item.properties ?? {};
  const id = folderId ?? fileId;
  const href = linkHref(item, encryptionLevelsRelation);
  return typeof id === 'string' && href !== null ? [[id, href]] : [];
}
