import { useState } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { FrontLayer } from '../signedIn/FrontLayer';
import { changedOnAnotherDeviceCode, removalChangedOnAnotherDeviceCode } from './storage';
import { removeItem, type ExistingStorageItem } from './storageCommands';

/** Asks before it removes a folder or file. A removal refused as out of date has no typed text, so every way out reloads. */
export function StorageRemoval({
  open,
  target,
  requests,
  isLostAccess,
  onRemoved,
  onReload,
  onCancel,
}: {
  readonly open: boolean;
  readonly target: ExistingStorageItem;
  readonly requests: ClientRequests;
  readonly isLostAccess: (code: string) => boolean;
  readonly onRemoved: () => void;
  readonly onReload: () => void;
  readonly onCancel: () => void;
}) {
  const { t } = useLocale();
  const [current, setCurrent] = useState(target);
  const [removing, setRemoving] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);
  const isFile = target.item === 'file';
  const question = t(
    isFile ? 'storage.removeFileConfirmation' : 'storage.removeFolderConfirmation',
  );

  async function remove() {
    setRemoving(true);
    setFailure(null);
    try {
      await removeItem(requests, current, setCurrent);
      onRemoved();
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (!isLostAccess(code)) {
        setFailure(code);
        setRemoving(false);
      }
    }
  }

  function cancel() {
    if (!removing) {
      setFailure(null);
      onCancel();
    }
  }

  const isOutdated = failure === changedOnAnotherDeviceCode;

  return (
    <FrontLayer
      open={open}
      size="question"
      label={question}
      onDismiss={isOutdated ? onReload : cancel}
    >
      {isOutdated ? (
        <StatusMessage kind="error">
          <p>{t(removalChangedOnAnotherDeviceCode)}</p>
          <HudButton variant="main" onClick={onReload}>
            {t('common.reload')}
          </HudButton>
        </StatusMessage>
      ) : (
        <>
          {failure !== null && (
            <StatusMessage kind="error">
              <p>{t(errorMessageKey(failure))}</p>
            </StatusMessage>
          )}
          <StatusMessage kind="warning" role="alert">
            <p>{question}</p>
            <div className="form-buttons">
              <HudButton variant="main" disabled={removing} onClick={() => void remove()}>
                {t(isFile ? 'storage.removeFile' : 'storage.removeFolder')}
              </HudButton>
              <HudButton disabled={removing} onClick={cancel}>
                {t('common.cancel')}
              </HudButton>
            </div>
          </StatusMessage>
        </>
      )}
    </FrontLayer>
  );
}
