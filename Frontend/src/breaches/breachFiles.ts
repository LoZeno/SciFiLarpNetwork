import type { ApiClient } from '../api/client';
import { mediaContentRelation, type SirenAction, type SirenEntity } from '../api/siren';
import { readContentBlocks, type ContentBlock } from '../content/contentBlocks';
import type { TreeFile, TreeFolder } from '../content/contentTree';
import { linkHref } from '../device/deviceApi';
import type { HackedTarget } from '../hacking/HackingChallengeLayer';
import { unreadable } from '../identification/cardIdentification';
import { findAction } from '../networks/characterSession';

/** The file is gone, or behind a lock that does not show it. */
export const breachFileGoneCode = 'errors.breachFileGone';

/** The file's title shows, but its text opens only with a won challenge. */
export const breachFileLockedCode = 'errors.breachFileLocked';

export interface BreachFolder extends TreeFolder {
  readonly isLocked: boolean;
  /** The level of the lock, only while the game shows levels to hackers (SPEC-26). */
  readonly encryptionLevel?: number;
}

export interface BreachFile extends TreeFile {
  readonly isLocked: boolean;
  readonly encryptionLevel?: number;
  /** Reads the file; `null` for a locked one. */
  readonly open: SirenAction | null;
}

/** The folders and files of an open Storage, without what is inside a locked folder (WEBFORM-11). */
export interface BreachFiles {
  readonly folders: readonly BreachFolder[];
  readonly files: readonly BreachFile[];
}

export interface OpenBreachFile {
  readonly fileId: string;
  readonly title: string;
  readonly bodyBlocks: readonly ContentBlock[];
  readonly mediaContent: string | null;
  readonly copyToDatapad: SirenAction;
  /** Offered until the hacker has seen the hacked file decode, once in a breach. */
  readonly markDecoded: SirenAction | null;
}

export async function loadBreachFiles(client: ApiClient, href: string): Promise<BreachFiles> {
  const entities = (await client.getResource(href)).entities ?? [];
  return { folders: entities.flatMap(readFolder), files: entities.flatMap(readFile) };
}

/** Reads an open file. Only the first time goes to the hacking log, so asking again does no harm. */
export async function openBreachFile(
  client: ApiClient,
  action: SirenAction,
): Promise<OpenBreachFile> {
  const entity = await client.submitAction(action, {}, { mayGiveUp: true });
  const { fileId, title, bodyBlocks } = entity?.properties ?? {};
  const copyToDatapad = entity === null ? null : findAction(entity, 'copy-to-datapad');
  if (
    entity === null ||
    typeof fileId !== 'string' ||
    typeof title !== 'string' ||
    copyToDatapad === null
  ) {
    throw unreadable();
  }
  return {
    fileId,
    title,
    bodyBlocks: readContentBlocks(bodyBlocks),
    mediaContent: linkHref(entity, mediaContentRelation),
    copyToDatapad,
    markDecoded: findAction(entity, 'mark-decoded'),
  };
}

export function folderTarget({ folderId, name, encryptionLevel }: BreachFolder): HackedTarget {
  return {
    kind: 'personalFolder',
    id: folderId,
    name,
    level: encryptionLevel ?? null,
    takesPlug: true,
  };
}

export function fileTarget({ fileId, title, encryptionLevel }: BreachFile): HackedTarget {
  return {
    kind: 'personalFile',
    id: fileId,
    name: title,
    level: encryptionLevel ?? null,
    takesPlug: true,
  };
}

function readFolder(entity: SirenEntity): readonly BreachFolder[] {
  const { folderId, name } = entity.properties ?? {};
  const placed = readPlaced(entity);
  return entity.class?.includes('breach-folder') === true &&
    typeof folderId === 'string' &&
    typeof name === 'string' &&
    placed !== null
    ? [{ folderId, name, ...placed }]
    : [];
}

function readFile(entity: SirenEntity): readonly BreachFile[] {
  const { fileId, title } = entity.properties ?? {};
  const placed = readPlaced(entity);
  return entity.class?.includes('breach-file') === true &&
    typeof fileId === 'string' &&
    typeof title === 'string' &&
    placed !== null
    ? [{ fileId, title, open: findAction(entity, 'open-file'), ...placed }]
    : [];
}

/** What a folder and a file have in common. */
function readPlaced(entity: SirenEntity): Omit<BreachFolder, 'folderId' | 'name'> | null {
  const { parentFolderId, createdAtUtc, changedAtUtc, isLocked, level } = entity.properties ?? {};
  return typeof createdAtUtc === 'string' && typeof isLocked === 'boolean'
    ? {
        parentFolderId: typeof parentFolderId === 'string' ? parentFolderId : null,
        createdAtUtc,
        ...(typeof changedAtUtc === 'string' ? { changedAtUtc } : {}),
        isLocked,
        ...(typeof level === 'number' ? { encryptionLevel: level } : {}),
      }
    : null;
}
