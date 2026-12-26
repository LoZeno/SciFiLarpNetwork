import { useState, type ReactNode } from 'react';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { LoadFailure } from '../networks/PlayerShell';
import { QrCode } from '../scanning/QrCode';
import { EncryptionComplete, EncryptionMinigame } from './EncryptionMinigame';
import type { EncryptionRequest } from './encryptionRequest';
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
  /** The request the owner approves themselves, and whether they have found every key. */
  const [own, setOwn] = useState({ requestId: '', isFinished: false });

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
  const isOwn = own.requestId === request.encryptionRequestId;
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
        {isOwn && own.isFinished && <EncryptionComplete />}
        {children(request)}
      </>
    );
  }
  if (isOwn && request.own !== null) {
    return (
      <EncryptionMinigame
        key={request.encryptionRequestId}
        level={request.own.level}
        approve={request.own.approve}
        isLostAccess={isLostAccess}
        onFinished={() => setOwn((current) => ({ ...current, isFinished: true }))}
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
      {request.own !== null && (
        <div className="form-buttons">
          <HudButton
            variant="main"
            onClick={() => setOwn({ requestId: request.encryptionRequestId, isFinished: false })}
          >
            {t('encryption.approveMyself')}
          </HudButton>
        </div>
      )}
    </>
  );
}
