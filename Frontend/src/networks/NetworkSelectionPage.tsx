import { useState } from 'react';
import { Link, Navigate } from 'react-router-dom';
import { deviceNotRegisteredCode, deviceRegistrationPath } from '../device/deviceApi';
import { LoadingLine } from '../hud/Crt';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { NetworkBackground } from '../themes/NetworkBackground';
import { networkTheme } from '../themes/networkThemes';
import { networkSignInPath, type DeviceNetwork } from './deviceNetworks';
import { NoNetworks } from './NoNetworks';
import { LoadFailure, PlayerShell } from './PlayerShell';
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

  if (load.state === 'loading') {
    return (
      <PlayerShell offersLanguageChoice>
        <LoadingLine />
      </PlayerShell>
    );
  }

  return (
    <PlayerShell offersLanguageChoice>
      <TitledPanel title={t('networkSelection.title')} headingLevel={1}>
        {load.state === 'failed' && (
          <LoadFailure code={load.code} onRetry={() => setAttempt((count) => count + 1)} />
        )}
        {load.state === 'loaded' && load.networks.length === 0 && <NoNetworks />}
        {load.state === 'loaded' && load.networks.length > 1 && (
          <ul className="network-tiles hud-arrivals">
            {load.networks.map((network) => (
              <li key={network.networkId}>
                <NetworkTile network={network} />
              </li>
            ))}
          </ul>
        )}
      </TitledPanel>
    </PlayerShell>
  );
}

/** The tile's link carries its own theme, so its focus ring, pressed fill, and glow use it, not the page's Blue. */
function NetworkTile({ network }: { readonly network: DeviceNetwork }) {
  return (
    <Link
      className="network-tile hud-glow"
      data-theme={networkTheme(network.theme).name}
      to={networkSignInPath(network.code)}
    >
      <div className="hud-brackets hud-frame">
        <NetworkBackground
          theme={network.theme}
          {...(network.backgroundImageUrl === undefined
            ? {}
            : { imageUrl: network.backgroundImageUrl })}
        />
        <div className="network-tile-name hud-main-frame hud-cut hud-frame">{network.name}</div>
      </div>
    </Link>
  );
}
