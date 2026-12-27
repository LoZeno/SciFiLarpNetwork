import { useEffect, useRef, useState } from 'react';
import { useLoad } from '../api/useLoad';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { FrontLayer } from '../signedIn/FrontLayer';
import { useSignedInCharacter } from '../signedIn/signedInCharacter';
import { useLostAccess } from '../signedIn/useLostAccess';
import { useWaitedResult } from '../waiting/useWaitedResult';
import {
  loadIdentification,
  readIdentification,
  startIdentification,
  type CardKind,
  type IdentifiedCard,
} from './cardIdentification';
import { CardScanPanel } from './CardScanPanel';
import { IdentificationPanel } from './IdentificationPanel';

/** Scans one kind of card and shows what is on it, while the session offers it to the character. */
export function IdentifyCardPage<Card extends IdentifiedCard>({
  kind,
}: {
  readonly kind: CardKind<Card>;
}) {
  const { t } = useLocale();
  const { links, networkCode } = useSignedInCharacter();
  const linked = links.find(({ rel }) => rel.includes(kind.relation))?.href;
  const href = useRef(linked);
  href.current ??= linked;
  return href.current === undefined ? (
    <StatusMessage kind="error">
      <p>{t('errors.notFound')}</p>
    </StatusMessage>
  ) : (
    <IdentifyCard kind={kind} href={href.current} networkCode={networkCode} />
  );
}

/** The wait and the card open in front of the scan panel, which is ready for the next card behind them. */
function IdentifyCard<Card extends IdentifiedCard>({
  kind,
  href,
  networkCode,
}: {
  readonly kind: CardKind<Card>;
  readonly href: string;
  readonly networkCode: string;
}) {
  const { t } = useLocale();
  const isLostAccess = useLostAccess(networkCode);
  const client = useDeviceApiClient();
  const [attempt, setAttempt] = useState(0);
  const load = useLoad(() => loadIdentification(client, href, kind.actionName), attempt);
  const failedCode = load.state === 'failed' ? load.code : null;
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;

  useEffect(() => {
    if (failedCode !== null) {
      isLostAccessRef.current(failedCode);
    }
  }, [failedCode]);

  const { shown, start, show, askAgain, close } = useWaitedResult(
    client,
    (entity) => readIdentification(entity, kind),
    isLostAccess,
  );
  return (
    <>
      <CardScanPanel
        kind={kind}
        load={load}
        onRetry={() => setAttempt((count) => count + 1)}
        isLostAccess={isLostAccess}
        onStart={(identify, code, source) =>
          start(code, source, (request) => startIdentification(client, identify, request))
        }
        onStarted={show}
      />
      <FrontLayer open={shown !== null} label={t(kind.words.title)} onDismiss={close}>
        {shown !== null && (
          <IdentificationPanel kind={kind} shown={shown} onAskAgain={askAgain} onClose={close} />
        )}
      </FrontLayer>
    </>
  );
}
