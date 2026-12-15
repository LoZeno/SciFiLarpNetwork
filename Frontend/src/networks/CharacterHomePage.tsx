import { useEffect, useState } from 'react';
import { Navigate, useParams } from 'react-router-dom';
import { ApiError, type ApiClient } from '../api/client';
import { characterSessionRelation } from '../api/siren';
import { deviceNotRegisteredCode, deviceRegistrationPath, linkHref } from '../device/deviceApi';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import {
  characterSessionEndedCode,
  readSignedInCharacter,
  type SignedInCharacter,
  type SignInLocationState,
} from './characterSession';
import { networkSignInPath, type DeviceNetwork } from './deviceNetworks';
import { NetworkScreen } from './NetworkScreen';
import { LoadFailure, LoadingPanel, PlayerShell } from './PlayerShell';
import { errorCodeOf, useDeviceNetworks } from './useDeviceNetworks';

type SessionLoad =
  | { readonly state: 'loading' }
  | { readonly state: 'loaded'; readonly character: SignedInCharacter }
  | { readonly state: 'failed'; readonly code: string };

/** Reads this device's character session from the server; the browser keeps no copy of it. */
async function loadSession(client: ApiClient, network: DeviceNetwork): Promise<SignedInCharacter> {
  const sessionHref = linkHref(await client.getResource(network.href), characterSessionRelation);
  if (sessionHref === null) {
    throw new ApiError(500, 'errors.requestFailed');
  }

  const character = readSignedInCharacter(await client.getResource(sessionHref));
  if (character === null) {
    throw new ApiError(500, 'errors.requestFailed');
  }

  if (character.networkCode !== network.code) {
    throw new ApiError(401, characterSessionEndedCode);
  }

  return character;
}

function useCharacterSession(network: DeviceNetwork | undefined, attempt: number): SessionLoad {
  const client = useDeviceApiClient();
  const [load, setLoad] = useState<SessionLoad>({ state: 'loading' });

  useEffect(() => {
    if (network === undefined) {
      return undefined;
    }

    let active = true;
    setLoad({ state: 'loading' });
    void loadSession(client, network)
      .then((character) => {
        if (active) {
          setLoad({ state: 'loaded', character });
        }
      })
      .catch((error: unknown) => {
        if (active) {
          setLoad({ state: 'failed', code: errorCodeOf(error) });
        }
      });

    return () => {
      active = false;
    };
  }, [attempt, client, network]);

  return load;
}

/**
 * Where a signed-in character lands, in the network's look. Until the character home (WEBFORM-38) is delivered, it
 * shows who is signed in and says the home is not ready yet. Without a valid session it goes back to sign-in.
 */
export function CharacterHomePage() {
  const { code = '' } = useParams();
  const [loadAttempt, setLoadAttempt] = useState(0);
  const [sessionAttempt, setSessionAttempt] = useState(0);
  const networks = useDeviceNetworks(loadAttempt);
  const network =
    networks.state === 'loaded'
      ? networks.networks.find((candidate) => candidate.code === code)
      : undefined;
  const session = useCharacterSession(network, sessionAttempt);
  const failedCode =
    networks.state === 'failed' ? networks.code : session.state === 'failed' ? session.code : null;

  if (failedCode === deviceNotRegisteredCode) {
    return <Navigate to={deviceRegistrationPath} replace />;
  }

  if (
    failedCode === characterSessionEndedCode ||
    (networks.state === 'loaded' && network === undefined)
  ) {
    const state: SignInLocationState = { sessionEnded: true };
    return <Navigate to={networkSignInPath(code)} replace state={state} />;
  }

  if (networks.state === 'failed') {
    return (
      <PlayerShell>
        <LoadFailure code={networks.code} onRetry={() => setLoadAttempt((count) => count + 1)} />
      </PlayerShell>
    );
  }

  if (network === undefined) {
    return (
      <PlayerShell>
        <LoadingPanel />
      </PlayerShell>
    );
  }

  return (
    <NetworkScreen network={network}>
      {session.state === 'loading' && <LoadingPanel />}
      {session.state === 'failed' && (
        <LoadFailure code={session.code} onRetry={() => setSessionAttempt((count) => count + 1)} />
      )}
      {session.state === 'loaded' && <CharacterPanel character={session.character} />}
    </NetworkScreen>
  );
}

function CharacterPanel({ character }: { readonly character: SignedInCharacter }) {
  const { t } = useLocale();
  return (
    <TitledPanel
      title={character.title === null ? character.name : `${character.title} ${character.name}`}
      className="network-panel"
    >
      <p role="status">{t('characterHome.notReady')}</p>
    </TitledPanel>
  );
}
