import { useEffect, useRef, useState } from 'react';
import { useLoad } from '../api/useLoad';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine } from '../hud/Crt';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { LoadFailure } from '../networks/PlayerShell';
import { CodeEntry } from '../scanning/CodeEntry';
import {
  datapadNoLongerWorksCode,
  loadDatapadReader,
  openDatapad,
  type OpenedDatapad,
} from './datapads';

const words = {
  scan: 'datapadReader.scan',
  type: 'networkSignIn.typeCode',
  field: 'datapads.accessCode',
  submit: 'datapadReader.open',
} as const;

/**
 * Opens a datapad with the QR code of its card, scanned, or with its access code, typed. `hasStopped` says that the
 * datapad just open no longer works.
 */
export function AccessCodePanel({
  readerHref,
  hasStopped,
  isLostAccess,
  onOpened,
}: {
  readonly readerHref: string;
  readonly hasStopped: boolean;
  readonly isLostAccess: (code: string) => boolean;
  readonly onOpened: (datapad: OpenedDatapad) => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [attempt, setAttempt] = useState(0);
  const load = useLoad(() => loadDatapadReader(client, readerHref), attempt);
  const failedCode = load.state === 'failed' ? load.code : null;
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;

  useEffect(() => {
    if (failedCode !== null) {
      isLostAccessRef.current(failedCode);
    }
  }, [failedCode]);

  return (
    <TitledPanel title={t('datapads.datapads')} className="network-panel">
      {load.state === 'loading' && <LoadingLine />}
      {load.state === 'failed' && (
        <LoadFailure code={load.code} onRetry={() => setAttempt((count) => count + 1)} />
      )}
      {load.state === 'loaded' && (
        <CodeEntry
          words={words}
          maximumLength={load.value.maximumCodeLength}
          firstFailure={hasStopped ? datapadNoLongerWorksCode : null}
          request={(code) => openDatapad(client, load.value.open, code)}
          isLostAccess={isLostAccess}
          onAnswered={onOpened}
        />
      )}
    </TitledPanel>
  );
}
