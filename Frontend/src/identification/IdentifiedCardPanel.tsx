import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { CardPicture } from './CardPicture';
import type { CardKind, IdentifiedCard } from './cardIdentification';

/** What the player learns from a card, in a panel in front of the scan panel. */
export function IdentifiedCardPanel<Card extends IdentifiedCard>({
  kind: { words, Facts },
  card,
  onClose,
}: {
  readonly kind: CardKind<Card>;
  readonly card: Card;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();

  return (
    <div className="front-panel">
      <TitledPanel title={card.name} className="network-panel">
        {card.isUsedUp && (
          <StatusMessage kind="warning">
            <p>{t(words.usedUp)}</p>
          </StatusMessage>
        )}
        <CardPicture card={card} />
        <dl className="property-list">
          <Facts card={card} />
        </dl>
        <div className="form-buttons">
          <HudButton onClick={onClose}>{t('common.close')}</HudButton>
        </div>
      </TitledPanel>
    </div>
  );
}
