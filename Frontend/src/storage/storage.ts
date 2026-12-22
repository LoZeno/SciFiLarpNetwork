import { ApiError, type ApiClient } from '../api/client';
import { mediaContentRelation, type SirenAction, type SirenEntity } from '../api/siren';
import { readContentBlocks, type ContentBlock } from '../content/contentBlocks';
import { linkHref, resolveApiAddress } from '../device/deviceApi';
import { findAction } from '../networks/characterSession';

export const changedOnAnotherDeviceCode = 'errors.changedOnAnotherDevice';
export const removalChangedOnAnotherDeviceCode = 'errors.removalChangedOnAnotherDevice';

/** What a folder or a file can be asked to do; `change` renames a folder or edits a file. */
export interface StorageItemActions {
  readonly change: SirenAction;
  readonly move: SirenAction;
  readonly remove: SirenAction;
}

export interface StorageFolder {
  readonly folderId: string;
  readonly parentFolderId: string | null;
  readonly name: string;
  readonly createdAtUtc: string;
  /** When it was added, edited or renamed; a move is no change. */
  readonly changedAtUtc: string;
  readonly version: number;
  readonly actions: StorageItemActions;
}

export interface StorageFileSummary {
  readonly fileId: string;
  readonly parentFolderId: string | null;
  readonly title: string;
  readonly createdAtUtc: string;
  /** When it was added, edited or renamed; a move is no change. */
  readonly changedAtUtc: string;
  readonly href: string;
}

export interface Storage {
  readonly folders: readonly StorageFolder[];
  readonly files: readonly StorageFileSummary[];
  readonly addFolder: SirenAction;
  readonly addFile: SirenAction;
  readonly preview: SirenAction;
  readonly close: SirenAction;
  /** Where a picture or video is loaded, with `{mediaId}` to fill in. */
  readonly mediaContent: string | null;
}

export interface StorageFile {
  readonly fileId: string;
  readonly parentFolderId: string | null;
  readonly title: string;
  /** The body as typed. */
  readonly body: string;
  readonly bodyBlocks: readonly ContentBlock[];
  readonly version: number;
  readonly actions: StorageItemActions;
  readonly mediaContent: string | null;
}

/** What the player typed in the file form. */
export interface StorageFileDraft {
  readonly title: string;
  readonly body: string;
}

export const emptyFileDraft: StorageFileDraft = { title: '', body: '' };

export async function loadStorage(client: ApiClient, href: string): Promise<Storage> {
  const entity = await client.getResource(href);
  const entities = entity.entities ?? [];
  return {
    folders: entities.flatMap(readFolder),
    files: entities.flatMap(readFileSummary),
    addFolder: requiredAction(entity, 'add-folder'),
    addFile: requiredAction(entity, 'add-file'),
    preview: requiredAction(entity, 'preview-body'),
    close: requiredAction(entity, 'close-request'),
    mediaContent: linkHref(entity, mediaContentRelation),
  };
}

export async function loadStorageFile(client: ApiClient, href: string): Promise<StorageFile> {
  const entity = await client.getResource(href);
  const { fileId, parentFolderId, title, body, bodyBlocks, version } = entity.properties ?? {};
  if (
    typeof fileId !== 'string' ||
    typeof title !== 'string' ||
    typeof body !== 'string' ||
    typeof version !== 'number'
  ) {
    throw unreadable();
  }
  return {
    fileId,
    parentFolderId: typeof parentFolderId === 'string' ? parentFolderId : null,
    title,
    body,
    bodyBlocks: readContentBlocks(bodyBlocks),
    version,
    actions: itemActions(entity, 'file'),
    mediaContent: linkHref(entity, mediaContentRelation),
  };
}

/** @param fileId The file being edited, whose pictures and videos may stay; `null` for a new file. */
export async function previewBody(
  client: ApiClient,
  action: SirenAction,
  fileId: string | null,
  body: string,
): Promise<readonly ContentBlock[]> {
  const entity = await client.submitAction(action, fileId === null ? { body } : { fileId, body }, {
    mayGiveUp: true,
  });
  return readContentBlocks(entity?.properties?.blocks);
}

/** Closes an unanswered Storage request; returns what it had done, or `null` when it did nothing. */
export async function closeStorageRequest(
  client: ApiClient,
  action: SirenAction,
  kind: string,
  requestId: string,
): Promise<SirenEntity | null> {
  const entity = await client.submitAction(
    action,
    { requestId, action: kind },
    { mayGiveUp: true },
  );
  if (entity === null || typeof entity.properties?.succeeded !== 'boolean') {
    throw unreadable();
  }
  return entity.properties.succeeded ? entity : null;
}

/** The folder or file an answer is about, and its version after the change. */
export function readSaved(entity: SirenEntity): {
  readonly itemId: string;
  readonly version: number;
} {
  const { itemId, version } = entity.properties ?? {};
  if (typeof itemId !== 'string' || typeof version !== 'number') {
    throw unreadable();
  }
  return { itemId, version };
}

export function itemActions(entity: SirenEntity, item: 'file' | 'folder'): StorageItemActions {
  return {
    change: requiredAction(entity, item === 'file' ? 'edit-file' : 'rename-folder'),
    move: requiredAction(entity, `move-${item}`),
    remove: requiredAction(entity, `remove-${item}`),
  };
}

/** Where a picture or video placed in a Storage file is loaded, from the link a Storage resource gives. */
export function storageMediaAddress(template: string | null): (mediaId: string) => string | null {
  return (mediaId) => {
    const address = mediaAddress(template, mediaId);
    return address === null ? null : resolveApiAddress(address);
  };
}

/** The address of a picture or video, from the link a Storage resource gives. */
export function mediaAddress(template: string | null, mediaId: string): string | null {
  return template === null ? null : template.replace('{mediaId}', encodeURIComponent(mediaId));
}

function requiredAction(entity: SirenEntity, name: string): SirenAction {
  const action = findAction(entity, name);
  if (action === null) {
    throw unreadable();
  }
  return action;
}

function readFolder(entity: SirenEntity): readonly StorageFolder[] {
  if (!entity.class?.includes('storage-folder')) {
    return [];
  }
  const { folderId, parentFolderId, name, createdAtUtc, changedAtUtc, version } =
    entity.properties ?? {};
  return typeof folderId === 'string' &&
    typeof name === 'string' &&
    typeof createdAtUtc === 'string' &&
    typeof changedAtUtc === 'string' &&
    typeof version === 'number'
    ? [
        {
          folderId,
          parentFolderId: typeof parentFolderId === 'string' ? parentFolderId : null,
          name,
          createdAtUtc,
          changedAtUtc,
          version,
          actions: itemActions(entity, 'folder'),
        },
      ]
    : [];
}

function readFileSummary(entity: SirenEntity): readonly StorageFileSummary[] {
  if (!entity.class?.includes('storage-file') || entity.href === undefined) {
    return [];
  }
  const { fileId, parentFolderId, title, createdAtUtc, changedAtUtc } = entity.properties ?? {};
  return typeof fileId === 'string' &&
    typeof title === 'string' &&
    typeof createdAtUtc === 'string' &&
    typeof changedAtUtc === 'string'
    ? [
        {
          fileId,
          parentFolderId: typeof parentFolderId === 'string' ? parentFolderId : null,
          title,
          createdAtUtc,
          changedAtUtc,
          href: entity.href,
        },
      ]
    : [];
}

function unreadable(): ApiError {
  return new ApiError(500, 'errors.requestFailed');
}
