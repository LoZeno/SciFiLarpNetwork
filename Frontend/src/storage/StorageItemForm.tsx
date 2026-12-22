import { useState } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import { ContentEditor } from '../content/ContentEditor';
import type { RequestPreview } from '../content/useContentPreview';
import { LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { HudField } from '../hud/HudField';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import {
  changedOnAnotherDeviceCode,
  emptyFileDraft,
  storageMediaAddress,
  type StorageFileDraft,
} from './storage';
import type { ExistingStorageItem, StorageTarget } from './storageCommands';
import type { StorageDestination } from './storageTree';
import { DestinationField } from './DestinationField';
import { useItemSave, type SaveResult } from './useItemSave';

/**
 * Where a folder's name, or a file's title and text, is typed, new or edited. A new one also chooses its folder. After
 * a change on another device only the **Reload** button, which the player presses after copying the text, replaces
 * the typed text.
 */
export function StorageItemForm({
  target,
  initialDraft = emptyFileDraft,
  destinations,
  requests,
  requestPreview,
  mediaContent = null,
  isLostAccess,
  onSaved,
  onCancel,
  onReload,
}: {
  readonly target: StorageTarget;
  /** The text to start from; a folder uses only its title, as the name. */
  readonly initialDraft?: StorageFileDraft;
  readonly destinations: readonly StorageDestination[];
  readonly requests: ClientRequests;
  readonly requestPreview: RequestPreview;
  /** Where the preview loads pictures and videos, with `{mediaId}` to fill in. */
  readonly mediaContent?: string | null;
  readonly isLostAccess: (code: string) => boolean;
  /** Also receives the folder a new item was saved into; `null` for the top of the Storage. */
  readonly onSaved: (saved: SaveResult, parentFolderId: string | null) => void;
  /** Receives whether a save was tried: when its answer was lost, it may have changed the item. */
  readonly onCancel: (hasTriedToSave: boolean) => void;
  /** Receives the item to read again, which a new one has become when its lost add turned out to be saved. */
  readonly onReload: (item: ExistingStorageItem) => void;
}) {
  const { t } = useLocale();
  const isFile = target.item === 'file';
  const [draft, setDraft] = useState(initialDraft);
  const [parentFolderId, setParentFolderId] = useState(
    target.state === 'new' ? target.parentFolderId : null,
  );
  const { current, saving, disabled, failure, submit, cancel } = useItemSave({
    target,
    parentFolderId,
    values: isFile ? { title: draft.title, body: draft.body } : { name: draft.title },
    hasChanges: draft.title !== initialDraft.title || draft.body !== initialDraft.body,
    requests,
    isLostAccess,
    onSaved: (saved) => onSaved(saved, parentFolderId),
  });
  const title = t(
    isFile
      ? target.state === 'new'
        ? 'storage.addFile'
        : 'storage.editFile'
      : target.state === 'new'
        ? 'storage.addFolder'
        : 'storage.renameFolder',
  );

  return (
    <TitledPanel title={title} className="storage-panel">
      <form className="storage-form" noValidate onSubmit={(event) => void submit(event)}>
        {target.state === 'new' && current.state === 'new' && (
          <DestinationField
            destinations={destinations}
            value={parentFolderId}
            disabled={disabled}
            onChange={setParentFolderId}
          />
        )}
        <HudField label={t(isFile ? 'storage.fileTitle' : 'storage.folderName')}>
          <input
            type="text"
            autoComplete="off"
            value={draft.title}
            disabled={disabled}
            onChange={(event) => {
              const typed = event.currentTarget.value;
              setDraft((before) => ({ ...before, title: typed }));
            }}
          />
        </HudField>
        {isFile && (
          <ContentEditor
            label={t('storage.body')}
            text={draft.body}
            disabled={disabled}
            onChange={(body) => setDraft((before) => ({ ...before, body }))}
            requestPreview={requestPreview}
            mediaAddress={storageMediaAddress(mediaContent)}
          />
        )}
        {failure !== null && (
          <StatusMessage kind="error">
            <p>{t(errorMessageKey(failure))}</p>
            {failure === changedOnAnotherDeviceCode && current.state === 'existing' && (
              <HudButton onClick={() => onReload(current)}>{t('common.reload')}</HudButton>
            )}
          </StatusMessage>
        )}
        <div className="form-buttons">
          <HudButton variant="main" type="submit" disabled={disabled}>
            {t('common.save')}
          </HudButton>
          <HudButton disabled={disabled} onClick={() => onCancel(cancel())}>
            {t('common.cancel')}
          </HudButton>
          {saving && <LoadingSign />}
        </div>
      </form>
    </TitledPanel>
  );
}
