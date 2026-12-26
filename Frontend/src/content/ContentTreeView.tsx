import type { CSSProperties, ReactNode } from 'react';
import { EncryptionMark } from '../encryption/EncryptionMark';
import { HudButton } from '../hud/HudButton';
import { LockMark } from '../hud/LockMark';
import { formatDateTime, useLocale } from '../i18n/LocaleProvider';
import type { MessageKey } from '../i18n/messages';
import { treeRows, type TreeFile, type TreeFolder, type TreeSort } from './contentTree';

/** A locked folder or file shows its name and a lock, and does nothing. */
interface Lockable {
  readonly isLocked?: boolean;
  /** The item's own level, shown with a lock to its owner; left out where players are not told. */
  readonly encryptionLevel?: number;
}

/**
 * A tree of folders and files that expands and collapses, folders first, with a button for each way to sort it.
 * `renderFolderActions` puts something after a folder, such as a button that opens it for changes.
 */
export function ContentTreeView<
  TFolder extends TreeFolder & Lockable,
  TFile extends TreeFile & Lockable,
>({
  label,
  folders,
  files,
  sorts,
  sort,
  openFolderIds,
  onSort,
  onToggle,
  onOpenFile,
  renderFolderActions,
}: {
  readonly label: string;
  readonly folders: readonly TFolder[];
  readonly files: readonly TFile[];
  readonly sorts: readonly TreeSort[];
  readonly sort: TreeSort;
  readonly openFolderIds: ReadonlySet<string>;
  readonly onSort: (sort: TreeSort) => void;
  readonly onToggle: (folder: TFolder) => void;
  readonly onOpenFile: (file: TFile) => void;
  readonly renderFolderActions?: (folder: TFolder) => ReactNode;
}) {
  const { t, locale } = useLocale();
  const rows = treeRows({ folders, files }, sort, openFolderIds, locale);
  return (
    <>
      <div className="tree-sort" role="group" aria-label={t('storage.sort')}>
        {sorts.map((choice) => (
          <HudButton
            key={choice}
            aria-pressed={sort === choice}
            variant={sort === choice ? 'main' : 'dark'}
            onClick={() => onSort(choice)}
          >
            {t(sortLabels[choice])}
          </HudButton>
        ))}
      </div>
      <ul className="tree-list" aria-label={label}>
        {rows.map((row) => (
          <li
            key={row.kind === 'folder' ? row.folder.folderId : row.file.fileId}
            className="tree-row"
            style={{ '--tree-depth': row.depth } as CSSProperties}
          >
            {row.kind === 'folder' ? (
              <>
                <TreeItemRow
                  id={row.folder.folderId}
                  item={row.folder}
                  sort={sort}
                  isOpen={row.isOpen}
                  onClick={() => onToggle(row.folder)}
                >
                  <span id={nameId(row.folder.folderId)} className="tree-folder-name">
                    {row.folder.name}
                  </span>
                </TreeItemRow>
                {renderFolderActions?.(row.folder)}
              </>
            ) : (
              <TreeItemRow
                id={row.file.fileId}
                item={row.file}
                sort={sort}
                onClick={() => onOpenFile(row.file)}
              >
                <span id={nameId(row.file.fileId)}>{row.file.title}</span>
              </TreeItemRow>
            )}
          </li>
        ))}
      </ul>
    </>
  );
}

const sortLabels: Readonly<Record<TreeSort, MessageKey>> = {
  name: 'storage.sortByName',
  created: 'storage.sortByCreated',
  changed: 'storage.sortByChanged',
};

interface DatedItem extends Lockable {
  readonly createdAtUtc: string;
  readonly changedAtUtc?: string;
}

/** @param isOpen Whether a folder shows what it holds; left out for a file. */
function TreeItemRow({
  id,
  item,
  sort,
  isOpen,
  onClick,
  children,
}: {
  readonly id: string;
  readonly item: DatedItem;
  readonly sort: TreeSort;
  readonly isOpen?: boolean;
  readonly onClick: () => void;
  readonly children: ReactNode;
}) {
  const { t } = useLocale();
  if (item.isLocked === true) {
    return (
      <div className="tree-item tree-item-locked hud-cut hud-frame hud-inset">
        <span className="tree-item-name">{children}</span>
        <LockMark>{t('datapadReader.locked')}</LockMark>
        <ItemDate id={id} item={item} sort={sort} />
      </div>
    );
  }
  return (
    <button
      type="button"
      className="tree-item hud-cut hud-frame hud-inset"
      aria-expanded={isOpen}
      aria-labelledby={nameId(id)}
      aria-describedby={`${levelId(id)} ${dateId(id)}`}
      onClick={onClick}
    >
      <span className="tree-item-name">
        {isOpen !== undefined && <span aria-hidden="true">{isOpen ? '▾' : '▸'} </span>}
        {children}
      </span>
      <EncryptionMark id={levelId(id)} level={item.encryptionLevel ?? 0} />
      <ItemDate id={id} item={item} sort={sort} />
    </button>
  );
}

/** When the item was created while the tree is sorted by that, or when players are not told of changes. */
function ItemDate({
  id,
  item,
  sort,
}: {
  readonly id: string;
  readonly item: DatedItem;
  readonly sort: TreeSort;
}) {
  const { t, locale } = useLocale();
  const changedAtUtc = sort === 'created' ? undefined : item.changedAtUtc;
  const value = changedAtUtc ?? item.createdAtUtc;
  return (
    <span id={dateId(id)} className="tree-item-date">
      {t(changedAtUtc === undefined ? 'storage.createdAt' : 'storage.changedAt')}{' '}
      <time dateTime={value}>{formatDateTime(new Date(value), locale)}</time>
    </span>
  );
}

function nameId(itemId: string): string {
  return `tree-name-${itemId}`;
}

function levelId(itemId: string): string {
  return `tree-level-${itemId}`;
}

function dateId(itemId: string): string {
  return `tree-date-${itemId}`;
}
