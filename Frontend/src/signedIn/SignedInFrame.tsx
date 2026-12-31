import { useEffect, useState, type ReactNode } from 'react';
import { Navigate, useLocation, useNavigate, useOutlet, useParams } from 'react-router-dom';
import {
  breachAlertsRelation,
  liveUpdatesRelation,
  mailboxRelation,
  newsFeedRelation,
  type SirenAction,
} from '../api/siren';
import { deviceNotRegisteredCode, deviceRegistrationPath } from '../device/deviceApi';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { Crt, LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { LiveConnection, LiveSignals } from '../liveUpdates/LiveSignals';
import { DraftUnloadWarning } from '../mailbox/DraftUnloadWarning';
import type { NavigationArea } from '../navigation/NavigationPane';
import {
  characterFeatureRoutes,
  readCharacterFeatures,
  type CharacterFeatureRoute,
} from '../networks/characterFeatures';
import {
  characterHomePath,
  characterLink,
  characterSessionEndedCode,
  endCharacterSession,
  type SignedInCharacter,
  type SignInArrival,
  type SignInLocationState,
} from '../networks/characterSession';
import { networkSignInPath, remoteHackingPath } from '../networks/deviceNetworks';
import { useLastNetwork } from '../networks/lastNetworks';
import { LoadFailure, PlayerShell } from '../networks/PlayerShell';
import { useCharacterSession } from '../networks/useCharacterSession';
import { useDeviceNetworks } from '../networks/useDeviceNetworks';
import { NewArrivalsNotice } from '../arrivals/NewArrivalsNotice';
import { PageStage } from './PageStage';
import { SessionMemory, useMemoryOf } from './sessionMemory';
import { SignedInScreen } from './SignedInScreen';
import { SignedInCharacterContext } from './signedInCharacter';
import { withoutAsking } from './unsavedText';

function arrivalState(arrival: SignInArrival): SignInLocationState {
  return { arrival };
}

type SignOut =
  | { readonly state: 'none' }
  | { readonly state: 'sending' }
  /**
   * Only the session that could not be ended stays hidden, not a later one on the same device. `startedOn` is the
   * address where the player pressed Sign out, which says that it failed.
   */
  | { readonly state: 'failed'; readonly sessionId: string; readonly startedOn: string };

/**
 * Signs the character out of this device, then opens the network's sign-in screen in place of the page, so going
 * back does not return to it (WEBFORM-26).
 */
function useSignOut(code: string) {
  const client = useDeviceApiClient();
  const navigate = useNavigate();
  const [signOut, setSignOut] = useState<SignOut>({ state: 'none' });

  async function send(endSession: SirenAction, sessionId: string, startedOn: string) {
    setSignOut({ state: 'sending' });
    try {
      await endCharacterSession(client, endSession);
      navigate(networkSignInPath(code), {
        replace: true,
        state: withoutAsking(arrivalState('signedOut')),
      });
    } catch {
      setSignOut({ state: 'failed', sessionId, startedOn });
    }
  }

  return { signOut, send };
}

/**
 * The route around every page of a signed-in character (SPEC-58): it stays in place while the pages inside change.
 * The About page is one of them, but needs no character. Opened directly or from a screen before sign-in, it has the
 * plain frame and does not ask for the device's session, because that may be the previous player's (WEBFORM-38).
 *
 * @param featureRoutes The pages this client has; stories and tests set it to show made-up ones.
 */
export function SignedInFrame({
  featureRoutes = characterFeatureRoutes,
}: {
  readonly featureRoutes?: readonly CharacterFeatureRoute[];
}) {
  const { code } = useParams();
  const page = useOutlet();
  const [lastCode, setLastCode] = useState(code);
  if (code !== undefined && code !== lastCode) {
    setLastCode(code);
  }
  const networkCode = code ?? lastCode;

  return networkCode === undefined ? (
    <PlainAbout>{page}</PlainAbout>
  ) : (
    <LiveSignals key={networkCode}>
      <SignedInNetwork
        code={networkCode}
        isAbout={code === undefined}
        featureRoutes={featureRoutes}
        onNetworkFound={setLastCode}
      >
        {page}
      </SignedInNetwork>
    </LiveSignals>
  );
}

function PlainAbout({ children }: { readonly children: ReactNode }) {
  return <PlayerShell offersAbout={false}>{children}</PlayerShell>;
}

/**
 * Reads the character's session on the network and shows loading and failures, and then `children` in the network's
 * look. Without a valid session it goes back to sign-in; with one on another network it opens that network's
 * character home, because opening a sign-in screen would end it. From the moment the character signs out, `children`
 * are no longer shown, even when signing out fails; only About opened afterwards still is, because it holds nothing of
 * the character. A
 * new session on the same network starts with fresh `children`, without what the previous character typed or kept in
 * the session's memory, such as an unsent message. A remote breach has the look of the breached network and its own bar, so
 * its page brings its own screen, while the session and its memory stay (SPEC-50).
 */
function SignedInNetwork({
  code,
  isAbout,
  featureRoutes,
  onNetworkFound,
  children,
}: {
  readonly code: string;
  readonly isAbout: boolean;
  readonly featureRoutes: readonly CharacterFeatureRoute[];
  readonly onNetworkFound: (code: string) => void;
  readonly children: ReactNode;
}) {
  const { t } = useLocale();
  const { pathname } = useLocation();
  const [loadAttempt, setLoadAttempt] = useState(0);
  const [sessionAttempt, setSessionAttempt] = useState(0);
  const lastNetwork = useLastNetwork(code);
  const networks = useDeviceNetworks(loadAttempt);
  const network =
    networks.state === 'loaded'
      ? networks.networks.find((candidate) => candidate.code === code)
      : undefined;
  const { load: session, check: checkSession } = useCharacterSession(
    network,
    sessionAttempt,
    pathname,
  );
  const { signOut, send } = useSignOut(code);
  const memory = useMemoryOf(
    network !== undefined &&
      session.state === 'loaded' &&
      signOut.state !== 'sending' &&
      !(signOut.state === 'failed' && signOut.sessionId === session.character.sessionId)
      ? session.character.sessionId
      : null,
  );
  const elsewhereCode = session.state === 'elsewhere' ? session.networkCode : null;
  const failedCode =
    networks.state === 'failed' ? networks.code : session.state === 'failed' ? session.code : null;

  useEffect(() => {
    if (isAbout && elsewhereCode !== null) {
      onNetworkFound(elsewhereCode);
    }
  }, [isAbout, elsewhereCode, onNetworkFound]);

  if (network !== undefined && signOut.state === 'sending') {
    return (
      <SignedInScreen network={network} offersAbout={!isAbout}>
        <LoadingLine />
      </SignedInScreen>
    );
  }

  const isNetworkGone = networks.state === 'loaded' && network === undefined;
  if (isAbout && (failedCode !== null || isNetworkGone)) {
    return <PlainAbout>{children}</PlainAbout>;
  }

  if (failedCode === deviceNotRegisteredCode) {
    return <Navigate to={deviceRegistrationPath} replace />;
  }

  if (failedCode === characterSessionEndedCode || isNetworkGone) {
    return <Navigate to={networkSignInPath(code)} replace state={arrivalState('sessionEnded')} />;
  }

  if (elsewhereCode !== null && !isAbout) {
    return <Navigate to={characterHomePath(elsewhereCode)} replace />;
  }

  if (networks.state === 'failed') {
    return (
      <PlayerShell>
        <LoadFailure code={networks.code} onRetry={() => setLoadAttempt((count) => count + 1)} />
      </PlayerShell>
    );
  }

  if (network === undefined) {
    return lastNetwork === undefined ? (
      <PlayerShell offersAbout={!isAbout}>
        <LoadingLine />
      </PlayerShell>
    ) : (
      <SignedInScreen network={lastNetwork} offersAbout={!isAbout}>
        <LoadingLine />
      </SignedInScreen>
    );
  }

  if (session.state !== 'loaded') {
    return (
      <SignedInScreen network={network} offersAbout={!isAbout}>
        <Crt state="on">
          {session.state === 'failed' ? (
            <LoadFailure
              code={session.code}
              onRetry={() => setSessionAttempt((count) => count + 1)}
            />
          ) : (
            <LoadingLine />
          )}
        </Crt>
      </SignedInScreen>
    );
  }

  const { character, endSession } = session;
  const startSignOut =
    endSession === null ? undefined : () => void send(endSession, character.sessionId, pathname);
  if (signOut.state === 'failed' && signOut.sessionId === character.sessionId) {
    return isAbout && signOut.startedOn !== pathname ? (
      <PlainAbout>{children}</PlainAbout>
    ) : (
      <SignedInScreen network={network} offersAbout={!isAbout}>
        <SignOutFailure onRetry={startSignOut} />
      </SignedInScreen>
    );
  }

  const areas: readonly NavigationArea[] = [
    { title: t('navigation.home'), address: characterHomePath(code) },
    ...readCharacterFeatures(character.links, featureRoutes, code),
  ];
  const liveAddress = characterLink(character, liveUpdatesRelation);
  const always = (
    <>
      {liveAddress !== null && <LiveConnection address={liveAddress} checkSession={checkSession} />}
      <DraftUnloadWarning />
    </>
  );
  if (pathname === remoteHackingPath(code)) {
    return (
      <SessionMemory key={character.sessionId} memory={memory}>
        {always}
        <CharacterProvider character={character}>{children}</CharacterProvider>
      </SessionMemory>
    );
  }

  return (
    <SignedInScreen
      network={network}
      offersAbout={!isAbout}
      controls={{ areas, onSignOut: startSignOut }}
      notice={
        <SessionMemory key={character.sessionId} memory={memory}>
          <NewArrivalsNotice
            alertsHref={characterLink(character, breachAlertsRelation)}
            newsHref={characterLink(character, newsFeedRelation)}
            mailboxHref={characterLink(character, mailboxRelation)}
            checkSession={checkSession}
          />
        </SessionMemory>
      }
    >
      <SessionMemory key={character.sessionId} memory={memory}>
        {always}
        <PageStage address={pathname}>
          <CharacterProvider character={character}>{children}</CharacterProvider>
        </PageStage>
      </SessionMemory>
    </SignedInScreen>
  );
}

function CharacterProvider({
  character,
  children,
}: {
  readonly character: SignedInCharacter;
  readonly children: ReactNode;
}) {
  return <SignedInCharacterContext value={character}>{children}</SignedInCharacterContext>;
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
