import { ApiError, type ApiClient } from '../api/client';
import { mediaContentRelation, type SirenAction, type SirenEntity } from '../api/siren';
import { readContentBlocks, type ContentBlock } from '../content/contentBlocks';
import type { TreeFile, TreeFolder } from '../content/contentTree';
import { linkHref } from '../device/deviceApi';
import { findAction } from '../networks/characterSession';
import { readLessProtectedCopy, type LessProtectedCopy } from '../storage/lessProtectedCopy';

/** Refused for good: the card is deactivated, the access code changed, or the opening is of an earlier session. */
export const datapadNoLongerWorksCode = 'errors.datapadNoLongerWorks';

export interface DatapadReader {
  readonly open: SirenAction;
  /** Long enough for a QR code, which a scanner that works as a keyboard types into the field. */
  readonly maximumCodeLength: number;
}

export interface FolderRemoval {
  readonly action: SirenAction;
  /** The version the delete is based on. */
  readonly version: number;
}

export interface DatapadFolder extends TreeFolder {
  readonly isLocked: boolean;
  /** The level of the lock, only when a hacker may know it. */
  readonly encryptionLevel?: number;
  /** Offered for an open folder of a read-write datapad (SPEC-66). */
  readonly removal: FolderRemoval | null;
}

export interface DatapadFileSummary extends TreeFile {
  readonly isLocked: boolean;
  readonly encryptionLevel?: number;
  /** Where the file is read; `null` for a locked one. */
  readonly href: string | null;
}

/** What a datapad shows of itself: everything but the text of its files. */
export interface DatapadTree {
  readonly name: string;
  /** A protected datapad lists nothing. */
  readonly isProtected: boolean;
  /** Whether players may delete what is open to them. */
  readonly isReadWrite: boolean;
  readonly folders: readonly DatapadFolder[];
  readonly files: readonly DatapadFileSummary[];
}

export interface OpenedDatapad extends DatapadTree {
  /** Where this opening is read again; it works only in the session that made it. */
  readonly href: string;
  /** Settles a delete whose answer never arrived. */
  readonly closeRequest: SirenAction | null;
}

export interface DatapadFile {
  readonly fileId: string;
  readonly title: string;
  /** The version a delete is based on. */
  readonly version: number;
  readonly bodyBlocks: readonly ContentBlock[];
  readonly save: SirenAction;
  /** Offered on a read-write datapad (SPEC-66). */
  readonly remove: SirenAction | null;
  readonly mediaContent: string | null;
  readonly href: string;
  /** What to warn about before the file is saved to the Storage. */
  readonly lessProtectedCopy: LessProtectedCopy | null;
  /** Offered until the character has seen the hacked file decode, once (SPEC-37). */
  readonly markDecoded: SirenAction | null;
}

export async function loadDatapadReader(client: ApiClient, href: string): Promise<DatapadReader> {
  const entity = await client.getResource(href);
  const open = findAction(entity, 'open-datapad');
  const maximumCodeLength = entity.properties?.maximumCodeLength;
  if (open === null || typeof maximumCodeLength !== 'number') {
    throw unreadable();
  }
  return { open, maximumCodeLength };
}

/** @param code The access code, or the QR code of a card; the server tells them apart. */
export async function openDatapad(
  client: ApiClient,
  action: SirenAction,
  code: string,
): Promise<OpenedDatapad> {
  const entity = await client.submitAction(action, { accessCode: code }, { mayGiveUp: true });
  if (entity === null) {
    throw unreadable();
  }
  return readOpened(entity);
}

export async function loadOpenedDatapad(client: ApiClient, href: string): Promise<OpenedDatapad> {
  return readOpened(await client.getResource(href));
}

export async function loadDatapadFile(client: ApiClient, href: string): Promise<DatapadFile> {
  const entity = await client.getResource(href);
  const { fileId, title, version, bodyBlocks } = entity.properties ?? {};
  const save = findAction(entity, 'save-to-storage');
  if (
    typeof fileId !== 'string' ||
    typeof title !== 'string' ||
    typeof version !== 'number' ||
    save === null
  ) {
    throw unreadable();
  }
  return {
    fileId,
    title,
    version,
    bodyBlocks: readContentBlocks(bodyBlocks),
    save,
    remove: findAction(entity, 'delete-datapad-file'),
    mediaContent: linkHref(entity, mediaContentRelation),
    href,
    lessProtectedCopy: readLessProtectedCopy(entity),
    markDecoded: findAction(entity, 'mark-decoded'),
  };
}

function readOpened(entity: SirenEntity): OpenedDatapad {
  const href = linkHref(entity, 'self');
  if (href === null) {
    throw unreadable();
  }
  return { href, closeRequest: findAction(entity, 'close-request'), ...readDatapadTree(entity) };
}

export function readDatapadTree(entity: SirenEntity): DatapadTree {
  const { name, isProtected, isReadWrite } = entity.properties ?? {};
  if (
    typeof name !== 'string' ||
    typeof isProtected !== 'boolean' ||
    typeof isReadWrite !== 'boolean'
  ) {
    throw unreadable();
  }
  const entities = entity.entities ?? [];
  return {
    name,
    isProtected,
    isReadWrite,
    folders: entities.flatMap(readFolder),
    files: entities.flatMap(readFile),
  };
}

function readFolder(entity: SirenEntity): readonly DatapadFolder[] {
  const { folderId, name } = entity.properties ?? {};
  const placed = readPlaced(entity);
  return entity.class?.includes('datapad-folder') === true &&
    typeof folderId === 'string' &&
    typeof name === 'string' &&
    placed !== null
    ? [
        {
          folderId,
          name,
          removal: readFolderRemoval(entity),
          ...placed,
        },
      ]
    : [];
}

function readFolderRemoval({ actions, properties }: SirenEntity): FolderRemoval | null {
  const action = actions?.find(({ name }) => name === 'delete-datapad-folder');
  const version = properties?.version;
  return action !== undefined && typeof version === 'number' ? { action, version } : null;
}

function readFile(entity: SirenEntity): readonly DatapadFileSummary[] {
  const { fileId, title } = entity.properties ?? {};
  const placed = readPlaced(entity);
  return entity.class?.includes('datapad-file') === true &&
    typeof fileId === 'string' &&
    typeof title === 'string' &&
    placed !== null
    ? [{ fileId, title, href: entity.href ?? null, ...placed }]
    : [];
}

/** What a folder and a file have in common. */
function readPlaced(
  entity: SirenEntity,
): Pick<DatapadFolder, 'parentFolderId' | 'createdAtUtc' | 'isLocked' | 'encryptionLevel'> | null {
  const { parentFolderId, createdAtUtc, isLocked, level } = entity.properties ?? {};
  return typeof createdAtUtc === 'string' && typeof isLocked === 'boolean'
    ? {
        parentFolderId: typeof parentFolderId === 'string' ? parentFolderId : null,
        createdAtUtc,
        isLocked,
        ...(typeof level === 'number' ? { encryptionLevel: level } : {}),
      }
    : null;
}

function unreadable(): ApiError {
  return new ApiError(500, 'errors.requestFailed');
}
