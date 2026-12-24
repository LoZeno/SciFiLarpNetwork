import { useState, type CSSProperties } from 'react';
import { useLoad } from '../api/useLoad';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';
import { loadStorage, type StorageFileSummary } from '../storage/storage';
import { treeRows } from '../storage/storageTree';

/**
 * The player's Storage as it is now, as a tree, to attach a file from. Folders only open and close: they cannot be
 * attached (WEBFORM-33). A file already attached cannot be chosen again.
 */
export function AttachmentPicker({
  href,
  attachedFileIds,
  onPick,
  onClose,
}: {
  readonly href: string;
  readonly attachedFileIds: readonly string[];
  readonly onPick: (file: StorageFileSummary) => void;
  readonly onClose: () => void;
}) {
  const { t, locale } = useLocale();
  const client = useDeviceApiClient();
  const [attempt, setAttempt] = useState(0);
  const [openFolderIds, setOpenFolderIds] = useState<ReadonlySet<string>>(new Set());
  const load = useLoad(() => loadStorage(client, href), attempt);
  const rows = load.state === 'loaded' ? treeRows(load.value, 'name', openFolderIds, locale) : [];

  function toggle(folderId: string) {
    setOpenFolderIds((open) => {
      const next = new Set(open);
      if (!next.delete(folderId)) {
        next.add(folderId);
      }
      return next;
    });
  }

  return (
    <TitledPanel title={t('mailbox.chooseFile')} className="mailbox-panel">
      {load.state === 'loading' && <LoadingLine />}
      {load.state === 'failed' && (
        <LoadFailure code={load.code} onRetry={() => setAttempt((count) => count + 1)} />
      )}
      {load.state === 'loaded' && rows.length === 0 && <p role="status">{t('storage.empty')}</p>}
      {rows.length > 0 && (
        <ul className="storage-tree" aria-label={t('storage.title')}>
          {rows.map((row) => (
            <li
              key={row.kind === 'folder' ? row.folder.folderId : row.file.fileId}
              className="storage-row"
              style={{ '--tree-depth': row.depth } as CSSProperties}
            >
              {row.kind === 'folder' ? (
                <button
                  type="button"
                  className="storage-item hud-cut hud-frame hud-inset"
                  aria-expanded={row.isOpen}
                  onClick={() => toggle(row.folder.folderId)}
                >
                  <span className="storage-item-name">
                    <span aria-hidden="true">{row.isOpen ? '▾' : '▸'} </span>
                    <span className="storage-folder-name">{row.folder.name}</span>
                  </span>
                </button>
              ) : (
                <button
                  type="button"
                  className="storage-item hud-cut hud-frame hud-inset"
                  disabled={attachedFileIds.includes(row.file.fileId)}
                  onClick={() => onPick(row.file)}
                >
                  <span className="storage-item-name">{row.file.title}</span>
                </button>
              )}
            </li>
          ))}
        </ul>
      )}
      <div className="form-buttons">
        <HudButton onClick={onClose}>{t('common.cancel')}</HudButton>
      </div>
    </TitledPanel>
  );
}
