import { useEffect, useState } from 'react';
import { Link, Navigate, useLocation, useNavigate, useParams } from 'react-router-dom';
import type { ApiClient } from '../api/client';
import type { SirenEntity } from '../api/siren';
import { deviceNotRegisteredCode, deviceRegistrationPath } from '../device/deviceApi';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { useLocale } from '../i18n/LocaleProvider';
import { isMessageKey } from '../i18n/messages';
import { maskedCodeInputProps } from '../scanning/maskedCodeInput';
import { QrCapture } from '../scanning/QrCapture';
import {
  characterHomePath,
  characterSessionEndedCode,
  endCharacterSessionActionName,
  findAction,
  isSessionEndedState,
  isSignInRefusal,
  signInActionName,
} from './characterSession';
import { networkSelectionPath, type DeviceNetwork } from './deviceNetworks';
import { NetworkScreen } from './NetworkScreen';
import { NoNetworks } from './NoNetworks';
import { LoadFailure, LoadingPanel, PlayerShell } from './PlayerShell';
import { errorCodeOf, useDeviceNetworks } from './useDeviceNetworks';

const networkNotAllowedCode = 'errors.deviceNetworkNotAllowed';

type Opening =
  | { readonly state: 'opening' }
  | { readonly state: 'open'; readonly entity: SirenEntity }
  | { readonly state: 'failed'; readonly code: string };

/**
 * Opens the network, which runs the server's device check (SPEC-41), then ends any character session of this device,
 * because opening a sign-in screen signs the previous character out (SPEC-43).
 */
async function openNetwork(client: ApiClient, href: string): Promise<SirenEntity> {
  const entity = await client.getResource(href);
  const endSession = findAction(entity, endCharacterSessionActionName);
  if (endSession !== null) {
    await client.submitAction(endSession, {});
  }

  return entity;
}

function useNetworkOpening(network: DeviceNetwork | undefined, attempt: number): Opening {
  const client = useDeviceApiClient();
  const [opening, setOpening] = useState<Opening>({ state: 'opening' });
  const href = network?.href;

  useEffect(() => {
    if (href === undefined) {
      return undefined;
    }

    let active = true;
    setOpening({ state: 'opening' });
    void openNetwork(client, href)
      .then((entity) => {
        if (active) {
          setOpening({ state: 'open', entity });
        }
      })
      .catch((error: unknown) => {
        if (active) {
          setOpening({ state: 'failed', code: errorCodeOf(error) });
        }
      });

    return () => {
      active = false;
    };
  }, [attempt, client, href]);

  return opening;
}

/** The sign-in screen of one network (SPEC-43): an access code, typed or scanned from the network access card. */
export function NetworkSignInPage() {
  const { code } = useParams();
  const location = useLocation();
  const [loadAttempt, setLoadAttempt] = useState(0);
  const [openAttempt, setOpenAttempt] = useState(0);
  const load = useDeviceNetworks(loadAttempt);
  const networks = load.state === 'loaded' ? load.networks : [];
  const network = networks.find((candidate) => candidate.code === code);
  const opening = useNetworkOpening(network, openAttempt);
  const retry = () =>
    load.state === 'failed'
      ? setLoadAttempt((count) => count + 1)
      : setOpenAttempt((count) => count + 1);

  const failedCode =
    load.state === 'failed' ? load.code : opening.state === 'failed' ? opening.code : null;

  if (failedCode === deviceNotRegisteredCode) {
    return <Navigate to={deviceRegistrationPath} replace />;
  }

  if (load.state === 'loaded' && network === undefined) {
    return (
      <PlayerShell>{networks.length === 0 ? <NoNetworks /> : <NetworkNotFound />}</PlayerShell>
    );
  }

  if (failedCode !== null) {
    return (
      <PlayerShell>
        <OpeningFailure code={failedCode} networkCount={networks.length} onRetry={retry} />
      </PlayerShell>
    );
  }

  if (network === undefined || opening.state !== 'open') {
    return (
      <PlayerShell>
        <LoadingPanel />
      </PlayerShell>
    );
  }

  return (
    <NetworkScreen network={network}>
      <SignInPanel
        network={network}
        entity={opening.entity}
        canChooseAnother={networks.length > 1}
        sessionEnded={isSessionEndedState(location.state)}
      />
    </NetworkScreen>
  );
}

