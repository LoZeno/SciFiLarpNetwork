import { useEffect, useMemo, useRef, useState } from 'react';
import { Link, Navigate, useParams } from 'react-router-dom';
import { LanguageSelector } from '../app/LanguageSelector';
import {
  createDeviceApiClient,
  deviceNotRegisteredCode,
  deviceRegistrationPath,
} from '../device/deviceApi';
import { useLocale } from '../i18n/LocaleProvider';
import { NetworkBackground } from '../themes/NetworkBackground';
import { networkSelectionPath, type DeviceNetwork } from './deviceNetworks';
import { NoNetworks } from './NoNetworks';
import { LoadFailure, LoadingPanel, PlayerShell } from './PlayerShell';
import { errorCodeOf, useDeviceNetworks } from './useDeviceNetworks';

const networkNotAllowedCode = 'errors.deviceNetworkNotAllowed';

type Check =
  | { readonly state: 'checking' }
  | { readonly state: 'allowed' }
  | { readonly state: 'failed'; readonly code: string };

/** Asks the server to open the network, which runs its device check (SPEC-41). */
function useNetworkCheck(network: DeviceNetwork | undefined, attempt: number): Check {
  const { locale } = useLocale();
  const localeRef = useRef(locale);
  localeRef.current = locale;
  const client = useMemo(() => createDeviceApiClient(() => localeRef.current), []);
  const [check, setCheck] = useState<Check>({ state: 'checking' });
  const href = network?.href;

  useEffect(() => {
    if (href === undefined) {
      return undefined;
    }

    let active = true;
    setCheck({ state: 'checking' });
    void client
      .getResource(href)
      .then(() => {
        if (active) {
          setCheck({ state: 'allowed' });
        }
      })
      .catch((error: unknown) => {
        if (active) {
          setCheck({ state: 'failed', code: errorCodeOf(error) });
        }
      });

    return () => {
      active = false;
    };
  }, [attempt, client, href]);

  return check;
}

/**
 * The sign-in address of one network. Until network sign-in (SPEC-43) is delivered, it shows the network in its look
 * and says sign-in is not ready yet.
 */
export function NetworkSignInPage() {
  const { code } = useParams();
  const [loadAttempt, setLoadAttempt] = useState(0);
  const [checkAttempt, setCheckAttempt] = useState(0);
  const load = useDeviceNetworks(loadAttempt);
  const networks = load.state === 'loaded' ? load.networks : [];
  const network = networks.find((candidate) => candidate.code === code);
  const check = useNetworkCheck(network, checkAttempt);
  const retry = () =>
    load.state === 'failed'
      ? setLoadAttempt((count) => count + 1)
      : setCheckAttempt((count) => count + 1);

  const failedCode =
    load.state === 'failed'
      ? load.code
      : load.state === 'loaded' && network === undefined
        ? networkNotAllowedCode
        : check.state === 'failed'
          ? check.code
          : null;

  if (failedCode === deviceNotRegisteredCode) {
    return <Navigate to={deviceRegistrationPath} replace />;
  }

  if (failedCode !== null) {
    return (
      <PlayerShell>
        <SignInFailure code={failedCode} networkCount={networks.length} onRetry={retry} />
      </PlayerShell>
    );
  }

  if (network === undefined || check.state !== 'allowed') {
    return (
      <PlayerShell>
        <LoadingPanel />
      </PlayerShell>
    );
  }

  return <NetworkSignInPlaceholder network={network} canChooseAnother={networks.length > 1} />;
}

/**
 * A refusal is permanent until an organizer changes the device, so it offers the way back to the device's networks
 * instead of Retry; network selection opens the only network of a single-network device by itself.
 */
function SignInFailure({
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

  if (networkCount === 0) {
    return <NoNetworks />;
  }

  return (
    <section className="error-panel" role="alert">
      <p>{t(networkNotAllowedCode)}</p>
      <OtherNetworkLink />
    </section>
  );
}

function NetworkSignInPlaceholder({
  network,
  canChooseAnother,
}: {
  readonly network: DeviceNetwork;
  readonly canChooseAnother: boolean;
}) {
  const { t } = useLocale();
  return (
    <NetworkBackground
      theme={network.theme}
      {...(network.backgroundImageUrl === undefined
        ? {}
        : { imageUrl: network.backgroundImageUrl })}
    >
      <div className="network-sign-in">
        <header className="network-sign-in-bar">
          <h1 className="network-sign-in-name">{network.name}</h1>
          <LanguageSelector />
        </header>
        <section className="network-sign-in-panel">
          <p role="status">{t('networkSignIn.notReady')}</p>
          {canChooseAnother && <OtherNetworkLink />}
        </section>
      </div>
    </NetworkBackground>
  );
}

function OtherNetworkLink() {
  const { t } = useLocale();
  return <Link to={networkSelectionPath}>{t('networkSignIn.otherNetwork')}</Link>;
}
