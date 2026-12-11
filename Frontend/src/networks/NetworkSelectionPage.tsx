import { useState } from 'react';
import { Link, Navigate } from 'react-router-dom';
import { deviceNotRegisteredCode, deviceRegistrationPath } from '../device/deviceApi';
import { useLocale } from '../i18n/LocaleProvider';
import { NetworkBackground } from '../themes/NetworkBackground';
import { networkSignInPath, type DeviceNetwork } from './deviceNetworks';
import { LoadFailure, LoadingPanel, PlayerShell } from './PlayerShell';
import { useDeviceNetworks } from './useDeviceNetworks';

/** Lets a player pick one of the networks this device is registered for (WEBFORM-39). */
export function NetworkSelectionPage() {
  const { t } = useLocale();
  const [attempt, setAttempt] = useState(0);
  const load = useDeviceNetworks(attempt);

  if (load.state === 'failed' && load.code === deviceNotRegisteredCode) {
    return <Navigate to={deviceRegistrationPath} replace />;
  }

  const [onlyNetwork] = load.state === 'loaded' && load.networks.length === 1 ? load.networks : [];
  if (onlyNetwork !== undefined) {
    return <Navigate to={networkSignInPath(onlyNetwork.code)} replace />;
  }

  return (
    <PlayerShell>
      <h1>{t('networkSelection.title')}</h1>
      {load.state === 'loading' && <LoadingPanel />}
      {load.state === 'failed' && (
        <LoadFailure code={load.code} onRetry={() => setAttempt((count) => count + 1)} />
      )}
      {load.state === 'loaded' && load.networks.length === 0 && <NoNetworks />}
      {load.state === 'loaded' && load.networks.length > 1 && (
        <ul className="network-tiles">
          {load.networks.map((network) => (
            <li key={network.networkId}>
              <NetworkTile network={network} />
            </li>
          ))}
        </ul>
      )}
    </PlayerShell>
  );
}

function NetworkTile({ network }: { readonly network: DeviceNetwork }) {
  return (
    <Link className="network-tile" to={networkSignInPath(network.code)}>
      <NetworkBackground
        theme={network.theme}
        {...(network.backgroundImageUrl === undefined
          ? {}
          : { imageUrl: network.backgroundImageUrl })}
      >
        <span className="network-tile-name">{network.name}</span>
      </NetworkBackground>
    </Link>
  );
}

function NoNetworks() {
  const { t } = useLocale();
  return (
    <section className="notice network-empty" role="status">
      <p>{t('networkSelection.noNetworks')}</p>
      <Link to={deviceRegistrationPath}>{t('networkSelection.openRegistration')}</Link>
    </section>
  );
}
