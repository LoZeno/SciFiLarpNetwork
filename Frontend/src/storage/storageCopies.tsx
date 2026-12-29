import { useRef, useState } from 'react';
import type { ClientRequests } from '../api/clientRequests';
import type { SirenAction } from '../api/siren';
import { StatusMessage } from '../hud/StatusMessage';
import { SuccessNotice } from '../hud/SuccessNotice';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey, type MessageKey } from '../i18n/messages';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import type { LessProtectedCopyWarning } from './lessProtectedCopy';

interface StorageCopyResult {
  readonly id: number;
  readonly kind: 'success' | 'error';
  readonly text: MessageKey;
}

export interface StorageCopies {
  readonly saving: boolean;
  readonly result: StorageCopyResult | null;
  /** @param subject What is copied; the same one again after a lost answer makes no second copy. */
  readonly save: (action: SirenAction, subject?: string) => Promise<void>;
  /**
   * Whether a copy must be asked about before it is saved, `ask`, or may be saved at once. Nothing is saved after
   * `failed`: the server could not say it, and the player is told so.
   */
  readonly check: (warning: LessProtectedCopyWarning) => Promise<'ask' | 'save' | 'failed'>;
  readonly clear: () => void;
}

/**
 * **Save to Storage** of a message, an attachment or a datapad file, with what came of the last one.
 * @param requests Closed through the Storage's own close action when an answer is lost.
 * @param isHandled Takes over an error that ends what is shown, such as a session that is over.
 */
export function useStorageCopies(
  requests: ClientRequests,
  isHandled: (code: string) => boolean,
): StorageCopies {
  const [saving, setSaving] = useState(false);
  const [result, setResult] = useState<StorageCopyResult | null>(null);
  const saves = useRef(0);

  function begin(): number {
    setSaving(true);
    setResult(null);
    saves.current += 1;
    return saves.current;
  }

  function fail(id: number, error: unknown) {
    const code = errorCodeOf(error);
    if (!isHandled(code)) {
      setResult({ id, kind: 'error', text: errorMessageKey(code) });
      setSaving(false);
    }
  }

  async function check(warning: LessProtectedCopyWarning) {
    if (!warning.isOutOfDate()) {
      return warning.copy === null ? 'save' : 'ask';
    }
    const id = begin();
    try {
      const copy = await warning.latest();
      setSaving(false);
      return copy === null ? 'save' : 'ask';
    } catch (error: unknown) {
      fail(id, error);
      return 'failed';
    }
  }

  async function save(action: SirenAction, subject = action.href) {
    const command = { kind: 'copy', subject, action, values: {} };
    const id = begin();
    try {
      await requests.settle(command);
      await requests.send(command);
      setResult({ id, kind: 'success', text: 'storage.savedToStorage' });
      setSaving(false);
    } catch (error: unknown) {
      fail(id, error);
    }
  }

  return { saving, result, save, check, clear: () => setResult(null) };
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
