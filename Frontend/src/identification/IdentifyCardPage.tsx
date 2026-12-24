import { useEffect, useRef, useState } from 'react';
import { useLoad } from '../api/useLoad';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { useSignedInCharacter } from '../signedIn/signedInCharacter';
import { useLostAccess } from '../signedIn/useLostAccess';
import { loadIdentification, type CardKind, type IdentifiedCard } from './cardIdentification';
import { CardScanPanel } from './CardScanPanel';
import { IdentifiedCardPanel } from './IdentifiedCardPanel';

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
    <CardIdentification kind={kind} href={href.current} networkCode={networkCode} />
  );
}

/**
 * The result takes the place of the scanner, so it is never shown beside the outcome of another card. The action is
 * loaded once: loading it again for the next card would show the whole page again and take the focus off the scanner.
 */
function CardIdentification<Card extends IdentifiedCard>({
  kind,
  href,
  networkCode,
}: {
  readonly kind: CardKind<Card>;
  readonly href: string;
  readonly networkCode: string;
}) {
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

  const [card, setCard] = useState<Card | null>(null);
  const [scansAnother, setScansAnother] = useState(false);
  return card === null ? (
    <CardScanPanel
      kind={kind}
      load={load}
      onRetry={() => setAttempt((count) => count + 1)}
      startsScanning={scansAnother}
      isLostAccess={isLostAccess}
      onIdentified={setCard}
    />
  ) : (
    <IdentifiedCardPanel
      kind={kind}
      card={card}
      onScanAnother={() => {
        setScansAnother(true);
        setCard(null);
      }}
    />
  );
}
