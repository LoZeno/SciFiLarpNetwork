import type { Storage, StorageFileSummary, StorageFolder } from './storage';

/** How the tree is sorted; folders always come before files (MANAGER-08). */
export type StorageSort = 'name' | 'date';

export type StorageTreeRow =
  | {
      readonly kind: 'folder';
      readonly folder: StorageFolder;
      readonly depth: number;
      readonly isOpen: boolean;
    }
  | { readonly kind: 'file'; readonly file: StorageFileSummary; readonly depth: number };

/** A folder a folder or file can go into; `null` is the top of the Storage. */
export interface StorageDestination {
  readonly folderId: string | null;
  readonly depth: number;
  readonly name: string;
}

interface Named {
  readonly label: string;
  readonly createdAtUtc: string;
}

/** The rows of the tree as drawn: the contents of an open folder follow it, one level deeper. */
export function treeRows(
  storage: Pick<Storage, 'folders' | 'files'>,
  sort: StorageSort,
  openFolderIds: ReadonlySet<string>,
  locale: string,
): readonly StorageTreeRow[] {
  const rows: StorageTreeRow[] = [];
  const visit = (parentFolderId: string | null, depth: number) => {
    for (const folder of sorted(
      foldersIn(storage.folders, parentFolderId),
      sort,
      locale,
      folderLabel,
    )) {
      const isOpen = openFolderIds.has(folder.folderId);
      rows.push({ kind: 'folder', folder, depth, isOpen });
      if (isOpen) {
        visit(folder.folderId, depth + 1);
      }
    }
    const files = storage.files.filter((file) => file.parentFolderId === parentFolderId);
    for (const file of sorted(files, sort, locale, fileLabel)) {
      rows.push({ kind: 'file', file, depth });
    }
  };
  visit(null, 0);
  return rows;
}

/**
 * Every folder a folder or file can be moved or added to, by name, as an indented list. A moved folder cannot go into
 * itself or into a folder inside it, so those are left out.
 * @param topName What the top of the Storage is called in the list.
 */
export function destinations(
  folders: readonly StorageFolder[],
  topName: string,
  locale: string,
  movedFolderId: string | null = null,
): readonly StorageDestination[] {
  const choices: StorageDestination[] = [{ folderId: null, depth: 0, name: topName }];
  const visit = (parentFolderId: string | null, depth: number) => {
    for (const folder of sorted(foldersIn(folders, parentFolderId), 'name', locale, folderLabel)) {
      if (folder.folderId !== movedFolderId) {
        choices.push({ folderId: folder.folderId, depth, name: folder.name });
        visit(folder.folderId, depth + 1);
      }
    }
  };
  visit(null, 1);
  return choices;
}

/** The folders that hold `folderId`, from the top down, so they can be opened to show it. */
export function foldersAbove(
  folders: readonly StorageFolder[],
  folderId: string | null,
): readonly string[] {
  const above: string[] = [];
  let current = folders.find((folder) => folder.folderId === folderId);
  while (current !== undefined && !above.includes(current.folderId)) {
    above.unshift(current.folderId);
    current = folders.find((folder) => folder.folderId === current?.parentFolderId);
  }
  return above;
}

function foldersIn(folders: readonly StorageFolder[], parentFolderId: string | null) {
  return folders.filter((folder) => folder.parentFolderId === parentFolderId);
}

function folderLabel(folder: StorageFolder): Named {
  return { label: folder.name, createdAtUtc: folder.createdAtUtc };
}

function fileLabel(file: StorageFileSummary): Named {
  return { label: file.title, createdAtUtc: file.createdAtUtc };
}

/** By name A to Z ignoring case in the player's language, or by creation date, oldest first. */
function sorted<T>(
  items: readonly T[],
  sort: StorageSort,
  locale: string,
  named: (item: T) => Named,
): T[] {
  return [...items].sort((one, other) => {
    const first = named(one);
    const second = named(other);
    const byName = first.label.localeCompare(second.label, locale, { sensitivity: 'base' });
    const byDate = Date.parse(first.createdAtUtc) - Date.parse(second.createdAtUtc);
    return sort === 'name' ? byName || byDate : byDate || byName;
  });
}
