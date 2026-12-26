import { useEffect, useRef, useState } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import { useLoad } from '../api/useLoad';
import { ContentDisplay } from '../content/ContentDisplay';
import type { RequestPreview } from '../content/useContentPreview';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { EncryptionMark } from '../encryption/EncryptionMark';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { SuccessNotice } from '../hud/SuccessNotice';
import { TitledPanel } from '../hud/TitledPanel';
import { usePanelResize } from '../hud/usePanelResize';
import { useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';
import {
  loadStorageFile,
  storageMediaAddress,
  type Storage,
  type StorageFile,
  type StorageFolder,
} from './storage';
import { alreadyRemoved, existingItem } from './storageCommands';
import type { StorageDestination } from './storageTree';
import { StorageEncryption } from './StorageEncryption';
import { StorageItemForm } from './StorageItemForm';
import { StorageMoveForm } from './StorageMoveForm';
import { StorageRemoval } from './StorageRemoval';

type Mode = 'details' | 'edit' | 'move';

/** One file in a panel in front of the tree: its text, and its edit or move form while it is changed. */
export function StorageFileView({
  href,
  folders,
  destinations,
  requests,
  readStorage,
  requestPreview,
  isLostAccess,
  onChanged,
  onRemoved,
  onClose,
}: {
  readonly href: string;
  readonly folders: readonly StorageFolder[];
  readonly destinations: readonly StorageDestination[];
  readonly requests: ClientRequests;
  readonly readStorage: () => Promise<Storage>;
  readonly requestPreview: (fileId: string) => RequestPreview;
  readonly isLostAccess: (code: string) => boolean;
  readonly onChanged: () => void;
  readonly onRemoved: () => void;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [attempt, setAttempt] = useState(0);
  const [mode, setMode] = useState<Mode>('details');
  const [confirming, setConfirming] = useState(false);
  const [encrypting, setEncrypting] = useState(false);
  const [savedLevel, setSavedLevel] = useState<number | null>(null);
  const load = useLoad(() => loadStorageFile(client, href), attempt);
  const failedCode = load.state === 'failed' ? load.code : null;
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;
  const { box, rememberHeight } = usePanelResize(mode !== 'details');

  useEffect(() => {
    if (failedCode !== null) {
      isLostAccessRef.current(failedCode);
    }
  }, [failedCode]);

  function show(next: Mode) {
    rememberHeight();
    setConfirming(false);
    setEncrypting(false);
    setSavedLevel(null);
    setMode(next);
  }

  function reload() {
    show('details');
    setAttempt((count) => count + 1);
  }

  function changed() {
    onChanged();
    reload();
  }

  const file = load.state === 'loaded' ? load.value : null;
  return (
    <div ref={box} className="front-panel">
      {load.state === 'failed' && (
        <LoadFailure code={load.code} onRetry={reload}>
          <HudButton onClick={onClose}>{t('common.close')}</HudButton>
        </LoadFailure>
      )}
      {load.state === 'loading' && <LoadingLine />}
      {file !== null && mode === 'edit' && (
        <StorageItemForm
          target={targetOf(file)}
          initialDraft={file}
          destinations={destinations}
          requests={requests}
          requestPreview={requestPreview(file.fileId)}
          mediaContent={file.mediaContent}
          isLostAccess={isLostAccess}
          onSaved={(saved) => (saved === alreadyRemoved ? onRemoved() : changed())}
          onCancel={(hasTriedToSave) => (hasTriedToSave ? reload() : show('details'))}
          onReload={reload}
        />
      )}
      {file !== null && mode === 'move' && (
        <StorageMoveForm
          target={targetOf(file)}
          name={file.title}
          placed={file}
          folders={folders}
          destinations={destinations}
          requests={requests}
          readStorage={readStorage}
          isLostAccess={isLostAccess}
          onMoved={changed}
          onRemoved={onRemoved}
          onReload={reload}
          onCancel={() => show('details')}
        />
      )}
      {file !== null && mode === 'details' && (
        <TitledPanel title={file.title} className="storage-panel">
          <EncryptionMark level={file.encryptionLevel} />
          <section className="storage-file-body" aria-label={t('storage.body')}>
            <ContentDisplay
              blocks={file.bodyBlocks}
              mediaAddress={storageMediaAddress(file.mediaContent)}
            />
          </section>
          {savedLevel !== null && (
            <SuccessNotice key={file.version} onClose={() => setSavedLevel(null)}>
              <p>{t('encryption.saved').replace('{0}', String(savedLevel))}</p>
            </SuccessNotice>
          )}
          <div className="form-buttons">
            <HudButton variant="main" onClick={() => show('edit')}>
              {t('storage.editFile')}
            </HudButton>
            <HudButton onClick={() => show('move')}>{t('storage.moveFile')}</HudButton>
            <HudButton onClick={() => setEncrypting(true)}>{t('encryption.encrypt')}</HudButton>
            <HudButton onClick={() => setConfirming(true)}>{t('storage.removeFile')}</HudButton>
            <HudButton onClick={onClose}>{t('common.close')}</HudButton>
          </div>
          <StorageRemoval
            open={confirming}
            target={targetOf(file)}
            requests={requests}
            isLostAccess={isLostAccess}
            onRemoved={onRemoved}
            onReload={reload}
            onCancel={() => setConfirming(false)}
          />
          <StorageEncryption
            open={encrypting}
            target={targetOf(file)}
            name={file.title}
            requests={requests}
            isLostAccess={isLostAccess}
            onEncrypted={(_version, level) => {
              changed();
              setSavedLevel(level);
            }}
            onClose={(isOutdated) => (isOutdated ? changed() : setEncrypting(false))}
          />
        </TitledPanel>
      )}
    </div>
  );
}

function targetOf(file: StorageFile) {
  return existingItem('file', file.fileId, file.version, file.actions);
}
