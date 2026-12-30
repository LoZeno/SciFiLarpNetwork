import { useRef, useState } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import type { SirenAction } from '../api/siren';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { StatusMessage } from '../hud/StatusMessage';
import { SuccessNotice } from '../hud/SuccessNotice';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey, type MessageKey } from '../i18n/messages';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { readLessProtectedCopy, type LessProtectedCopy } from './lessProtectedCopy';

const copyLessProtectedCode = 'errors.copyLessProtected';

interface StorageCopyResult {
  readonly id: number;
  readonly kind: 'success' | 'error';
  readonly text: MessageKey;
}

export interface StorageCopies {
  readonly saving: boolean;
  readonly result: StorageCopyResult | null;
  /** The copy that waits for the player, since the server refused it as less protected than what it is made of. */
  readonly question: LessProtectedCopy | null;
  /** @param subject What is copied; the same one again after a lost answer makes no second copy. */
  readonly save: (action: SirenAction, subject?: string) => Promise<void>;
  /** Saves the copy that waits for the player. */
  readonly saveAnyway: () => void;
  readonly cancel: () => void;
  readonly clear: () => void;
}

interface AskedCopy {
  readonly action: SirenAction;
  readonly subject: string;
}

interface WaitingCopy extends AskedCopy {
  readonly question: LessProtectedCopy;
}

/**
 * **Save to Storage** of a message, an attachment or a datapad file, with what came of the last one. The server refuses
 * a copy less protected than its source until the player agrees to it, so no level known here can be out of date.
 * @param source The open message or file, read again for the levels to ask about.
 * @param requests Closed through the Storage's own close action when an answer is lost.
 * @param isHandled Takes over an error that ends what is shown, such as a session that is over.
 */
export function useStorageCopies(
  source: string,
  requests: ClientRequests,
  isHandled: (code: string) => boolean,
): StorageCopies {
  const client = useDeviceApiClient();
  const [saving, setSaving] = useState(false);
  const [result, setResult] = useState<StorageCopyResult | null>(null);
  const [waiting, setWaiting] = useState<WaitingCopy | null>(null);
  const saves = useRef(0);

  function fail(id: number, error: unknown) {
    const code = errorCodeOf(error);
    if (!isHandled(code)) {
      setResult({ id, kind: 'error', text: errorMessageKey(code) });
      setSaving(false);
    }
  }

  async function ask(id: number, asked: AskedCopy) {
    try {
      const question = readLessProtectedCopy(await client.getResource(source));
      if (question === null) {
        // A level changed again since the refusal, so there is nothing left to ask.
        setResult({ id, kind: 'error', text: 'errors.encryptionLevelsChanged' });
      } else {
        setWaiting({ ...asked, question });
      }
      setSaving(false);
    } catch (error: unknown) {
      fail(id, error);
    }
  }

  async function send(asked: AskedCopy, acceptsLessProtectedCopy: boolean) {
    const { action, subject } = asked;
    const command = { kind: 'copy', subject, action, values: { acceptsLessProtectedCopy } };
    setSaving(true);
    setResult(null);
    saves.current += 1;
    const id = saves.current;
    try {
      const settled = await requests.settle(command);
      // A copy the player agreed to, whose answer was lost, may turn out to be saved already.
      if (settled?.command.subject !== subject) {
        await requests.send(command);
      }
      setResult({ id, kind: 'success', text: 'storage.savedToStorage' });
      setSaving(false);
    } catch (error: unknown) {
      if (errorCodeOf(error) === copyLessProtectedCode) {
        await ask(id, asked);
      } else {
        fail(id, error);
      }
    }
  }

  return {
    saving,
    result,
    question: waiting?.question ?? null,
    save: (action, subject = action.href) => send({ action, subject }, false),
    saveAnyway: () => {
      if (waiting !== null) {
        setWaiting(null);
        void send(waiting, true);
      }
    },
    cancel: () => setWaiting(null),
    clear: () => setResult(null),
  };
}

/** Says whether the last copy was saved. */
export function StorageCopyNotice({ copies }: { readonly copies: StorageCopies }) {
  const { t } = useLocale();
  if (copies.result === null) {
    return null;
  }
  return copies.result.kind === 'success' ? (
    <SuccessNotice key={copies.result.id} onClose={copies.clear}>
      <p>{t(copies.result.text)}</p>
    </SuccessNotice>
  ) : (
    <StatusMessage kind="error">
      <p>{t(copies.result.text)}</p>
    </StatusMessage>
  );
}
