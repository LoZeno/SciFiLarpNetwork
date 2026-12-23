import { useState } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import type { SirenAction } from '../api/siren';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { hideMessage } from './mailboxCommands';

/** Asks before **Hide**, which takes the message out of this inbox's view for good. */
export function MessageHiding({
  action,
  requests,
  isLostAccess,
  onHidden,
  onCancel,
}: {
  readonly action: SirenAction;
  readonly requests: ClientRequests;
  readonly isLostAccess: (code: string) => boolean;
  readonly onHidden: () => void;
  readonly onCancel: () => void;
}) {
  const { t } = useLocale();
  const [hiding, setHiding] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);

  async function hide() {
    setHiding(true);
    setFailure(null);
    try {
      await hideMessage(requests, action);
      onHidden();
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (!isLostAccess(code)) {
        setFailure(code);
        setHiding(false);
      }
    }
  }

  return (
    <>
      {failure !== null && (
        <StatusMessage kind="error">
          <p>{t(errorMessageKey(failure))}</p>
        </StatusMessage>
      )}
      <StatusMessage kind="warning" role="alert">
        <p>{t('mailbox.hideConfirmation')}</p>
        <div className="form-buttons">
          <HudButton variant="main" disabled={hiding} onClick={() => void hide()}>
            {t('mailbox.hide')}
          </HudButton>
          <HudButton disabled={hiding} onClick={onCancel}>
            {t('common.cancel')}
          </HudButton>
        </div>
      </StatusMessage>
    </>
  );
}