/** The address names no network of this device; it does not say whether such a network exists elsewhere. */
function NetworkNotFound() {
  const { t } = useLocale();
  return (
    <section className="error-panel" role="alert">
      <h2>{t('networkSignIn.notFoundTitle')}</h2>
      <p>{t('networkSignIn.notFound')}</p>
      <OtherNetworkLink />
    </section>
  );
}

/**
 * A refusal is permanent until an organizer changes the device, so it offers the way back to the device's networks
 * instead of Retry; network selection opens the only network of a single-network device by itself.
 */
function OpeningFailure({
  code,
  networkCount,
  onRetry,
}: {
  readonly code: string;
  readonly networkCount: number;
  readonly onRetry: () => void;
}) {
  const { t } = useLocale();
  if (code !== networkNotAllowedCode) {
    return (
      <>
        <LoadFailure code={code} onRetry={onRetry} />
        {networkCount > 0 && <OtherNetworkLink />}
      </>
    );
  }

  return (
    <section className="error-panel" role="alert">
      <p>{t(networkNotAllowedCode)}</p>
      <OtherNetworkLink />
    </section>
  );
}

function SignInPanel({
  network,
  entity,
  canChooseAnother,
  sessionEnded,
}: {
  readonly network: DeviceNetwork;
  readonly entity: SirenEntity;
  readonly canChooseAnother: boolean;
  readonly sessionEnded: boolean;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const navigate = useNavigate();
  const [accessCode, setAccessCode] = useState('');
  const [scanning, setScanning] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);
  const signIn = findAction(entity, signInActionName);

  async function submit(value: string) {
    if (signIn === null || value.trim().length === 0 || submitting) {
      return;
    }

    setSubmitting(true);
    setFailure(null);
    setScanning(false);
    setAccessCode('');
    try {
      await client.submitAction(signIn, { accessCode: value });
      navigate(characterHomePath(network.code));
    } catch (error: unknown) {
      const code = errorCodeOf(error);
      if (code === deviceNotRegisteredCode) {
        navigate(deviceRegistrationPath, { replace: true });
        return;
      }

      setFailure(code);
      setSubmitting(false);
    }
  }

  return (
    <section className="network-sign-in-panel">
      {sessionEnded && failure === null && <p role="status">{t(characterSessionEndedCode)}</p>}
      {failure !== null && <SignInFailure code={failure} />}
      <form
        className="network-sign-in-form"
        onSubmit={(event) => {
          event.preventDefault();
          void submit(accessCode);
        }}
      >
        <label className="field">
          <span>{t('networkSignIn.accessCode')}</span>
          <input
            {...maskedCodeInputProps()}
            autoComplete="off"
            autoCapitalize="characters"
            spellCheck={false}
            value={accessCode}
            disabled={submitting}
            onChange={(event) => setAccessCode(event.currentTarget.value)}
          />
        </label>
        <button
          className="button button-primary"
          type="submit"
          disabled={signIn === null || submitting || accessCode.trim().length === 0}
        >
          {t('networkSignIn.signIn')}
        </button>
      </form>
      {scanning ? (
        <QrCapture
          onScan={(value) => void submit(value)}
          showManualEntry={false}
          startCameraOnMount
        />
      ) : (
        <button
          className="button button-secondary"
          type="button"
          disabled={signIn === null || submitting}
          onClick={() => setScanning(true)}
        >
          {t('networkSignIn.scan')}
        </button>
      )}
      {canChooseAnother && <OtherNetworkLink />}
    </section>
  );
}

/** Refusals share one heading and say why underneath, so organizers can help at the venue. */
function SignInFailure({ code }: { readonly code: string }) {
  const { t } = useLocale();
  if (!isSignInRefusal(code)) {
    return <p role="alert">{t(isMessageKey(code) ? code : 'errors.requestFailed')}</p>;
  }

  return (
    <div className="sign-in-refusal" role="alert">
      <h2>{t('networkSignIn.refused')}</h2>
      <p>{t(code)}</p>
    </div>
  );
}

function OtherNetworkLink() {
  const { t } = useLocale();
  return <Link to={networkSelectionPath}>{t('networkSignIn.otherNetwork')}</Link>;
}
