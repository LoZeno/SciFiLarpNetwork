import { useState, type CSSProperties } from 'react';
import { useLoad } from '../api/useLoad';
import { treeRows, withFolderToggled } from '../content/contentTree';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { EncryptionMark } from '../encryption/EncryptionMark';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';
import { loadStorage } from '../storage/storage';
import { effectiveLevel } from '../storage/storageTree';
import type { DraftAttachment } from './messageDraft';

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
  readonly onPick: (file: DraftAttachment) => void;
  readonly onClose: () => void;
}) {
  const { t, locale } = useLocale();
  const client = useDeviceApiClient();
  const [attempt, setAttempt] = useState(0);
  const [openFolderIds, setOpenFolderIds] = useState<ReadonlySet<string>>(new Set());
  const load = useLoad(() => loadStorage(client, href), attempt);
  const folders = load.state === 'loaded' ? load.value.folders : [];
  const rows = load.state === 'loaded' ? treeRows(load.value, 'name', openFolderIds, locale) : [];

  return (
    <TitledPanel title={t('mailbox.chooseFile')} className="mailbox-panel">
      {load.state === 'loading' && <LoadingLine />}
      {load.state === 'failed' && (
        <LoadFailure code={load.code} onRetry={() => setAttempt((count) => count + 1)} />
      )}
      {load.state === 'loaded' && rows.length === 0 && <p role="status">{t('storage.empty')}</p>}
      {rows.length > 0 && (
        <ul className="tree-list" aria-label={t('storage.title')}>
          {rows.map((row) => (
            <li
              key={row.kind === 'folder' ? row.folder.folderId : row.file.fileId}
              className="tree-row"
              style={{ '--tree-depth': row.depth } as CSSProperties}
            >
              {row.kind === 'folder' ? (
                <button
                  type="button"
                  className="tree-item hud-cut hud-frame hud-inset"
                  aria-expanded={row.isOpen}
                  onClick={() =>
                    setOpenFolderIds((open) => withFolderToggled(open, row.folder.folderId))
                  }
                >
                  <span className="tree-item-name">
                    <span aria-hidden="true">{row.isOpen ? '▾' : '▸'} </span>
                    <span className="tree-folder-name">{row.folder.name}</span>
                  </span>
                  <EncryptionMark level={row.folder.encryptionLevel} />
                </button>
              ) : (
                <button
                  type="button"
                  className="tree-item hud-cut hud-frame hud-inset"
                  disabled={attachedFileIds.includes(row.file.fileId)}
                  onClick={() =>
                    onPick({
                      fileId: row.file.fileId,
                      title: row.file.title,
                      level: effectiveLevel(folders, row.file),
                    })
                  }
                >
                  <span className="tree-item-name">{row.file.title}</span>
                  <EncryptionMark level={row.file.encryptionLevel} />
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
