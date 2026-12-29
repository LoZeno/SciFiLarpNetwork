import { useEffect, useRef, useState, type ReactNode } from 'react';
import { Navigate, useParams } from 'react-router-dom';
import type { ApiClient } from '../api/client';
import type { SirenEntity } from '../api/siren';
import { deviceNotRegisteredCode, deviceRegistrationPath } from '../device/deviceApi';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { LoadingLine } from '../hud/Crt';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { endCharacterSession, endCharacterSessionActionName, findAction } from './characterSession';
import { networkNotAllowedCode, type DeviceNetwork } from './deviceNetworks';
import { useLastNetwork } from './lastNetworks';
import { NetworkScreen } from './NetworkScreen';
import { NoNetworks } from './NoNetworks';
import { OtherNetworkLink } from './OtherNetworkLink';
import { LoadFailure, PlayerShell } from './PlayerShell';
import { errorCodeOf, useDeviceNetworks } from './useDeviceNetworks';

type Opening =
  | { readonly state: 'opening' }
  | { readonly state: 'open'; readonly entity: SirenEntity }
  | { readonly state: 'failed'; readonly code: string };

/** Looks for a session that the screen goes on with, which therefore must not end; `true` when there is one. */
type GoOn = (entity: SirenEntity, network: DeviceNetwork) => Promise<boolean>;

/**
 * Opens the network, which runs the server's device check (SPEC-41), then ends any session of this device, because
 * opening a screen before sign-in signs the previous character out (SPEC-43).
 */
async function openNetwork(
  client: ApiClient,
  network: DeviceNetwork,
  goOn: GoOn,
): Promise<SirenEntity> {
  const entity = await client.getResource(network.href);
  const endSession = findAction(entity, endCharacterSessionActionName);
  if (!(await goOn(entity, network)) && endSession !== null) {
    await endCharacterSession(client, endSession);
  }

  return entity;
}

function useNetworkOpening(
  network: DeviceNetwork | undefined,
  attempt: number,
  goOn: GoOn,
): Opening {
  const client = useDeviceApiClient();
  const [opening, setOpening] = useState<Opening>({ state: 'opening' });
  const goOnRef = useRef(goOn);
  goOnRef.current = goOn;

  useEffect(() => {
    if (network === undefined) {
      return undefined;
    }

    let active = true;
    setOpening({ state: 'opening' });
    void openNetwork(client, network, goOnRef.current)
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
  }, [attempt, client, network]);

  return opening;
}

export interface OpenedNetwork {
  readonly network: DeviceNetwork;
  /** The network's resource, with the actions offered to this device. */
  readonly entity: SirenEntity;
  readonly canChooseAnother: boolean;
}

/**
 * A screen before sign-in of the network in the address: it opens the network, shows loading and failures, and then
 * `children` in the network's look.
 * @param goOn Set only by a screen that a reload does not end; the others end every session of the device.
 */
export function OpenNetworkPage({
  goOn = () => Promise.resolve(false),
  children,
}: {
  readonly goOn?: GoOn;
  readonly children: (opened: OpenedNetwork) => ReactNode;
}) {
  const { code } = useParams();
  const [loadAttempt, setLoadAttempt] = useState(0);
  const [openAttempt, setOpenAttempt] = useState(0);
  const lastNetwork = useLastNetwork(code);
  const load = useDeviceNetworks(loadAttempt);
  const networks = load.state === 'loaded' ? load.networks : [];
  const network = networks.find((candidate) => candidate.code === code);
  const opening = useNetworkOpening(network, openAttempt, goOn);

  if (load.state === 'failed') {
    return load.code === deviceNotRegisteredCode ? (
      <Navigate to={deviceRegistrationPath} replace />
    ) : (
      <PlayerShell offersLanguageChoice>
        <LoadFailure code={load.code} onRetry={() => setLoadAttempt((count) => count + 1)} />
      </PlayerShell>
    );
  }

  if (load.state === 'loading') {
    return lastNetwork === undefined ? (
      <PlayerShell offersLanguageChoice>
        <LoadingLine />
      </PlayerShell>
    ) : (
      <NetworkScreen network={lastNetwork}>
        <LoadingLine />
      </NetworkScreen>
    );
  }

  if (network === undefined) {
    return (
      <PlayerShell offersLanguageChoice>
        {networks.length === 0 ? <NoNetworks /> : <NetworkNotFound />}
      </PlayerShell>
    );
  }

  if (opening.state === 'failed' && opening.code === deviceNotRegisteredCode) {
    return <Navigate to={deviceRegistrationPath} replace />;
  }

  return (
    <NetworkScreen network={network}>
      {opening.state === 'opening' && <LoadingLine />}
      {opening.state === 'failed' && (
        <OpeningFailure
          code={opening.code}
          networkCount={networks.length}
          onRetry={() => setOpenAttempt((count) => count + 1)}
        />
      )}
      {opening.state === 'open' &&
        children({ network, entity: opening.entity, canChooseAnother: networks.length > 1 })}
    </NetworkScreen>
  );
}

/** The address names no network of this device; it does not say whether such a network exists elsewhere. */
function NetworkNotFound() {
  const { t } = useLocale();
  return (
    <StatusMessage kind="error">
      <h2>{t('networkSignIn.notFoundTitle')}</h2>
      <p>{t('networkSignIn.notFound')}</p>
      <OtherNetworkLink />
    </StatusMessage>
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
      <LoadFailure code={code} onRetry={onRetry}>
        {networkCount > 0 && <OtherNetworkLink />}
      </LoadFailure>
    );
  }

  return (
    <StatusMessage kind="error">
      <p>{t(networkNotAllowedCode)}</p>
      <OtherNetworkLink />
    </StatusMessage>
  );
}
