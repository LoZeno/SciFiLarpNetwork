import { useEffect, useRef, useState } from 'react';
import { useLoad } from '../api/useLoad';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine, LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { HudField } from '../hud/HudField';
import { StatusMessage } from '../hud/StatusMessage';
import { TitledPanel } from '../hud/TitledPanel';
import { Unrolling } from '../hud/Unrolling';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import { LoadFailure } from '../networks/PlayerShell';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { QrCapture } from '../scanning/QrCapture';
import {
  datapadNoLongerWorksCode,
  loadDatapadReader,
  openDatapad,
  type DatapadReader,
  type OpenedDatapad,
} from './datapads';

/** The one way to open a datapad that is shown; it takes the place of its button, and showing the other closes it. */
type CodeEntry = 'none' | 'scan' | 'type';

/**
 * Opens a datapad with the QR code of its card, scanned, or with its access code, typed. The access code is printed on
 * the card and is no secret, so it stays readable. `hasStopped` says that the datapad just open no longer works.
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
        <AccessCodeForm
          reader={load.value}
          firstFailure={hasStopped ? datapadNoLongerWorksCode : null}
          isLostAccess={isLostAccess}
          onOpened={onOpened}
        />
      )}
    </TitledPanel>
  );
}

function AccessCodeForm({
  reader,
  firstFailure,
  isLostAccess,
  onOpened,
}: {
  readonly reader: DatapadReader;
  readonly firstFailure: string | null;
  readonly isLostAccess: (code: string) => boolean;
  readonly onOpened: (datapad: OpenedDatapad) => void;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const [entry, setEntry] = useState<CodeEntry>('none');
  const [accessCode, setAccessCode] = useState('');
  const [opening, setOpening] = useState(false);
  const [failure, setFailure] = useState(firstFailure);
  const field = useRef<HTMLInputElement>(null);

  // The field replaces the button that opened it, so without this the keyboard focus would be lost.
  useEffect(() => {
    if (entry === 'type') {
      field.current?.focus();
    }
  }, [entry]);

  // A scanner that works as a keyboard then types its next code over the refused one, not after it.
  useEffect(() => {
    if (failure !== null) {
      field.current?.focus();
      field.current?.select();
    }
  }, [failure]);

  async function open(code: string) {
    if (opening || code.trim().length === 0) {
      return;
    }
    setOpening(true);
    setFailure(null);
    setEntry((current) => (current === 'scan' ? 'none' : current));
    try {
      onOpened(await openDatapad(client, reader.open, code));
    } catch (error: unknown) {
      const errorCode = errorCodeOf(error);
      if (!isLostAccess(errorCode)) {
        setFailure(errorCode);
        setOpening(false);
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
      <Unrolling shown={entry === 'scan'}>
        {entry === 'scan' ? (
          <QrCapture
            onScan={(code) => void open(code)}
            showManualEntry={false}
            startCameraOnMount
          />
        ) : (
          <HudButton variant="main" disabled={opening} onClick={() => setEntry('scan')}>
            {t('datapadReader.scan')}
          </HudButton>
        )}
      </Unrolling>
      <Unrolling shown={entry === 'type'}>
        {entry === 'type' ? (
          <form
            className="network-sign-in-form"
            onSubmit={(event) => {
              event.preventDefault();
              void open(accessCode);
            }}
          >
            <HudField label={t('datapads.accessCode')}>
              <input
                ref={field}
                type="text"
                autoComplete="off"
                autoCapitalize="characters"
                spellCheck={false}
                maxLength={reader.maximumCodeLength}
                value={accessCode}
                // Read-only rather than disabled, so the keyboard focus stays for the next try.
                readOnly={opening}
                onChange={(event) => setAccessCode(event.currentTarget.value)}
              />
            </HudField>
            <HudButton
              variant="main"
              type="submit"
              disabled={opening || accessCode.trim().length === 0}
            >
              {t('datapadReader.open')}
            </HudButton>
          </form>
        ) : (
          <HudButton disabled={opening} onClick={() => setEntry('type')}>
            {t('networkSignIn.typeCode')}
          </HudButton>
        )}
      </Unrolling>
      {opening && <LoadingSign />}
    </>
  );
}
