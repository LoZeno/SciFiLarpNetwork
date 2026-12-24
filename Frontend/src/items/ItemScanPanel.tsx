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
import { identifyItem, type IdentifiedItem } from './itemIdentification';

/**
 * Scans an item card and asks the server what it is.
 * @param startsScanning Whether the scanner opens at once, for a player who asked to scan another card.
 */
export function ItemScanPanel({
  load,
  onRetry,
  startsScanning,
  isLostAccess,
  onIdentified,
}: {
  readonly load: Load<SirenAction>;
  readonly onRetry: () => void;
  readonly startsScanning: boolean;
  readonly isLostAccess: (code: string) => boolean;
  readonly onIdentified: (item: IdentifiedItem) => void;
}) {
  const { t } = useLocale();

  return (
    <TitledPanel title={t('itemIdentification.identifyItem')} className="network-panel">
      {load.state === 'loading' && <LoadingLine />}
      {load.state === 'failed' && <LoadFailure code={load.code} onRetry={onRetry} />}
      {load.state === 'loaded' && (
        <ItemScanner
          identify={load.value}
          startsScanning={startsScanning}
          isLostAccess={isLostAccess}
          onIdentified={onIdentified}
        />
      )}
    </TitledPanel>
  );
}

function ItemScanner({
  identify,
  startsScanning,
  isLostAccess,
  onIdentified,
}: {
  readonly identify: SirenAction;
  readonly startsScanning: boolean;
  readonly isLostAccess: (code: string) => boolean;
  readonly onIdentified: (item: IdentifiedItem) => void;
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
      onIdentified(await identifyItem(client, identify, code));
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
              {t('itemIdentification.scan')}
            </HudButton>
          )}
        </div>
      </Unrolling>
      {identifying && <LoadingSign />}
    </>
  );
}
