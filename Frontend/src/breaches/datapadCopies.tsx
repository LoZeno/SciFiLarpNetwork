import { useRef, useState } from 'react';
import { ClientRequests } from '../api/clientRequests';
import type { SirenAction } from '../api/siren';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { StatusMessage } from '../hud/StatusMessage';
import { SuccessNotice } from '../hud/SuccessNotice';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { useSessionState } from '../signedIn/sessionMemory';

const notFoundCode = 'errors.notFound';

type CopyResult =
  | { readonly id: number; readonly kind: 'copied'; readonly datapadName: string }
  | { readonly id: number; readonly kind: 'refused'; readonly code: string };

export interface DatapadCopies {
  readonly copying: boolean;
  readonly result: CopyResult | null;
  readonly copy: () => Promise<void>;
  readonly clear: () => void;
}

/** What a hacker copies, as the target of a challenge names it. */
export interface CopySource {
  readonly kind: string;
  readonly id: string;
  /** The attachment to copy instead of the message itself. */
  readonly attachmentId?: string;
}

/**
 * **Copy to datapad** of something open in a breach (SPEC-68). A copy whose answer was lost keeps its request id for the
 * session, so the same copy to the same datapad is never made twice.
 * @param datapadName The chosen datapad. Each datapad has its own copy, with its own request id.
 * @param onGone What is copied is no longer open to the hacker.
 */
export function useDatapadCopies(
  source: CopySource,
  action: SirenAction,
  datapadName: string | null,
  isLostAccess: (code: string) => boolean,
  onGone: () => void,
): DatapadCopies {
  const client = useDeviceApiClient();
  const { attachmentId } = source;
  const subject = attachmentId === undefined ? source.id : `${source.id} ${attachmentId}`;
  const [requests] = useSessionState(
    `breach.copies ${source.kind} ${subject} ${datapadName ?? ''}`,
    () =>
      new ClientRequests(
        (sent, values) => client.submitAction(sent, values, { mayGiveUp: true }),
        // The server settles no copies: one whose answer was lost may still have been made.
        () => Promise.resolve(null),
      ),
  );
  const [copying, setCopying] = useState(false);
  const [result, setResult] = useState<CopyResult | null>(null);
  const copies = useRef(0);

  async function copy() {
    setCopying(true);
    setResult(null);
    copies.current += 1;
    const id = copies.current;
    try {
      const { properties } = await requests.send({
        kind: 'copy',
        subject: `${subject} ${datapadName ?? ''}`,
        action,
        values: {
          source: source.kind,
          sourceId: source.id,
          ...(attachmentId === undefined ? {} : { attachmentId }),
        },
      });
      setResult({
        id,
        kind: 'copied',
        datapadName: typeof properties?.datapadName === 'string' ? properties.datapadName : '',
      });
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (code === notFoundCode) {
        onGone();
      } else if (!isLostAccess(code)) {
        setResult({ id, kind: 'refused', code });
      }
    } finally {
      setCopying(false);
    }
  }

  return { copying, result, copy, clear: () => setResult(null) };
}

/** Says where the last copy went, or why it was not made. */
export function DatapadCopyNotice({ copies }: { readonly copies: DatapadCopies }) {
  const { t } = useLocale();
  const { result } = copies;
  if (result === null) {
    return null;
  }
  return result.kind === 'copied' ? (
    <SuccessNotice key={result.id} onClose={copies.clear}>
      <p>{t('breach.copied').replace('{0}', () => result.datapadName)}</p>
    </SuccessNotice>
  ) : (
    <StatusMessage kind="error">
      <p>{t(errorMessageKey(result.code))}</p>
    </StatusMessage>
  );
}
