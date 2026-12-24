import type { SirenAction } from '../api/siren';
import type { Load } from '../api/useLoad';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine } from '../hud/Crt';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';
import { CodeEntry } from '../scanning/CodeEntry';
import { identifyCard, type CardKind, type IdentifiedCard } from './cardIdentification';

/** Scans a card, or takes the code printed on it, and asks the server what is on it. */
export function CardScanPanel<Card extends IdentifiedCard>({
  kind,
  load,
  onRetry,
  isLostAccess,
  onIdentified,
}: {
  readonly kind: CardKind<Card>;
  readonly load: Load<SirenAction>;
  readonly onRetry: () => void;
  readonly isLostAccess: (code: string) => boolean;
  readonly onIdentified: (card: Card) => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();

  return (
    <TitledPanel title={t(kind.words.title)} className="network-panel">
      {load.state === 'loading' && <LoadingLine />}
      {load.state === 'failed' && <LoadFailure code={load.code} onRetry={onRetry} />}
      {load.state === 'loaded' && (
        <CodeEntry
          words={{
            scan: kind.words.scan,
            type: 'cardIdentification.typeCode',
            field: 'cardIdentification.code',
            submit: 'cardIdentification.identify',
          }}
          request={(code) => identifyCard(client, load.value, code, kind.read)}
          isLostAccess={isLostAccess}
          onAnswered={onIdentified}
        />
      )}
    </TitledPanel>
  );
}
