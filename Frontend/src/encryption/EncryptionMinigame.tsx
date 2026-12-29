import { useRef, useState } from 'react';
import { isRefusal, newRequestId } from '../api/clientRequests';
import { HackingKeypad } from '../hacking/HackingKeypad';
import { HackingTerminal } from '../hacking/HackingTerminal';
import { useKeystrokeCap } from '../hacking/useKeystrokeCap';
import { LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey, type MessageKey } from '../i18n/messages';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { encryptionKeys, shortestSeconds, type EncryptionPace } from './encryptionGame';

/** Where the level is on its way to the server, once every key is pressed. */
type Approval =
  | { readonly state: 'notSent' | 'sending' | 'unanswered' | 'accepted' }
  | { readonly state: 'refused'; readonly code: string };

/**
 * The show-only profile of the theatrical minigame (CROSSCUT-04): the helper presses as many keys as the level asks for,
 * whichever they are. The last one counts only after the level's shortest time, there is no deadline, and it cannot fail.
 * Then it sends the level, and **ENCRYPTED** shows only once the server has accepted it.
 */
export function EncryptionMinigame({
  pace,
  level,
  send,
  sendingText = 'encryption.sending',
  refusalText = errorMessageKey,
  isLostAccess,
  onFinished,
  onAnswered,
}: {
  readonly pace: EncryptionPace;
  /** The level the helper chose to give. */
  readonly level: number;
  /** Sends the level; with no answer it is called again with the same request id. */
  readonly send: (requestId: string) => Promise<void>;
  readonly sendingText?: MessageKey;
  /** The message for the code of a refusal. */
  readonly refusalText?: (code: string) => MessageKey;
  readonly isLostAccess: (code: string) => boolean;
  /** Every key was pressed. */
  readonly onFinished?: () => void;
  /** The server accepted or refused the level. */
  readonly onAnswered?: () => void;
}) {
  const { t } = useLocale();
  const [requestId] = useState(newRequestId);
  const { isTooFast, take } = useKeystrokeCap(pace.maxKeystrokesPerSecond);
  const [pressed, setPressed] = useState(0);
  const [approval, setApproval] = useState<Approval>({ state: 'notSent' });
  // Refs, since a fast typist's next key comes before the next render.
  const pressedNow = useRef(0);
  const firstKeyAt = useRef(0);
  const keys = encryptionKeys(pace, level);
  const isActive = pressed < keys;

  async function sendLevel() {
    setApproval({ state: 'sending' });
    try {
      await send(requestId);
      setApproval({ state: 'accepted' });
      onAnswered?.();
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (isLostAccess(code)) {
        return;
      }
      if (isRefusal(error)) {
        setApproval({ state: 'refused', code });
        onAnswered?.();
      } else {
        setApproval({ state: 'unanswered' });
      }
    }
  }

  function pressKey() {
    if (pressedNow.current >= keys) {
      return;
    }
    const isFirst = pressedNow.current === 0;
    const isLast = pressedNow.current === keys - 1;
    const shortestEnd = firstKeyAt.current + shortestSeconds(pace, level) * 1_000;
    if (!take(isLast && !isFirst ? shortestEnd : undefined)) {
      return;
    }
    if (isFirst) {
      firstKeyAt.current = performance.now();
    }
    pressedNow.current += 1;
    setPressed(pressedNow.current);
    if (isLast) {
      onFinished?.();
      void sendLevel();
    }
  }

  return (
    <section className="hacking-simulation" aria-label={t('encryption.minigame')}>
      <h3>{t('encryption.minigame')}</h3>
      <HackingTerminal
        isActive={isActive}
        isTooFast={isTooFast}
        prompt={t('encryption.minigameHelp')}
        typedCount={pressed}
        onCharacter={pressKey}
      />
      <div className="hacking-progress">
        <progress aria-label={t('encryption.progressLabel')} max={keys} value={pressed} />
      </div>
      {isActive && <HackingKeypad isActive onCharacter={pressKey} />}
      {approval.state === 'sending' && (
        <>
          <p role="status">{t(sendingText)}</p>
          <LoadingSign />
        </>
      )}
      {approval.state === 'unanswered' && (
        <StatusMessage kind="error">
          <p>{t('encryption.noAnswer')}</p>
          <HudButton variant="main" onClick={() => void sendLevel()}>
            {t('encryption.tryAgain')}
          </HudButton>
        </StatusMessage>
      )}
      {approval.state === 'refused' && (
        <StatusMessage kind="error">
          <p>{t(refusalText(approval.code))}</p>
        </StatusMessage>
      )}
      {approval.state === 'accepted' && <EncryptionComplete />}
    </section>
  );
}

export function EncryptionComplete() {
  const { t } = useLocale();
  return (
    <p className="hacking-outcome" role="status">
      {t('encryption.complete')}
    </p>
  );
}
