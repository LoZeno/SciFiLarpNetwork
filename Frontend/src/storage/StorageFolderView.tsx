import { useState } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import type { RequestPreview } from '../content/useContentPreview';
import { HudButton } from '../hud/HudButton';
import { TitledPanel } from '../hud/TitledPanel';
import { usePanelResize } from '../hud/usePanelResize';
import { useLocale } from '../i18n/LocaleProvider';
import type { StorageFolder } from './storage';
import { alreadyRemoved, existingItem } from './storageCommands';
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
  destinations,
  requests,
  requestPreview,
  isLostAccess,
  onChanged,
  onRemoved,
  onReload,
  onClose,
}: {
  readonly folder: StorageFolder;
  /** Where the folder can go: never into itself or a folder inside it. */
  readonly destinations: readonly StorageDestination[];
  readonly requests: ClientRequests;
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
          parentFolderId={folder.parentFolderId}
          destinations={destinations}
          requests={requests}
          isLostAccess={isLostAccess}
          onMoved={changed}
          onRemoved={onRemoved}
          onReload={reload}
          onCancel={() => show('details')}
        />
      )}
      {mode === 'details' && (
        <TitledPanel title={folder.name} className="storage-panel">
          <div className="form-buttons">
            <HudButton variant="main" onClick={() => show('rename')}>
              {t('storage.renameFolder')}
            </HudButton>
            <HudButton onClick={() => show('move')}>{t('storage.moveFolder')}</HudButton>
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
        </TitledPanel>
      )}
    </div>
  );
}
