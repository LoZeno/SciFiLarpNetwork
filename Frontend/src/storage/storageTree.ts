import { sortedFoldersIn } from '../content/contentTree';
import type { StorageFolder } from './storage';

/** A folder a folder or file can go into; `null` is the top of the Storage. */
export interface StorageDestination {
  readonly folderId: string | null;
  readonly depth: number;
  readonly name: string;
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
    for (const folder of sortedFoldersIn(folders, parentFolderId, 'name', locale)) {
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
