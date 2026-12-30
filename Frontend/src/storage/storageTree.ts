import { sortedFoldersIn } from '../content/contentTree';
import type { LevelChange } from '../encryption/encryptionRequest';
import type { Storage, StorageFileSummary, StorageFolder } from './storage';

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

/** Where a folder or file is, and its own encryption level. */
export interface PlacedItem {
  readonly parentFolderId: string | null;
  readonly encryptionLevel: number;
}

/**
 * The highest level on the item's path: its own and every folder's above it.
 * @param topLevel The level of the Storage itself; left out for an attachment, which leaves the Storage behind.
 */
export function effectiveLevel(
  folders: readonly StorageFolder[],
  item: PlacedItem,
  topLevel = 0,
): number {
  const above = foldersAbove(folders, item.parentFolderId);
  return Math.max(
    topLevel,
    item.encryptionLevel,
    ...folders
      .filter(({ folderId }) => above.includes(folderId))
      .map(({ encryptionLevel }) => encryptionLevel),
  );
}

/**
 * What a move does to the level of the moved item. When it stays the same, nothing inside a moved folder is less
 * protected either, since everything there has at least the folder's own level.
 */
export function levelsOfMove(
  { folders, protectionLevel }: Pick<Storage, 'folders' | 'protectionLevel'>,
  item: PlacedItem,
  parentFolderId: string | null,
): LevelChange {
  return {
    levelBefore: effectiveLevel(folders, item, protectionLevel),
    levelAfter: effectiveLevel(folders, { ...item, parentFolderId }, protectionLevel),
  };
}

/**
 * The level of the encrypted folder a move leads into, when a file gains a level by it: then the encryption game has to be
 * played first (SPEC-73). `null` when the move needs none.
 */
export function levelToEnter(
  {
    folders,
    files,
    protectionLevel,
  }: Pick<Storage, 'folders' | 'protectionLevel'> & {
    readonly files: readonly Pick<
      StorageFileSummary,
      'fileId' | 'parentFolderId' | 'encryptionLevel'
    >[];
  },
  { item, itemId }: { readonly item: 'file' | 'folder'; readonly itemId: string },
  destinationFolderId: string | null,
): number | null {
  const level = effectiveLevel(
    folders,
    { parentFolderId: destinationFolderId, encryptionLevel: 0 },
    protectionLevel,
  );
  const gains = files.some(
    (file) =>
      (item === 'file'
        ? file.fileId === itemId
        : foldersAbove(folders, file.parentFolderId).includes(itemId)) &&
      effectiveLevel(folders, file, protectionLevel) < level,
  );
  return gains ? level : null;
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
