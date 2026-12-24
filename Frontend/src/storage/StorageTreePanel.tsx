import type { CSSProperties } from 'react';
import { HudButton } from '../hud/HudButton';
import { SuccessNotice } from '../hud/SuccessNotice';
import { TitledPanel } from '../hud/TitledPanel';
import { formatDateTime, useLocale } from '../i18n/LocaleProvider';
import type { Storage, StorageFileSummary, StorageFolder } from './storage';
import { treeRows, type StorageSort } from './storageTree';

/**
 * The Storage as a tree that expands and collapses, folders first, sorted by name, by creation date (oldest first) or by
 * last change (newest first). `removed` says that the player has just removed something.
 */
export function StorageTreePanel({
  storage,
  sort,
  openFolderIds,
  removed,
  onRemovedClosed,
  onSort,
  onToggle,
  onOpenFolder,
  onOpenFile,
  onAddFolder,
  onAddFile,
}: {
  readonly storage: Storage;
  readonly sort: StorageSort;
  readonly openFolderIds: ReadonlySet<string>;
  readonly removed: boolean;
  readonly onRemovedClosed: () => void;
  readonly onSort: (sort: StorageSort) => void;
  readonly onToggle: (folder: StorageFolder) => void;
  readonly onOpenFolder: (folder: StorageFolder) => void;
  readonly onOpenFile: (file: StorageFileSummary) => void;
  readonly onAddFolder: () => void;
  readonly onAddFile: () => void;
}) {
  const { t, locale } = useLocale();
  const rows = treeRows(storage, sort, openFolderIds, locale);
  return (
    <TitledPanel title={t('storage.title')} className="storage-panel list-panel">
      {removed && (
        <SuccessNotice onClose={onRemovedClosed}>
          <p>{t('storage.removed')}</p>
        </SuccessNotice>
      )}
      {rows.length === 0 ? (
        <p role="status">{t('storage.empty')}</p>
      ) : (
        <>
          <div className="storage-sort" role="group" aria-label={t('storage.sort')}>
            {(['name', 'created', 'changed'] as const).map((choice) => (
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
          <ul className="storage-tree" aria-label={t('storage.title')}>
            {rows.map((row) => (
              <li
                key={row.kind === 'folder' ? row.folder.folderId : row.file.fileId}
                className="storage-row"
                style={{ '--tree-depth': row.depth } as CSSProperties}
              >
                {row.kind === 'folder' ? (
                  <>
                    <button
                      type="button"
                      className="storage-item hud-cut hud-frame hud-inset"
                      aria-expanded={row.isOpen}
                      aria-labelledby={nameId(row.folder.folderId)}
                      aria-describedby={dateId(row.folder.folderId)}
                      onClick={() => onToggle(row.folder)}
                    >
                      <span className="storage-item-name">
                        <span aria-hidden="true">{row.isOpen ? '▾' : '▸'} </span>
                        <span id={nameId(row.folder.folderId)} className="storage-folder-name">
                          {row.folder.name}
                        </span>
                      </span>
                      <ItemDate id={row.folder.folderId} item={row.folder} sort={sort} />
                    </button>
                    <HudButton
                      aria-label={`${t('storage.folderActions')}: ${row.folder.name}`}
                      onClick={() => onOpenFolder(row.folder)}
                    >
                      ⋯
                    </HudButton>
                  </>
                ) : (
                  <button
                    type="button"
                    className="storage-item hud-cut hud-frame hud-inset"
                    aria-labelledby={nameId(row.file.fileId)}
                    aria-describedby={dateId(row.file.fileId)}
                    onClick={() => onOpenFile(row.file)}
                  >
                    <span id={nameId(row.file.fileId)} className="storage-item-name">
                      {row.file.title}
                    </span>
                    <ItemDate id={row.file.fileId} item={row.file} sort={sort} />
                  </button>
                )}
              </li>
            ))}
          </ul>
        </>
      )}
      <div className="list-panel-actions">
        <HudButton variant="main" onClick={onAddFile}>
          {t('storage.addFile')}
        </HudButton>
        <HudButton onClick={onAddFolder}>{t('storage.addFolder')}</HudButton>
      </div>
    </TitledPanel>
  );
}

const sortLabels: Readonly<Record<StorageSort, string>> = {
  name: 'storage.sortByName',
  created: 'storage.sortByCreated',
  changed: 'storage.sortByChanged',
};

/** When the folder or file was created while the tree is sorted by creation; otherwise when it last changed. */
function ItemDate({
  id,
  item,
  sort,
}: {
  readonly id: string;
  readonly item: { readonly createdAtUtc: string; readonly changedAtUtc: string };
  readonly sort: StorageSort;
}) {
  const { t, locale } = useLocale();
  const isCreated = sort === 'created';
  const value = isCreated ? item.createdAtUtc : item.changedAtUtc;
  return (
    <span id={dateId(id)} className="storage-item-date">
      {t(isCreated ? 'storage.createdAt' : 'storage.changedAt')}{' '}
      <time dateTime={value}>{formatDateTime(new Date(value), locale)}</time>
    </span>
  );
}

function nameId(itemId: string): string {
  return `storage-name-${itemId}`;
}

function dateId(itemId: string): string {
  return `storage-date-${itemId}`;
}
