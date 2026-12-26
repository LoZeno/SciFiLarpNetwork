import { useState } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import type { RequestPreview } from '../content/useContentPreview';
import { EncryptionMark } from '../encryption/EncryptionMark';
import { HudButton } from '../hud/HudButton';
import { SuccessNotice } from '../hud/SuccessNotice';
import { TitledPanel } from '../hud/TitledPanel';
import { usePanelResize } from '../hud/usePanelResize';
import { useLocale } from '../i18n/LocaleProvider';
import type { Storage, StorageFolder } from './storage';
import { alreadyRemoved, existingItem } from './storageCommands';
import { StorageEncryption } from './StorageEncryption';
import { StorageItemForm } from './StorageItemForm';
import { StorageMoveForm } from './StorageMoveForm';
import { StorageRemoval } from './StorageRemoval';
import type { StorageDestination } from './storageTree';

type Mode = 'details' | 'rename' | 'move';

/**
 * What can be done with a folder, in a panel in front of the tree. Its details come from the tree, read again by
 * `onReload`; a move or a removal starts again from each new version, so the player's own change never makes it stale.
 * The version a rename or move saved is used until the tree read after it lands.
 */
export function StorageFolderView({
  folder,
  folders,
  destinations,
  requests,
  readStorage,
  requestPreview,
  isLostAccess,
  onChanged,
  onRemoved,
  onReload,
  onClose,
}: {
  readonly folder: StorageFolder;
  readonly folders: readonly StorageFolder[];
  /** Where the folder can go: never into itself or a folder inside it. */
  readonly destinations: readonly StorageDestination[];
  readonly requests: ClientRequests;
  readonly readStorage: () => Promise<Storage>;
  readonly requestPreview: RequestPreview;
  readonly isLostAccess: (code: string) => boolean;
  readonly onChanged: () => void;
  readonly onRemoved: () => void;
  readonly onReload: () => void;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  const [mode, setMode] = useState<Mode>('details');
  const [confirming, setConfirming] = useState(false);
  const [encrypting, setEncrypting] = useState(false);
  const [savedLevel, setSavedLevel] = useState<number | null>(null);
  const [savedVersion, setSavedVersion] = useState(0);
  const { box, rememberHeight } = usePanelResize(mode !== 'details');
  const target = existingItem(
    'folder',
    folder.folderId,
    Math.max(folder.version, savedVersion),
    folder.actions,
  );

  function show(next: Mode) {
    rememberHeight();
    setConfirming(false);
    setEncrypting(false);
    setSavedLevel(null);
    setMode(next);
  }

  function reload() {
    show('details');
    onReload();
  }

  function changed(version: number) {
    setSavedVersion(version);
    show('details');
    onChanged();
  }

  return (
    <div ref={box} className="front-panel">
      {mode === 'rename' && (
        <StorageItemForm
          target={target}
          initialDraft={{ title: folder.name, body: '' }}
          destinations={destinations}
          requests={requests}
          requestPreview={requestPreview}
          isLostAccess={isLostAccess}
          onSaved={(saved) => (saved === alreadyRemoved ? onRemoved() : changed(saved.version))}
          onCancel={(hasTriedToSave) => (hasTriedToSave ? reload() : show('details'))}
          onReload={reload}
        />
      )}
      {mode === 'move' && (
        <StorageMoveForm
          key={target.version}
          target={target}
          name={folder.name}
          placed={folder}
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
      {mode === 'details' && (
        <TitledPanel title={folder.name} className="storage-panel">
          <EncryptionMark level={folder.encryptionLevel} />
          {savedLevel !== null && (
            <SuccessNotice key={savedVersion} onClose={() => setSavedLevel(null)}>
              <p>{t('encryption.saved').replace('{0}', String(savedLevel))}</p>
            </SuccessNotice>
          )}
          <div className="form-buttons">
            <HudButton variant="main" onClick={() => show('rename')}>
              {t('storage.renameFolder')}
            </HudButton>
            <HudButton onClick={() => show('move')}>{t('storage.moveFolder')}</HudButton>
            <HudButton onClick={() => setEncrypting(true)}>{t('encryption.encrypt')}</HudButton>
            <HudButton onClick={() => setConfirming(true)}>{t('storage.removeFolder')}</HudButton>
            <HudButton onClick={onClose}>{t('common.close')}</HudButton>
          </div>
          <StorageRemoval
            key={target.version}
            open={confirming}
            target={target}
            requests={requests}
            isLostAccess={isLostAccess}
            onRemoved={onRemoved}
            onReload={reload}
            onCancel={() => setConfirming(false)}
          />
          <StorageEncryption
            open={encrypting}
            target={target}
            name={folder.name}
            requests={requests}
            isLostAccess={isLostAccess}
            onEncrypted={(version, level) => {
              changed(version);
              setSavedLevel(level);
            }}
            onClose={(isOutdated) => (isOutdated ? reload() : setEncrypting(false))}
          />
        </TitledPanel>
      )}
    </div>
  );
}
