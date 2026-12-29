import { useId, type CSSProperties, type ReactNode } from 'react';
import { EncryptionMark } from '../encryption/EncryptionMark';
import { HudButton } from '../hud/HudButton';
import { LockMark } from '../hud/LockMark';
import { formatDateTime, useLocale } from '../i18n/LocaleProvider';
import type { MessageKey } from '../i18n/messages';
import { treeRows, type TreeFile, type TreeFolder, type TreeSort } from './contentTree';

/** A locked folder or file shows its name and a lock, and does nothing unless the player can hack it. */
interface Lockable {
  readonly isLocked?: boolean;
  /** The item's own level, shown with a lock; left out where the player is not told. */
  readonly encryptionLevel?: number;
}

/** What pressing a file does, where that is not simply opening it. */
interface FileWords {
  /** Names the row for screen readers, with `{0}` for the file's title. */
  readonly label: MessageKey;
  readonly mark: MessageKey;
}

/**
 * A tree of folders and files that expands and collapses, folders first, with a button for each way to sort it.
 * `renderFolderActions` puts something after a folder, such as a button that opens it for changes. With `hacking` a
 * locked row is a button too.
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
  fileWords,
  hacking,
}: {
  readonly label: string;
  readonly folders: readonly TFolder[];
  readonly files: readonly TFile[];
  readonly sorts: readonly TreeSort[];
  readonly sort: TreeSort;
  readonly openFolderIds: ReadonlySet<string>;
  readonly onSort: (sort: TreeSort) => void;
  readonly onToggle: (folder: TFolder) => void;
  /** Left out when pressing a file does nothing. */
  readonly onOpenFile?: (file: TFile) => void;
  readonly renderFolderActions?: (folder: TFolder) => ReactNode;
  readonly fileWords?: FileWords;
  readonly hacking?: {
    readonly onFolder: (folder: TFolder) => void;
    readonly onFile: (file: TFile) => void;
  };
}) {
  const { t, locale } = useLocale();
  const treeId = useId();
  // A page can show the same item in two trees.
  const rowId = (itemId: string) => `${treeId}-${itemId}`;
  const rows = treeRows({ folders, files }, sort, openFolderIds, locale);
  const named = (key: MessageKey, name: string) => t(key).replace('{0}', () => name);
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
                  id={rowId(row.folder.folderId)}
                  item={row.folder}
                  sort={sort}
                  isOpen={row.isOpen}
                  onClick={() => onToggle(row.folder)}
                  {...(hacking === undefined
                    ? {}
                    : {
                        hackLabel: named('computer.hackItem', row.folder.name),
                        onHack: () => hacking.onFolder(row.folder),
                      })}
                >
                  <span id={nameId(rowId(row.folder.folderId))} className="tree-folder-name">
                    {row.folder.name}
                  </span>
                </TreeItemRow>
                {renderFolderActions?.(row.folder)}
              </>
            ) : (
              <TreeItemRow
                id={rowId(row.file.fileId)}
                item={row.file}
                sort={sort}
                {...(onOpenFile === undefined ? {} : { onClick: () => onOpenFile(row.file) })}
                {...(fileWords === undefined
                  ? {}
                  : { label: named(fileWords.label, row.file.title), mark: t(fileWords.mark) })}
                {...(hacking === undefined
                  ? {}
                  : {
                      hackLabel: named('computer.hackItem', row.file.title),
                      onHack: () => hacking.onFile(row.file),
                    })}
              >
                <span id={nameId(rowId(row.file.fileId))}>{row.file.title}</span>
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

/**
 * @param isOpen Whether a folder shows what it holds; left out for a file.
 * @param onClick Makes a row that is not locked a button.
 * @param label Names the row in place of the item's name, when pressing it does more than open it.
 * @param mark Says what pressing the row does.
 * @param onHack Makes a locked row a button, named by `hackLabel`.
 */
function TreeItemRow({
  id,
  item,
  sort,
  isOpen,
  onClick,
  label,
  mark,
  hackLabel,
  onHack,
  children,
}: {
  readonly id: string;
  readonly item: DatedItem;
  readonly sort: TreeSort;
  readonly isOpen?: boolean;
  readonly onClick?: () => void;
  readonly label?: string;
  readonly mark?: string;
  readonly hackLabel?: string;
  readonly onHack?: () => void;
  readonly children: ReactNode;
}) {
  const { t } = useLocale();
  const level = item.encryptionLevel ?? 0;
  if (item.isLocked === true) {
    const locked = (
      <>
        <span className="tree-item-name">{children}</span>
        {level === 0 ? (
          <LockMark id={levelId(id)}>{t('datapadReader.locked')}</LockMark>
        ) : (
          <EncryptionMark id={levelId(id)} level={level} />
        )}
        <ItemDate id={id} item={item} sort={sort} />
      </>
    );
    return onHack === undefined ? (
      <div className="tree-item tree-item-locked hud-cut hud-frame hud-inset">{locked}</div>
    ) : (
      <button
        type="button"
        className="tree-item hud-cut hud-frame hud-inset"
        aria-label={hackLabel}
        aria-describedby={`${levelId(id)} ${dateId(id)}`}
        onClick={onHack}
      >
        {locked}
      </button>
    );
  }
  if (onClick === undefined) {
    return (
      <div className="tree-item tree-item-locked hud-cut hud-frame hud-inset">
        <span className="tree-item-name">{children}</span>
        <EncryptionMark id={levelId(id)} level={level} />
        <ItemDate id={id} item={item} sort={sort} />
      </div>
    );
  }
  return (
    <button
      type="button"
      className="tree-item hud-cut hud-frame hud-inset"
      aria-expanded={isOpen}
      {...(label === undefined ? { 'aria-labelledby': nameId(id) } : { 'aria-label': label })}
      aria-describedby={`${levelId(id)} ${dateId(id)}`}
      onClick={onClick}
    >
      <span className="tree-item-name">
        {isOpen !== undefined && <span aria-hidden="true">{isOpen ? '▾' : '▸'} </span>}
        {children}
      </span>
      <EncryptionMark id={levelId(id)} level={level} />
      {mark !== undefined && <span className="tree-item-mark">{mark}</span>}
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

function nameId(rowId: string): string {
  return `tree-name-${rowId}`;
}

function levelId(rowId: string): string {
  return `tree-level-${rowId}`;
}

function dateId(rowId: string): string {
  return `tree-date-${rowId}`;
}
