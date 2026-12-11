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
  const [attempt, setAttempt] = useState(0);
  const retry = () => setAttempt((count) => count + 1);
  const load = useDeviceNetworks(attempt);
  const networks = load.state === 'loaded' ? load.networks : [];
  const network = networks.find((candidate) => candidate.code === code);
  const check = useNetworkCheck(network, attempt);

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
        <LoadFailure code={failedCode} onRetry={retry} />
        {networks.length > 1 && <OtherNetworkLink />}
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
