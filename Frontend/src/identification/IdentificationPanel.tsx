import { useEffect, useRef } from 'react';
import { LoadingSign } from '../hud/Crt';
import { focusHeading } from '../hud/focusPanel';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { ResultFailureMessage } from '../waiting/ResultFailureMessage';
import type { ShownRun } from '../waiting/useWaitedResult';
import type { CardIdentification, CardKind, IdentifiedCard } from './cardIdentification';
import { CardPicture } from './CardPicture';

/** A running identification, and then what the player learns from the card, in a panel in front of the scan panel. */
export function IdentificationPanel<Card extends IdentifiedCard>({
  kind,
  shown: {
    run: { card },
    failure,
  },
  onAskAgain,
  onClose,
}: {
  readonly kind: CardKind<Card>;
  readonly shown: ShownRun<CardIdentification<Card>>;
  readonly onAskAgain: () => void;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  const box = useRef<HTMLDivElement>(null);
  const isWaiting = card === null && failure === null;
  const wasWaiting = useRef(isWaiting);

  // The heading tells a screen reader the name of the card, and Retry is gone once the wait goes on. A failure is an
  // alert, which is read without the focus.
  useEffect(() => {
    if (wasWaiting.current !== isWaiting && failure === null && box.current !== null) {
      focusHeading(box.current);
    }
    wasWaiting.current = isWaiting;
  }, [isWaiting, failure]);

  return (
    <div className="front-panel" ref={box}>
      <TitledPanel title={card?.name ?? t(kind.words.title)} className="network-panel">
        {failure !== null && <ResultFailureMessage failure={failure} onAskAgain={onAskAgain} />}
        {isWaiting && (
          <>
            <p role="status">{t('cardIdentification.running')}</p>
            <LoadingSign />
          </>
        )}
        {card !== null && <CardContent kind={kind} card={card} />}
        <div className="form-buttons">
          <HudButton onClick={onClose}>
            {t(
              card === null && failure?.isFinal !== true
                ? 'cardIdentification.stop'
                : 'common.close',
            )}
          </HudButton>
        </div>
      </TitledPanel>
    </div>
  );
}

function CardContent<Card extends IdentifiedCard>({
  kind: { words, Facts },
  card,
}: {
  readonly kind: CardKind<Card>;
  readonly card: Card;
}) {
  const { t } = useLocale();
  return (
    <>
      {card.isUsedUp && (
        <StatusMessage kind="warning">
          <p>{t(words.usedUp)}</p>
        </StatusMessage>
      )}
      <CardPicture card={card} />
      <dl className="property-list">
        <Facts card={card} />
      </dl>
    </>
  );
}
