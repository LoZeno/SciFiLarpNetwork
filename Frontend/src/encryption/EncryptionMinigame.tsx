import { useRef, useState } from 'react';
import { isRefusal, newRequestId } from '../api/clientRequests';
import type { SirenAction } from '../api/siren';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { HackingKeypad } from '../hacking/HackingKeypad';
import { HackingTerminal } from '../hacking/HackingTerminal';
import { chooseHiddenKey } from '../hacking/hiddenKeys';
import { LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { approveEncryption } from './encryptionRequest';

/** Where the approval is, once every key is found. */
type Approval =
  | { readonly state: 'notSent' | 'sending' | 'unanswered' | 'accepted' }
  | { readonly state: 'refused'; readonly code: string };

/**
 * The show-only profile of the theatrical minigame (CROSSCUT-02): the helper types until they have hit as many hidden
 * keys as the level. This client picks the keys, there is no timer, and it cannot fail. Then it sends the approval, and
 * **ENCRYPTED** shows only once the server has accepted it. An approval with no answer is sent again as the same one.
 */
export function EncryptionMinigame({
  level,
  approve,
  isLostAccess,
  onFinished,
  onAnswered,
}: {
  readonly level: number;
  readonly approve: SirenAction;
  readonly isLostAccess: (code: string) => boolean;
  /** Every key was found. */
  readonly onFinished?: () => void;
  /** The server accepted or refused the approval. */
  readonly onAnswered?: () => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [requestId] = useState(newRequestId);
  const [typedCount, setTypedCount] = useState(0);
  const [found, setFound] = useState(0);
  const [approval, setApproval] = useState<Approval>({ state: 'notSent' });
  // Refs, since a fast typist's next key comes before the next render.
  const hiddenKey = useRef<string | null>(null);
  hiddenKey.current ??= chooseHiddenKey();
  const foundNow = useRef(0);
  const isActive = found < level;

  async function send() {
    setApproval({ state: 'sending' });
    try {
      await approveEncryption(client, approve, requestId);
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

  function type(character: string) {
    if (foundNow.current >= level) {
      return;
    }
    setTypedCount((count) => count + 1);
    if (character !== hiddenKey.current) {
      return;
    }
    hiddenKey.current = chooseHiddenKey([character]);
    foundNow.current += 1;
    setFound(foundNow.current);
    if (foundNow.current === level) {
      onFinished?.();
      void send();
    }
  }

  return (
    <section className="hacking-simulation" aria-label={t('encryption.minigame')}>
      <h3>{t('encryption.minigame')}</h3>
      <HackingTerminal
        isActive={isActive}
        prompt={t('encryption.minigameHelp')}
        typedCount={typedCount}
        onCharacter={type}
      />
      <div className="hacking-progress">
        <progress aria-label={t('encryption.progressLabel')} max={level} value={found} />
      </div>
      {isActive && <HackingKeypad isActive onCharacter={type} />}
      {approval.state === 'sending' && (
        <>
          <p role="status">{t('encryption.sending')}</p>
          <LoadingSign />
        </>
      )}
      {approval.state === 'unanswered' && (
        <StatusMessage kind="error">
          <p>{t('encryption.noAnswer')}</p>
          <HudButton variant="main" onClick={() => void send()}>
            {t('encryption.tryAgain')}
          </HudButton>
        </StatusMessage>
      )}
      {approval.state === 'refused' && (
        <StatusMessage kind="error">
          <p>{t(errorMessageKey(approval.code))}</p>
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
