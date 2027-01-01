import { useEffect, useRef, useState } from 'react';
import { Navigate, useNavigate, useSearchParams } from 'react-router-dom';
import { deviceNotRegisteredCode, deviceRegistrationPath } from '../device/deviceApi';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { Crt, LoadingLine } from '../hud/Crt';
import { useLocale } from '../i18n/LocaleProvider';
import { hackingAccessPath, type NetworkLook } from '../networks/deviceNetworks';
import { PageStage } from '../signedIn/PageStage';
import { SessionMemory } from '../signedIn/sessionMemory';
import { SignedInScreen } from '../signedIn/SignedInScreen';
import { withoutAsking } from '../signedIn/unsavedText';
import { BreachedNetworkPage, type BreachedPlaces } from './BreachedNetworkPage';
import { nodeSearch, readNodePlace, type GoToNodePlace } from './breachNode';
import { isClosedConnection, type HackingSession } from './hackingSession';
import { NetworkChallenge } from './NetworkChallenge';
import { NodeChallenge } from './NodeChallenge';
import { useHackingSession } from './useHackingSession';

/**
 * The screen of a hacker who has said who they are: the network's challenge, and then the breached network. **Leave** is
 * always in the bar (SPEC-68).
 * @param exitPath Where **Leave** goes.
 * @param onClosed The connection is over, so nothing of the network may stay on screen.
 */
export function HackedNetwork({
  network,
  firstSession,
  exitPath,
  places,
  onClosed,
}: {
  readonly network: NetworkLook;
  readonly firstSession: HackingSession;
  readonly exitPath: string;
  readonly places?: BreachedPlaces;
  readonly onClosed: () => void;
}) {
  const client = useDeviceApiClient();
  const navigate = useNavigate();
  const [isLeaving, setIsLeaving] = useState(false);

  /**
   * The page changes even when the server did not answer: a sign-in screen ends the session too, and a remote breach that
   * is left alone soon ends by itself.
   */
  async function leave({ leave: action }: HackingSession) {
    setIsLeaving(true);
    await client.submitAction(action, {}, { mayGiveUp: true }).catch(() => null);
    navigate(exitPath, { replace: true, state: withoutAsking() });
  }

  if (isLeaving) {
    return (
      <SignedInScreen network={network} offersAbout={false}>
        <Crt state="on">
          <LoadingLine />
        </Crt>
      </SignedInScreen>
    );
  }

  return (
    <LiveConnection
      network={network}
      firstSession={firstSession}
      {...(places === undefined ? {} : { places })}
      onLeave={(session) => void leave(session)}
      onClosed={onClosed}
    />
  );
}

function LiveConnection({
  network: firstNetwork,
  firstSession,
  places,
  onLeave,
  onClosed,
}: {
  readonly network: NetworkLook;
  readonly firstSession: HackingSession;
  readonly places?: BreachedPlaces;
  readonly onLeave: (session: HackingSession) => void;
  readonly onClosed: () => void;
}) {
  const { t } = useLocale();
  const navigate = useNavigate();
  const [search, setSearch] = useSearchParams();
  const nodePlace = readNodePlace(search);
  const goToNodePlace: GoToNodePlace = (place, options) => setSearch(nodeSearch(place), options);
  const { session, check } = useHackingSession(firstSession, isLostAccess);

  function isLostAccess(code: string): boolean {
    if (isClosedConnection(code)) {
      onClosed();
      return true;
    }
    if (code === deviceNotRegisteredCode) {
      navigate(deviceRegistrationPath, { replace: true, state: withoutAsking() });
      return true;
    }
    return false;
  }

  // Another tab replaced the connection by one of the other kind, which has a page of its own.
  const isReplaced = (session.remoteNetwork === null) !== (firstSession.remoteNetwork === null);
  const onClosedRef = useRef(onClosed);
  onClosedRef.current = onClosed;
  useEffect(() => {
    if (isReplaced) {
      onClosedRef.current();
    }
  }, [isReplaced]);

  // A remote breach moves on to another network on this same page, so the address may still name a thing of the first one.
  const [placeNetworkId, setPlaceNetworkId] = useState(firstSession.networkId);
  const isPlaceOfAnother =
    !isReplaced && session.remoteNetwork !== null && session.networkId !== placeNetworkId;
  const hasPlace = search.toString() !== '';
  const clearPlace = () => setSearch({}, { replace: true, state: withoutAsking() });
  const clearPlaceRef = useRef(clearPlace);
  clearPlaceRef.current = clearPlace;
  useEffect(() => {
    if (isPlaceOfAnother && hasPlace) {
      clearPlaceRef.current();
    } else if (isPlaceOfAnother) {
      setPlaceNetworkId(session.networkId);
    }
  }, [isPlaceOfAnother, hasPlace, session.networkId]);

  if (isReplaced || isPlaceOfAnother) {
    return null;
  }

  const network = session.remoteNetwork ?? firstNetwork;
  if (session.networkId !== network.networkId) {
    // A hacker went on to another network in another tab; opening a sign-in screen here would end that session.
    return <Navigate to={hackingAccessPath(session.networkCode)} replace state={withoutAsking()} />;
  }

  const { breachHref, challengesHref } = session;
  return (
    <SignedInScreen
      network={network}
      offersAbout={false}
      exit={{ label: t('breach.leave'), onExit: () => onLeave(session) }}
    >
      <SessionMemory key={session.sessionId}>
        <NetworkChallenge
          network={network}
          session={session}
          isLostAccess={isLostAccess}
          onChanged={() => void check()}
        >
          {(challenge) => (
            <NodeChallenge challengesHref={challengesHref} isLostAccess={isLostAccess}>
              {(hacking) => (
                <PageStage
                  address={
                    breachHref === null
                      ? 'protected'
                      : `breached ${nodePlace.isPlanting ? 'planting' : ''} ${nodePlace.storyId ?? ''} ${nodePlace.nodeId ?? ''} ${nodePlace.fileId ?? ''} ${nodePlace.messageId ?? ''}`
                  }
                >
                  {breachHref === null ? (
                    challenge
                  ) : (
                    <BreachedNetworkPage
                      breachHref={breachHref}
                      challengesHref={challengesHref}
                      nodePlace={nodePlace}
                      onNodePlace={goToNodePlace}
                      hacking={hacking}
                      {...(places === undefined ? {} : { places })}
                      isLostAccess={isLostAccess}
                    />
                  )}
                </PageStage>
              )}
            </NodeChallenge>
          )}
        </NetworkChallenge>
      </SessionMemory>
    </SignedInScreen>
  );
}
