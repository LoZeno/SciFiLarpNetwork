import { ApiError, type ApiClient } from '../api/client';
import { mediaContentRelation, type SirenAction, type SirenEntity } from '../api/siren';
import { readContentBlocks, type ContentBlock } from '../content/contentBlocks';
import type { TreeFile, TreeFolder } from '../content/contentTree';
import { linkHref } from '../device/deviceApi';
import { findAction } from '../networks/characterSession';

/** Refused for good: the card is deactivated, the access code changed, or the opening is of an earlier session. */
export const datapadNoLongerWorksCode = 'errors.datapadNoLongerWorks';

export interface DatapadReader {
  readonly open: SirenAction;
  /** Long enough for a QR code, which a scanner that works as a keyboard types into the field. */
  readonly maximumCodeLength: number;
}

export interface DatapadFolder extends TreeFolder {
  readonly isLocked: boolean;
}

export interface DatapadFileSummary extends TreeFile {
  readonly isLocked: boolean;
  /** Where the file is read; `null` for a locked one. */
  readonly href: string | null;
}

export interface OpenedDatapad {
  /** Where this opening is read again; it works only in the session that made it. */
  readonly href: string;
  readonly name: string;
  /** A protected datapad lists nothing. */
  readonly isProtected: boolean;
  readonly folders: readonly DatapadFolder[];
  readonly files: readonly DatapadFileSummary[];
}

export interface DatapadFile {
  readonly fileId: string;
  readonly title: string;
  readonly bodyBlocks: readonly ContentBlock[];
  readonly save: SirenAction;
  readonly mediaContent: string | null;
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
  const { fileId, title, bodyBlocks } = entity.properties ?? {};
  const save = findAction(entity, 'save-to-storage');
  if (typeof fileId !== 'string' || typeof title !== 'string' || save === null) {
    throw unreadable();
  }
  return {
    fileId,
    title,
    bodyBlocks: readContentBlocks(bodyBlocks),
    save,
    mediaContent: linkHref(entity, mediaContentRelation),
  };
}

function readOpened(entity: SirenEntity): OpenedDatapad {
  const { name, isProtected } = entity.properties ?? {};
  const href = linkHref(entity, 'self');
  if (typeof name !== 'string' || typeof isProtected !== 'boolean' || href === null) {
    throw unreadable();
  }
  const entities = entity.entities ?? [];
  return {
    href,
    name,
    isProtected,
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
    ? [{ folderId, name, ...placed }]
    : [];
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
): Pick<DatapadFolder, 'parentFolderId' | 'createdAtUtc' | 'isLocked'> | null {
  const { parentFolderId, createdAtUtc, isLocked } = entity.properties ?? {};
  return typeof createdAtUtc === 'string' && typeof isLocked === 'boolean'
    ? {
        parentFolderId: typeof parentFolderId === 'string' ? parentFolderId : null,
        createdAtUtc,
        isLocked,
      }
    : null;
}

function unreadable(): ApiError {
  return new ApiError(500, 'errors.requestFailed');
}
