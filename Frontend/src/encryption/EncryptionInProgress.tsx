import { useEffect, useRef, useState } from 'react';
import { ApiError } from '../api/client';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { durationText } from '../i18n/durationText';
import { useLocale } from '../i18n/LocaleProvider';
import { FrontLayer } from '../signedIn/FrontLayer';
import { readEncryptionRequest, type EncryptionRequest } from './encryptionRequest';
import { encryptionCheckIntervalMs } from './useEncryptionRequest';

const secondsPerMinute = 60;

/**
 * Shows in place of **Encrypt** that a helper is at work while the owner's pop-over is closed (SPEC-73). It keeps checking,
 * since the owner has to confirm in time once the helper is done. **Cancel** asks first, as it loses the helper's work.
 */
export function EncryptionInProgress({
  href,
  name,
  isPaused,
  onContinue,
  onCancel,
  onOver,
}: {
  readonly href: string;
  /** Tells the buttons of one item from another's. */
  readonly name: string;
  /** The pop-over is open, which does the checks itself. */
  readonly isPaused: boolean;
  readonly onContinue: () => void;
  readonly onCancel: () => void;
  /** The request ran out, was used or was cancelled. */
  readonly onOver: (hasRunOut: boolean) => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [request, setRequest] = useState<EncryptionRequest | null>(null);
  const [asksToStop, setAsksToStop] = useState(false);
  const latestOnOver = useRef(onOver);
  latestOnOver.current = onOver;

  useEffect(() => {
    if (isPaused) {
      return undefined;
    }
    let active = true;
    let timer: ReturnType<typeof setTimeout>;
    const check = async () => {
      const found = await readRequest();
      if (!active) {
        return;
      }
      if (found === 'gone' || found?.state === 'over') {
        latestOnOver.current(found !== 'gone' && found.hasRunOut);
        return;
      }
      if (found !== null) {
        setRequest(found);
      }
      timer = setTimeout(() => void check(), encryptionCheckIntervalMs);
    };
    /** @returns `null` when there is no answer, so the next check decides. */
    const readRequest = async () => {
      try {
        return await readEncryptionRequest(client, href);
      } catch (error: unknown) {
        return error instanceof ApiError && error.status === 404 ? 'gone' : null;
      }
    };
    void check();
    return () => {
      active = false;
      clearTimeout(timer);
    };
  }, [client, href, isPaused]);

  return (
    <div className="encryption-in-progress">
      <p role="status">
        {request?.state === 'approved'
          ? timeToConfirm(t, request.secondsLeft)
          : t('encryption.inProgress')}
      </p>
      <div className="form-buttons">
        <HudButton
          variant="main"
          aria-label={`${t('encryption.continue')}: ${name}`}
          onClick={onContinue}
        >
          {t('encryption.continue')}
        </HudButton>
        <HudButton
          aria-label={`${t('encryption.cancel')}: ${name}`}
          onClick={() => setAsksToStop(true)}
        >
          {t('encryption.cancel')}
        </HudButton>
      </div>
      <FrontLayer
        open={asksToStop}
        size="question"
        label={t('encryption.stop')}
        onDismiss={() => setAsksToStop(false)}
      >
        <StatusMessage kind="warning" role="alert">
          <p>{t('encryption.stopQuestion')}</p>
          <div className="form-buttons">
            <HudButton variant="main" onClick={onCancel}>
              {t('encryption.stop')}
            </HudButton>
            <HudButton onClick={() => setAsksToStop(false)}>{t('encryption.keep')}</HudButton>
          </div>
        </StatusMessage>
      </FrontLayer>
    </div>
  );
}

/** In whole minutes, so that a screen reader is not told a new time at every check. */
function timeToConfirm(t: (key: string) => string, secondsLeft: number): string {
  return secondsLeft < secondsPerMinute
    ? t('encryption.confirmNow')
    : t('encryption.readyToConfirm').replace(
        '{0}',
        durationText(t, secondsLeft - (secondsLeft % secondsPerMinute)),
      );
}
