import type { CSSProperties } from 'react';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import type { Storage, StorageFileSummary, StorageFolder } from './storage';
import { treeRows, type StorageSort } from './storageTree';

/**
 * The Storage as a tree that expands and collapses, folders first, sorted by name or by creation date. `removed` says
 * that the player has just removed something.
 */
export function StorageTreePanel({
  storage,
  sort,
  openFolderIds,
  removed,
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
        <StatusMessage kind="success">
          <p>{t('storage.removed')}</p>
        </StatusMessage>
      )}
      {rows.length === 0 ? (
        <p role="status">{t('storage.empty')}</p>
      ) : (
        <>
          <div className="storage-sort" role="group" aria-label={t('storage.sort')}>
            {(['name', 'date'] as const).map((choice) => (
              <HudButton
                key={choice}
                aria-pressed={sort === choice}
                variant={sort === choice ? 'main' : 'dark'}
                onClick={() => onSort(choice)}
              >
                {t(choice === 'name' ? 'storage.sortByName' : 'storage.sortByDate')}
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
                      onClick={() => onToggle(row.folder)}
                    >
                      <span aria-hidden="true">{row.isOpen ? '▾' : '▸'} </span>
                      <span className="storage-folder-name">{row.folder.name}</span>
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
                    onClick={() => onOpenFile(row.file)}
                  >
                    {row.file.title}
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
