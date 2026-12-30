import { useEffect, useRef, useState } from 'react';
import { isRefusal } from '../api/clientRequests';
import { HackingKeypad } from '../hacking/HackingKeypad';
import { HackingTerminal } from '../hacking/HackingTerminal';
import { useKeystrokeCap } from '../hacking/useKeystrokeCap';
import { LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey, type MessageKey } from '../i18n/messages';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { encryptionKeys, type EncryptionGame } from './encryptionGame';
import { forgetProgress, readProgress, saveProgress } from './savedProgress';

/** After these the server still accepts the same game: later, or once the files added meanwhile are taken out. */
const passingRefusals: readonly string[] = [
  'errors.encryptionTooEarly',
  'errors.encryptionContentGrew',
  'errors.concurrentChange',
];

/** Where the level is on its way to the server, once every key is pressed. */
type Approval =
  | { readonly state: 'notSent' | 'sending' | 'unanswered' | 'accepted' }
  | { readonly state: 'refused'; readonly code: string };

/**
 * The show-only profile of the theatrical minigame (CROSSCUT-04): the helper presses as many keys as the level asks for,
 * whichever they are. The last one counts only after the level's shortest time, there is no deadline, and it cannot fail.
 * Then it sends the level, and **ENCRYPTED** shows only once the server has accepted it. A game closed before that goes on
 * from the same key on the same device (SPEC-73).
 */
export function EncryptionMinigame({
  game,
  canComeBack = true,
  send,
  sendingText = 'encryption.sending',
  refusalText = errorMessageKey,
  isLostAccess,
  onFinished,
  onAnswered,
}: {
  readonly game: EncryptionGame;
  /** Whether closing it keeps what is encrypted waiting for the player. */
  readonly canComeBack?: boolean;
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
  const [start] = useState(() => readProgress(game));
  const takeKey = useKeystrokeCap(game.maxKeystrokesPerSecond, start.pressed > 0);
  const [pressed, setPressed] = useState(start.pressed);
  const [typed, setTyped] = useState(start.pressed);
  const [approval, setApproval] = useState<Approval>({ state: 'notSent' });
  // Refs, since a fast typist's next key comes before the next render.
  const pressedNow = useRef(start.pressed);
  /** When this playing began, moved back by the time played before. */
  const startedAt = useRef<number | null>(null);
  const keys = encryptionKeys(game);
  const isActive = pressed < keys;

  async function sendLevel() {
    setApproval({ state: 'sending' });
    try {
      await send(start.requestId);
      forgetProgress(game);
      setApproval({ state: 'accepted' });
      onAnswered?.();
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (isLostAccess(code)) {
        return;
      }
      if (isRefusal(error)) {
        if (!passingRefusals.includes(code)) {
          forgetProgress(game);
        }
        setApproval({ state: 'refused', code });
        onAnswered?.();
      } else {
        setApproval({ state: 'unanswered' });
      }
    }
  }

  function finish() {
    onFinished?.();
    void sendLevel();
  }

  const finishAgain = useRef(finish);
  finishAgain.current = finish;
  const wasFinished = useRef(start.pressed >= keys);
  useEffect(() => {
    if (wasFinished.current) {
      wasFinished.current = false;
      finishAgain.current();
    }
  }, []);

  function pressKey() {
    if (pressedNow.current >= keys) {
      return;
    }
    setTyped((count) => count + 1);
    const now = performance.now();
    startedAt.current ??= now - start.playedMs;
    const playedMs = now - startedAt.current;
    const isLast = pressedNow.current === keys - 1;
    const isTooEarly = isLast && playedMs < game.choice.seconds * 1_000;
    if (isTooEarly || !takeKey()) {
      return;
    }
    pressedNow.current += 1;
    setPressed(pressedNow.current);
    saveProgress(game, { pressed: pressedNow.current, playedMs, requestId: start.requestId });
    if (isLast) {
      finish();
    }
  }

  return (
    <section className="hacking-simulation" aria-label={t('encryption.minigame')}>
      <h3>{t('encryption.minigame')}</h3>
      <HackingTerminal
        isActive={isActive}
        prompt={t('encryption.minigameHelp')}
        typedCount={typed}
        onCharacter={pressKey}
      />
      <div className="hacking-progress">
        <progress aria-label={t('encryption.progressLabel')} max={keys} value={pressed} />
      </div>
      {isActive && <HackingKeypad isActive onCharacter={pressKey} />}
      {isActive && canComeBack && <p>{t('encryption.progressKept')}</p>}
      {approval.state === 'sending' && (
        <>
          <p role="status">{t(sendingText)}</p>
          <LoadingSign />
        </>
      )}
      {(approval.state === 'unanswered' || approval.state === 'refused') && (
        <StatusMessage kind="error">
          <p>
            {t(approval.state === 'refused' ? refusalText(approval.code) : 'encryption.noAnswer')}
          </p>
          {(approval.state !== 'refused' || passingRefusals.includes(approval.code)) && (
            <HudButton variant="main" onClick={() => void sendLevel()}>
              {t('encryption.tryAgain')}
            </HudButton>
          )}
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
