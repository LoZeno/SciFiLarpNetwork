import { useState } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { FrontLayer } from '../signedIn/FrontLayer';
import { changedOnAnotherDeviceCode, removalChangedOnAnotherDeviceCode } from '../storage/storage';
import { deleteItem, type DeletableItem } from './datapadDeletion';

/** Refusals that say the player looks at an old datapad, so asking again helps nobody: the only way on is to reload. */
const outdatedCodes: readonly string[] = [
  changedOnAnotherDeviceCode,
  'errors.datapadReadOnly',
  'errors.notFound',
];

/** The folder may have been filled since it was read, so the tree behind the question may be old. */
const folderNotEmptyCode = 'errors.datapadFolderNotEmpty';

/** Asks before it deletes a folder or file, because players cannot bring it back. */
export function DatapadItemDeletion({
  open,
  item,
  requests,
  isHandled,
  onDeleted,
  onReload,
  onCancel,
}: {
  readonly open: boolean;
  readonly item: DeletableItem;
  readonly requests: ClientRequests;
  /** Takes over an error that ends the opening or the session. */
  readonly isHandled: (code: string) => boolean;
  readonly onDeleted: () => void;
  readonly onReload: () => void;
  readonly onCancel: () => void;
}) {
  const { t } = useLocale();
  const [deleting, setDeleting] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);
  const question = t('datapadReader.deleteConfirmation').replace('{0}', () => item.name);

  async function remove() {
    setDeleting(true);
    setFailure(null);
    try {
      await deleteItem(requests, item);
      onDeleted();
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (!isHandled(code)) {
        setFailure(code);
        setDeleting(false);
      }
    }
  }

  function cancel() {
    if (deleting) {
      return;
    }
    if (failure === folderNotEmptyCode) {
      onReload();
      return;
    }
    setFailure(null);
    onCancel();
  }

  const isOutdated = failure !== null && outdatedCodes.includes(failure);

  return (
    <FrontLayer
      open={open}
      size="question"
      label={question}
      onDismiss={isOutdated ? onReload : cancel}
    >
      {isOutdated ? (
        <StatusMessage kind="error">
          <p>
            {t(
              failure === changedOnAnotherDeviceCode
                ? removalChangedOnAnotherDeviceCode
                : errorMessageKey(failure),
            )}
          </p>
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
              <HudButton variant="main" disabled={deleting} onClick={() => void remove()}>
                {t('datapadReader.delete')}
              </HudButton>
              <HudButton disabled={deleting} onClick={cancel}>
                {t('common.cancel')}
              </HudButton>
            </div>
          </StatusMessage>
        </>
      )}
    </FrontLayer>
  );
}
