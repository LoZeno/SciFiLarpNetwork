import { Fragment, useState, type ReactNode } from 'react';
import { Navigate, useNavigate, useParams } from 'react-router-dom';
import type { SirenAction } from '../api/siren';
import { deviceNotRegisteredCode, deviceRegistrationPath } from '../device/deviceApi';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import {
  characterHomePath,
  characterSessionEndedCode,
  type SignedInCharacter,
  type SignInArrival,
  type SignInLocationState,
} from './characterSession';
import { networkSignInPath } from './deviceNetworks';
import { NetworkScreen } from './NetworkScreen';
import { LoadFailure, LoadingPanel, PlayerShell } from './PlayerShell';
import { useCharacterSession } from './useCharacterSession';
import { useDeviceNetworks } from './useDeviceNetworks';

function arrivalState(arrival: SignInArrival): SignInLocationState {
  return { arrival };
}

type SignedInContent = (character: SignedInCharacter) => ReactNode;

type SignOut =
  | { readonly state: 'none' }
  | { readonly state: 'sending' }
  /** Only the session that could not be ended stays hidden, not a later one on the same device. */
  | { readonly state: 'failed'; readonly sessionId: string };

/**
 * Signs the character out of this device, then opens the network's sign-in screen in place of the page, so going
 * back does not return to it (WEBFORM-26).
 */
function useSignOut(code: string) {
  const client = useDeviceApiClient();
  const navigate = useNavigate();
  const [signOut, setSignOut] = useState<SignOut>({ state: 'none' });

  async function send(endSession: SirenAction, sessionId: string) {
    setSignOut({ state: 'sending' });
    try {
      await client.submitAction(endSession, {});
      navigate(networkSignInPath(code), { replace: true, state: arrivalState('signedOut') });
    } catch {
      setSignOut({ state: 'failed', sessionId });
    }
  }

  return { signOut, send };
}

/**
 * A page of the signed-in character in the network of the address: it reads the character's session, shows loading
 * and failures, and then `children` in the network's look, with **Sign out** in the bar. Without a valid session it
 * goes back to sign-in; with one on another network it opens that network's character home, because opening a
 * sign-in screen would end it. From the moment the character signs out, `children` are no longer shown, even when
 * signing out fails. A new session on the same network starts with fresh `children`, without what the previous
 * character typed.
 */
export function SignedInPage({ children }: { readonly children: SignedInContent }) {
  const { code = '' } = useParams();
  return (
    <SignedInNetworkPage key={code} code={code}>
      {children}
    </SignedInNetworkPage>
  );
}

function SignedInNetworkPage({
  code,
  children,
}: {
  readonly code: string;
  readonly children: SignedInContent;
}) {
  const [loadAttempt, setLoadAttempt] = useState(0);
  const [sessionAttempt, setSessionAttempt] = useState(0);
  const networks = useDeviceNetworks(loadAttempt);
  const network =
    networks.state === 'loaded'
      ? networks.networks.find((candidate) => candidate.code === code)
      : undefined;
  const session = useCharacterSession(network, sessionAttempt);
  const { signOut, send } = useSignOut(code);
  const failedCode =
    networks.state === 'failed' ? networks.code : session.state === 'failed' ? session.code : null;

  if (network !== undefined && signOut.state === 'sending') {
    return (
      <NetworkScreen network={network}>
        <LoadingPanel />
      </NetworkScreen>
    );
  }

  if (failedCode === deviceNotRegisteredCode) {
    return <Navigate to={deviceRegistrationPath} replace />;
  }

  if (
    failedCode === characterSessionEndedCode ||
    (networks.state === 'loaded' && network === undefined)
  ) {
    return <Navigate to={networkSignInPath(code)} replace state={arrivalState('sessionEnded')} />;
  }

  if (session.state === 'elsewhere') {
    return <Navigate to={characterHomePath(session.networkCode)} replace />;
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

  if (session.state !== 'loaded') {
    return (
      <NetworkScreen network={network}>
        {session.state === 'loading' ? (
          <LoadingPanel />
        ) : (
          <LoadFailure
            code={session.code}
            onRetry={() => setSessionAttempt((count) => count + 1)}
          />
        )}
      </NetworkScreen>
    );
  }

  const { character, endSession } = session;
  const startSignOut =
    endSession === null ? undefined : () => void send(endSession, character.sessionId);
  if (signOut.state === 'failed' && signOut.sessionId === character.sessionId) {
    return (
      <NetworkScreen network={network}>
        <SignOutFailure onRetry={startSignOut} />
      </NetworkScreen>
    );
  }

  return (
    <NetworkScreen network={network} onSignOut={startSignOut}>
      <Fragment key={character.sessionId}>{children(character)}</Fragment>
    </NetworkScreen>
  );
}

function SignOutFailure({ onRetry }: { readonly onRetry: (() => void) | undefined }) {
  const { t } = useLocale();
  return (
    <StatusMessage kind="error">
      <p>{t('networkSignIn.signOutFailed')}</p>
      <HudButton variant="main" onClick={onRetry}>
        {t('common.retry')}
      </HudButton>
    </StatusMessage>
  );
}
