import { useEffect, useRef, useState, type ReactNode } from 'react';
import { useNavigate } from 'react-router-dom';
import type { ApiClient } from '../api/client';
import { computerRelation } from '../api/siren';
import { useLoad } from '../api/useLoad';
import { loadComputerScreen } from '../computer/computer';
import { useRemoteBreachEnded } from '../computer/remoteNetworks';
import { deviceNotRegisteredCode } from '../device/deviceApi';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { Crt, LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { useLocale } from '../i18n/LocaleProvider';
import { characterFeaturePath } from '../networks/characterFeatures';
import { characterLink } from '../networks/characterSession';
import { useLastNetwork } from '../networks/lastNetworks';
import { LoadFailure, PlayerShell } from '../networks/PlayerShell';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { useSignedInCharacter } from '../signedIn/signedInCharacter';
import { SignedInScreen } from '../signedIn/SignedInScreen';
import { useLostAccess } from '../signedIn/useLostAccess';
import { withoutAsking } from '../signedIn/unsavedText';
import { HackedNetwork } from './HackedNetwork';
import { isClosedConnection, loadHackingSession, type HackingSession } from './hackingSession';

/** @returns the remote breach of the signed-in character, or `null` when none is open. */
async function findRemoteBreach(
  client: ApiClient,
  computerHref: string | null,
): Promise<HackingSession | null> {
  if (computerHref === null) {
    return null;
  }
  const { remoteHacking } = await loadComputerScreen(client, computerHref);
  if (remoteHacking === null) {
    return null;
  }
  try {
    const session = await loadHackingSession(client, remoteHacking.sessionHref);
    return session.remoteNetwork === null ? null : session;
  } catch (error: unknown) {
    if (isClosedConnection(errorCodeOf(error))) {
      return null;
    }
    throw error;
  }
}

/**
 * The network that a signed-in character breached through a bridge (SPEC-50). Every way out goes to the Computer screen
 * and never to a sign-in screen, which would sign the character out. The Computer screen checks their session.
 */
export function RemoteHackingPage() {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const navigate = useNavigate();
  const character = useSignedInCharacter();
  const isLostAccess = useLostAccess(character.networkCode);
  const [attempt, setAttempt] = useState(0);
  const [, setHasEnded] = useRemoteBreachEnded();
  const load = useLoad(
    () => findRemoteBreach(client, characterLink(character, computerRelation)),
    attempt,
  );
  const computerPath = characterFeaturePath(character.networkCode, 'computer');

  function close() {
    setHasEnded(true);
    navigate(computerPath, { replace: true, state: withoutAsking() });
  }

  const isClosed = load.state === 'loaded' && load.value === null;
  const failedCode = load.state === 'failed' ? load.code : null;
  const onSettled = useRef({ close, isLostAccess });
  onSettled.current = { close, isLostAccess };
  useEffect(() => {
    if (isClosed || (failedCode !== null && isClosedConnection(failedCode))) {
      onSettled.current.close();
    } else if (failedCode === deviceNotRegisteredCode) {
      onSettled.current.isLostAccess(failedCode);
    }
  }, [isClosed, failedCode]);

  if (load.state === 'loaded' && load.value !== null && load.value.remoteNetwork !== null) {
    return (
      <HackedNetwork
        network={load.value.remoteNetwork}
        firstSession={load.value}
        exitPath={computerPath}
        onClosed={close}
      />
    );
  }

  return (
    <SignedInNetworkScreen code={character.networkCode}>
      {failedCode === null ? (
        <LoadingLine />
      ) : (
        <LoadFailure code={failedCode} onRetry={() => setAttempt((count) => count + 1)}>
          <HudButton onClick={() => navigate(computerPath, { replace: true })}>
            {t('common.back')}
          </HudButton>
        </LoadFailure>
      )}
    </SignedInNetworkScreen>
  );
}

/** Until the breached network is known, the screen looks like the network the character is signed in to. */
function SignedInNetworkScreen({
  code,
  children,
}: {
  readonly code: string;
  readonly children: ReactNode;
}) {
  const network = useLastNetwork(code);
  return network === undefined ? (
    <PlayerShell offersAbout={false}>{children}</PlayerShell>
  ) : (
    <SignedInScreen network={network} offersAbout={false}>
      <Crt state="on">{children}</Crt>
    </SignedInScreen>
  );
}
