import type { ReactNode } from 'react';
import type { TreeSort } from '../content/contentTree';
import { ContentTreeView } from '../content/ContentTreeView';
import { HudButton } from '../hud/HudButton';
import { SuccessNotice } from '../hud/SuccessNotice';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import type { Storage, StorageFileSummary, StorageFolder } from './storage';

/**
 * The Storage as a tree that expands and collapses, folders first, sorted by name, by creation date (oldest first) or by
 * last change (newest first). `removed` says that the player has just removed something.
 */
export function StorageTreePanel({
  storage,
  protection,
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
  /** Says whether the Storage itself is protected. */
  readonly protection: ReactNode;
  readonly sort: TreeSort;
  readonly openFolderIds: ReadonlySet<string>;
  readonly removed: boolean;
  readonly onRemovedClosed: () => void;
  readonly onSort: (sort: TreeSort) => void;
  readonly onToggle: (folder: StorageFolder) => void;
  readonly onOpenFolder: (folder: StorageFolder) => void;
  readonly onOpenFile: (file: StorageFileSummary) => void;
  readonly onAddFolder: () => void;
  readonly onAddFile: () => void;
}) {
  const { t } = useLocale();
  return (
    <TitledPanel title={t('storage.title')} className="storage-panel list-panel">
      {protection}
      {removed && (
        <SuccessNotice onClose={onRemovedClosed}>
          <p>{t('storage.removed')}</p>
        </SuccessNotice>
      )}
      {storage.folders.length + storage.files.length === 0 ? (
        <p role="status">{t('storage.empty')}</p>
      ) : (
        <ContentTreeView
          label={t('storage.title')}
          folders={storage.folders}
          files={storage.files}
          sorts={['name', 'created', 'changed']}
          sort={sort}
          openFolderIds={openFolderIds}
          onSort={onSort}
          onToggle={onToggle}
          onOpenFile={onOpenFile}
          renderFolderActions={(folder) => (
            <HudButton
              aria-label={`${t('storage.folderActions')}: ${folder.name}`}
              onClick={() => onOpenFolder(folder)}
            >
              ⋯
            </HudButton>
          )}
        />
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
