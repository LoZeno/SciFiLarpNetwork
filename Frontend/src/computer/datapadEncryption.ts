import type { ApiClient } from '../api/client';
import { encryptionLevelsRelation, type SirenAction, type SirenEntity } from '../api/siren';
import { readDatapadTree } from '../datapads/datapads';
import { linkHref } from '../device/deviceApi';
import type { EncryptionPace } from '../encryption/encryptionGame';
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

/** The levels an item can get, and the pace of its minigame, as they were when the player chose the item. */
export interface OfferedLevels {
  readonly lowestLevel: number;
  readonly highestLevel: number;
  readonly pace: EncryptionPace;
  /** `null` when no level is left for the player to give. */
  readonly encrypt: { readonly action: SirenAction; readonly version: number } | null;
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
  const entity = await client.getResource(href);
  const { lowestLevel, highestLevel, maxKeystrokesPerSecond, encryptionSecondsPerLevel } =
    entity.properties ?? {};
  if (
    typeof lowestLevel !== 'number' ||
    typeof highestLevel !== 'number' ||
    typeof maxKeystrokesPerSecond !== 'number' ||
    typeof encryptionSecondsPerLevel !== 'number'
  ) {
    throw unreadable();
  }
  return {
    lowestLevel,
    highestLevel,
    pace: { maxKeystrokesPerSecond, secondsPerLevel: encryptionSecondsPerLevel },
    encrypt: readEncrypt(entity),
  };
}

/** @param requestId The same one again after a lost answer, so that the server answers with the first result. */
export async function encryptDatapadItem(
  client: ApiClient,
  { action, version }: NonNullable<OfferedLevels['encrypt']>,
  requestId: string,
  level: number,
): Promise<void> {
  await client.submitAction(action, { requestId, level, version }, { mayGiveUp: true });
}

function readEncrypt(entity: SirenEntity): OfferedLevels['encrypt'] {
  const action = findAction(entity, 'encrypt-datapad-item');
  if (action === null) {
    return null;
  }
  const version = action.fields?.find(({ name }) => name === 'version')?.value;
  if (typeof version !== 'number') {
    throw unreadable();
  }
  return { action, version };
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
