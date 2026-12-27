import type { SirenAction } from '../api/siren';
import type { Load } from '../api/useLoad';
import { LoadingLine } from '../hud/Crt';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';
import { CodeEntry, type CodeSource } from '../scanning/CodeEntry';
import type { CardIdentification, CardKind, IdentifiedCard } from './cardIdentification';

/** Scans a card, or takes the code printed on it, and asks the server what is on it. */
export function CardScanPanel<Card extends IdentifiedCard>({
  kind,
  load,
  onRetry,
  isLostAccess,
  onStart,
  onStarted,
}: {
  readonly kind: CardKind<Card>;
  readonly load: Load<SirenAction>;
  readonly onRetry: () => void;
  readonly isLostAccess: (code: string) => boolean;
  readonly onStart: (
    identify: SirenAction,
    code: string,
    source: CodeSource,
  ) => Promise<CardIdentification<Card>>;
  readonly onStarted: (identification: CardIdentification<Card>) => void;
}) {
  const { t } = useLocale();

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
          request={(code, source) => onStart(load.value, code, source)}
          isLostAccess={isLostAccess}
          onAnswered={onStarted}
        />
      )}
    </TitledPanel>
  );
}
