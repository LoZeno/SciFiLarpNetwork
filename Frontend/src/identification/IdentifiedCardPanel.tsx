import { useEffect, useRef, useState } from 'react';
import { focusHeading } from '../hud/focusPanel';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import type { CardKind, IdentifiedCard } from './cardIdentification';

/** What the player learns from a card. A picture that cannot be loaded is left out. */
export function IdentifiedCardPanel<Card extends IdentifiedCard>({
  kind: { words, Facts },
  card,
  onScanAnother,
}: {
  readonly kind: CardKind<Card>;
  readonly card: Card;
  readonly onScanAnother: () => void;
}) {
  const { t } = useLocale();
  const [hasPicture, setHasPicture] = useState(card.pictureAddress !== null);
  const box = useRef<HTMLDivElement>(null);

  // The panel replaces the scanner, so without this the keyboard focus would be lost.
  useEffect(() => {
    if (box.current !== null) {
      focusHeading(box.current);
    }
  }, []);

  return (
    <div ref={box}>
      <TitledPanel title={card.name} className="network-panel">
        {card.isUsedUp && (
          <StatusMessage kind="warning">
            <p>{t(words.usedUp)}</p>
          </StatusMessage>
        )}
        {hasPicture && card.pictureAddress !== null && (
          <img
            className="content-picture"
            src={card.pictureAddress}
            alt={card.name}
            onError={() => setHasPicture(false)}
          />
        )}
        <dl className="property-list">
          <Facts card={card} />
        </dl>
        <div className="form-buttons">
          <HudButton variant="main" onClick={onScanAnother}>
            {t(words.scanAnother)}
          </HudButton>
        </div>
      </TitledPanel>
    </div>
  );
}
