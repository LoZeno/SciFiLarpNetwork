import { useEffect, useRef, useState } from 'react';
import type { SirenAction } from '../api/siren';
import type { Load } from '../api/useLoad';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine, LoadingSign } from '../hud/Crt';
import { focusHeading, focusQuietly } from '../hud/focusPanel';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { Unrolling } from '../hud/Unrolling';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { LoadFailure } from '../networks/PlayerShell';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { QrCapture } from '../scanning/QrCapture';
import { identifyCard, type CardKind, type IdentifiedCard } from './cardIdentification';

/** What came of the last scan: a card, or the code of an error. */
type Outcome<Card> = { readonly card: Card } | { readonly failure: string };

/**
 * Scans a card and asks the server what is on it. The scan button is back, with the focus, before the card is handed
 * over.
 * @param onIdentified Must stay the same function between renders.
 */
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

  return (
    <TitledPanel title={t(kind.words.title)} className="network-panel">
      {load.state === 'loading' && <LoadingLine />}
      {load.state === 'failed' && <LoadFailure code={load.code} onRetry={onRetry} />}
      {load.state === 'loaded' && (
        <CardScanner
          kind={kind}
          identify={load.value}
          isLostAccess={isLostAccess}
          onIdentified={onIdentified}
        />
      )}
    </TitledPanel>
  );
}

function CardScanner<Card extends IdentifiedCard>({
  kind,
  identify,
  isLostAccess,
  onIdentified,
}: {
  readonly kind: CardKind<Card>;
  readonly identify: SirenAction;
  readonly isLostAccess: (code: string) => boolean;
  readonly onIdentified: (card: Card) => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [scanning, setScanning] = useState(false);
  const [identifying, setIdentifying] = useState(false);
  const [outcome, setOutcome] = useState<Outcome<Card> | null>(null);
  const box = useRef<HTMLDivElement>(null);

  // The scanner and its button take each other's place, so without this the keyboard focus would be lost.
  useEffect(() => {
    if (scanning && box.current !== null) {
      focusHeading(box.current);
    }
  }, [scanning]);

  useEffect(() => {
    if (outcome === null) {
      return;
    }
    const scanButton = box.current?.querySelector('button');
    if (scanButton != null) {
      focusQuietly(scanButton);
    }
    if ('card' in outcome) {
      onIdentified(outcome.card);
    }
  }, [outcome, onIdentified]);

  async function read(code: string) {
    setScanning(false);
    setOutcome(null);
    setIdentifying(true);
    try {
      setOutcome({ card: await identifyCard(client, identify, code, kind.read) });
      setIdentifying(false);
    } catch (error: unknown) {
      const errorCode = errorCodeOf(error);
      if (!isLostAccess(errorCode)) {
        setOutcome({ failure: errorCode });
        setIdentifying(false);
      }
    }
  }

  return (
    <>
      {outcome !== null && 'failure' in outcome && (
        <StatusMessage kind="error">
          <p>{t(errorMessageKey(outcome.failure))}</p>
        </StatusMessage>
      )}
      <Unrolling shown={scanning}>
        <div ref={box}>
          {scanning ? (
            <QrCapture
              onScan={(code) => void read(code)}
              codeField="scannerInput"
              startCameraOnMount
            />
          ) : (
            <HudButton variant="main" disabled={identifying} onClick={() => setScanning(true)}>
              {t(kind.words.scan)}
            </HudButton>
          )}
        </div>
      </Unrolling>
      {identifying && <LoadingSign />}
    </>
  );
}
