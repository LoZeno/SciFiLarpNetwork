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

/**
 * Scans a card and asks the server what is on it.
 * @param startsScanning Whether the scanner opens at once, for a player who asked to scan another card.
 */
export function CardScanPanel<Card extends IdentifiedCard>({
  kind,
  load,
  onRetry,
  startsScanning,
  isLostAccess,
  onIdentified,
}: {
  readonly kind: CardKind<Card>;
  readonly load: Load<SirenAction>;
  readonly onRetry: () => void;
  readonly startsScanning: boolean;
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
          startsScanning={startsScanning}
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
  startsScanning,
  isLostAccess,
  onIdentified,
}: {
  readonly kind: CardKind<Card>;
  readonly identify: SirenAction;
  readonly startsScanning: boolean;
  readonly isLostAccess: (code: string) => boolean;
  readonly onIdentified: (card: Card) => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [scanning, setScanning] = useState(startsScanning);
  const [identifying, setIdentifying] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);
  const box = useRef<HTMLDivElement>(null);

  // The scanner and its button take each other's place, so without this the keyboard focus would be lost.
  useEffect(() => {
    if (scanning && box.current !== null) {
      focusHeading(box.current);
    }
  }, [scanning]);

  useEffect(() => {
    const scanButton = box.current?.querySelector('button');
    if (failure !== null && scanButton != null) {
      focusQuietly(scanButton);
    }
  }, [failure]);

  async function read(code: string) {
    setScanning(false);
    setFailure(null);
    setIdentifying(true);
    try {
      onIdentified(await identifyCard(client, identify, code, kind.read));
    } catch (error: unknown) {
      const errorCode = errorCodeOf(error);
      if (!isLostAccess(errorCode)) {
        setFailure(errorCode);
        setIdentifying(false);
      }
    }
  }

  return (
    <>
      {failure !== null && (
        <StatusMessage kind="error">
          <p>{t(errorMessageKey(failure))}</p>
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
