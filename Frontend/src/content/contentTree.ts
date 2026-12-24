/** What a tree of folders and files needs to know about one of them, whoever keeps the tree. */
interface TreeItem {
  /** The folder it is in; `null` at the top. */
  readonly parentFolderId: string | null;
  readonly createdAtUtc: string;
  /** When it last changed; left out where players are not told. */
  readonly changedAtUtc?: string;
}

export interface TreeFolder extends TreeItem {
  readonly folderId: string;
  readonly name: string;
}

export interface TreeFile extends TreeItem {
  readonly fileId: string;
  readonly title: string;
}

/** How a tree is sorted; folders always come before files (MANAGER-08). */
export type TreeSort = 'name' | 'created' | 'changed';

export type TreeRow<TFolder extends TreeFolder, TFile extends TreeFile> =
  | {
      readonly kind: 'folder';
      readonly folder: TFolder;
      readonly depth: number;
      readonly isOpen: boolean;
    }
  | { readonly kind: 'file'; readonly file: TFile; readonly depth: number };

/** The rows of the tree as drawn: the contents of an open folder follow it, one level deeper. */
export function treeRows<TFolder extends TreeFolder, TFile extends TreeFile>(
  tree: { readonly folders: readonly TFolder[]; readonly files: readonly TFile[] },
  sort: TreeSort,
  openFolderIds: ReadonlySet<string>,
  locale: string,
): readonly TreeRow<TFolder, TFile>[] {
  const rows: TreeRow<TFolder, TFile>[] = [];
  const visit = (parentFolderId: string | null, depth: number) => {
    for (const folder of sortedFoldersIn(tree.folders, parentFolderId, sort, locale)) {
      const isOpen = openFolderIds.has(folder.folderId);
      rows.push({ kind: 'folder', folder, depth, isOpen });
      if (isOpen) {
        visit(folder.folderId, depth + 1);
      }
    }
    const files = tree.files.filter((file) => file.parentFolderId === parentFolderId);
    for (const file of sorted(files, sort, locale, ({ title }) => title)) {
      rows.push({ kind: 'file', file, depth });
    }
  };
  visit(null, 0);
  return rows;
}

export function sortedFoldersIn<TFolder extends TreeFolder>(
  folders: readonly TFolder[],
  parentFolderId: string | null,
  sort: TreeSort,
  locale: string,
): readonly TFolder[] {
  const inside = folders.filter((folder) => folder.parentFolderId === parentFolderId);
  return sorted(inside, sort, locale, ({ name }) => name);
}

/** The open folders after the player opened or closed `folderId`. */
export function withFolderToggled(
  openFolderIds: ReadonlySet<string>,
  folderId: string,
): ReadonlySet<string> {
  const next = new Set(openFolderIds);
  if (!next.delete(folderId)) {
    next.add(folderId);
  }
  return next;
}

/**
 * By name A to Z ignoring case in the player's language, by creation date, oldest first, or by last change, newest
 * first, so what the player just worked on comes first.
 */
function sorted<T extends TreeItem>(
  items: readonly T[],
  sort: TreeSort,
  locale: string,
  labelOf: (item: T) => string,
): T[] {
  return [...items].sort((one, other) => {
    const byName = labelOf(one).localeCompare(labelOf(other), locale, { sensitivity: 'base' });
    const byCreated = Date.parse(one.createdAtUtc) - Date.parse(other.createdAtUtc);
    const byChanged = Date.parse(lastChangeOf(other)) - Date.parse(lastChangeOf(one));
    switch (sort) {
      case 'name':
        return byName || byCreated;
      case 'created':
        return byCreated || byName;
      case 'changed':
        return byChanged || byName;
    }
  });
}

function lastChangeOf({ changedAtUtc, createdAtUtc }: TreeItem): string {
  return changedAtUtc ?? createdAtUtc;
}
