import { useState, type ReactNode } from 'react';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { LoadFailure } from '../networks/PlayerShell';
import { QrCode } from '../scanning/QrCode';
import { EncryptionComplete } from './EncryptionMinigame';
import type { EncryptionRequest, OpenedEncryptionRequest } from './encryptionRequest';
import { OwnApproval, OwnApprovalButton } from './OwnApproval';
import type { EncryptionRequesting } from './useEncryptionRequest';

/**
 * An owner's encryption request in its pop-over: the code for a helper, or **Approve it myself**, until it is approved,
 * and then `children`, which ask the owner to confirm (WEBFORM-08, WEBFORM-33).
 */
export function EncryptionProgress({
  requesting: { request, failure, start, refresh },
  isLostAccess,
  children,
}: {
  readonly requesting: EncryptionRequesting;
  readonly isLostAccess: (code: string) => boolean;
  readonly children: (approved: EncryptionRequest) => ReactNode;
}) {
  const { t } = useLocale();
  /** The request the owner approves themselves. */
  const [own, setOwn] = useState<OpenedEncryptionRequest | null>(null);
  /** The request whose keys the owner has pressed. */
  const [finishedId, setFinishedId] = useState<string | null>(null);

  if (failure !== null) {
    return failure.isRefused ? (
      <StatusMessage kind="error">
        <p>{t(errorMessageKey(failure.code))}</p>
      </StatusMessage>
    ) : (
      <LoadFailure code={failure.code} onRetry={start} />
    );
  }
  if (request === null) {
    return <LoadingLine />;
  }
  if (request.state === 'over') {
    return (
      <StatusMessage kind="warning" role="alert">
        <p>{t('encryption.codeExpired')}</p>
        <HudButton variant="main" onClick={start}>
          {t('encryption.newCode')}
        </HudButton>
      </StatusMessage>
    );
  }
  if (request.state === 'approved') {
    return (
      <>
        {finishedId === request.encryptionRequestId && <EncryptionComplete />}
        {children(request)}
      </>
    );
  }
  if (own?.encryptionRequestId === request.encryptionRequestId) {
    return (
      <OwnApproval
        key={own.encryptionRequestId}
        request={own}
        isLostAccess={isLostAccess}
        onFinished={() => setFinishedId(own.encryptionRequestId)}
        onAnswered={refresh}
      />
    );
  }
  return (
    <>
      <p>{t('encryption.askHelper')}</p>
      <div className="encryption-code">
        <QrCode text={request.code} label={t('encryption.requestCodeQr')} />
        <p>
          {t('encryption.requestCode')}
          <strong>{request.code}</strong>
        </p>
      </div>
      <p role="status">{t('encryption.waiting')}</p>
      {request.openOwn !== null && (
        <OwnApprovalButton
          code={request.code}
          open={request.openOwn}
          isLostAccess={isLostAccess}
          onOpened={(opened) => {
            setOwn(opened);
            // The answer says that the game is under way, so that closing keeps it.
            refresh();
          }}
        />
      )}
    </>
  );
}
