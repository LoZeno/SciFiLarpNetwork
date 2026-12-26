import { LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey, type MessageKey } from '../i18n/messages';
import { CardPicture } from '../identification/CardPicture';
import { Fact } from '../identification/Fact';
import { ItemFacts } from '../items/ItemFacts';
import { LoadFailure } from '../networks/PlayerShell';
import { SubstanceFacts } from '../substances/SubstanceFacts';
import type { ResultFailure, ShownAttempt } from './useWorkbenchAttempt';
import type { AttemptOutcome, MadeProduct } from './workbench';

/** A running attempt, and then what came of it, in a panel in front of the bench. */
export function AttemptPanel({
  title,
  shown,
  onAskAgain,
  onClose,
}: {
  readonly title: string;
  readonly shown: ShownAttempt;
  readonly onAskAgain: () => void;
  readonly onClose: () => void;
}) {
  const { t } = useLocale();
  const {
    attempt: { outcome },
    failure,
  } = shown;

  return (
    <div className="front-panel">
      <TitledPanel title={title} className="network-panel">
        {failure !== null && <Failure failure={failure} onAskAgain={onAskAgain} />}
        {failure === null && outcome === null && (
          <>
            <p role="status">{t('workbenches.running')}</p>
            <LoadingSign />
          </>
        )}
        {outcome !== null && <Outcome outcome={outcome} />}
        <div className="form-buttons">
          {/* One button for all, so that it keeps the keyboard focus when the result arrives. */}
          <HudButton onClick={onClose}>{t(closeWord(shown))}</HudButton>
        </div>
      </TitledPanel>
    </div>
  );
}

function closeWord({ attempt: { outcome }, failure }: ShownAttempt): MessageKey {
  if (outcome === null) {
    return failure?.isFinal === true ? 'common.close' : 'workbenches.stop';
  }
  return outcome.kind === 'made' ? 'workbenches.makeAnother' : 'common.close';
}

function Failure({
  failure: { code, isFinal },
  onAskAgain,
}: {
  readonly failure: ResultFailure;
  readonly onAskAgain: () => void;
}) {
  const { t } = useLocale();
  return isFinal ? (
    <StatusMessage kind="error">
      <p>{t(errorMessageKey(code))}</p>
    </StatusMessage>
  ) : (
    <LoadFailure code={code} onRetry={onAskAgain} />
  );
}

function Outcome({ outcome }: { readonly outcome: AttemptOutcome }) {
  const { t } = useLocale();
  if (outcome.kind !== 'made') {
    return <p role="status">{t(`workbenches.${outcome.kind}`)}</p>;
  }
  const { product, pickupCode } = outcome;
  return (
    <>
      <StatusMessage kind="success">
        <p>{t('workbenches.made').replace('{0}', () => product.card.name)}</p>
        <p>
          {t('workbenches.pickupCode')}: <strong className="pickup-code">{pickupCode}</strong>
        </p>
        <p>{t('workbenches.showPickupCode')}</p>
      </StatusMessage>
      <CardPicture card={product.card} />
      <dl className="property-list">
        <ProductFacts product={product} />
      </dl>
    </>
  );
}

function ProductFacts({ product }: { readonly product: MadeProduct }) {
  const { t } = useLocale();
  return product.kind === 'item' ? (
    <>
      <Fact term={t('items.name')}>{product.card.name}</Fact>
      <ItemFacts card={product.card} />
    </>
  ) : (
    <>
      <Fact term={t('substances.name')}>{product.card.name}</Fact>
      <SubstanceFacts card={product.card} />
    </>
  );
}
