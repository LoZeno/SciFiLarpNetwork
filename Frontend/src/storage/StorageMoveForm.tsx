import { useState, type FormEvent } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import { LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { changedOnAnotherDeviceCode, removalChangedOnAnotherDeviceCode } from './storage';
import { alreadyRemoved, moveItem, type ExistingStorageItem } from './storageCommands';
import type { StorageDestination } from './storageTree';
import { DestinationField } from './DestinationField';

/**
 * Moves a folder or file into another folder. A move has no typed text, so one refused as out of date only says so and
 * offers **Reload**.
 */
export function StorageMoveForm({
  target,
  name,
  parentFolderId,
  destinations,
  requests,
  isLostAccess,
  onMoved,
  onRemoved,
  onReload,
  onCancel,
}: {
  readonly target: ExistingStorageItem;
  readonly name: string;
  readonly parentFolderId: string | null;
  readonly destinations: readonly StorageDestination[];
  readonly requests: ClientRequests;
  readonly isLostAccess: (code: string) => boolean;
  /** Receives the item's version after the move. */
  readonly onMoved: (version: number) => void;
  readonly onRemoved: () => void;
  readonly onReload: () => void;
  readonly onCancel: () => void;
}) {
  const { t } = useLocale();
  const [current, setCurrent] = useState(target);
  const [destination, setDestination] = useState(parentFolderId);
  const [moving, setMoving] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (moving) {
      return;
    }
    setMoving(true);
    setFailure(null);
    try {
      const moved = await moveItem(requests, current, destination, setCurrent);
      if (moved === alreadyRemoved) {
        onRemoved();
      } else {
        onMoved(moved);
      }
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (!isLostAccess(code)) {
        setFailure(code);
        setMoving(false);
      }
    }
  }

  return (
    <TitledPanel
      title={`${t(target.item === 'file' ? 'storage.moveFile' : 'storage.moveFolder')}: ${name}`}
      className="storage-panel"
    >
      {failure === changedOnAnotherDeviceCode ? (
        <StatusMessage kind="error">
          <p>{t(removalChangedOnAnotherDeviceCode)}</p>
          <HudButton variant="main" onClick={onReload}>
            {t('common.reload')}
          </HudButton>
        </StatusMessage>
      ) : (
        <form className="storage-form" noValidate onSubmit={(event) => void submit(event)}>
          <DestinationField
            destinations={destinations}
            value={destination}
            disabled={moving}
            onChange={setDestination}
          />
          {failure !== null && (
            <StatusMessage kind="error">
              <p>{t(errorMessageKey(failure))}</p>
            </StatusMessage>
          )}
          <div className="form-buttons">
            <HudButton variant="main" type="submit" disabled={moving}>
              {t('storage.move')}
            </HudButton>
            <HudButton disabled={moving} onClick={onCancel}>
              {t('common.cancel')}
            </HudButton>
            {moving && <LoadingSign />}
          </div>
        </form>
      )}
    </TitledPanel>
  );
}
