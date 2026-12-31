import { useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useLoad } from '../api/useLoad';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { HackingChallengeLayer, type HackedTarget } from '../hacking/HackingChallengeLayer';
import type { ChallengeTarget, TargetOutcome } from '../hacking/hackingChallenge';
import { RunningChallengeOffer } from '../hacking/RunningChallengeOffer';
import { LoadingLine } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { useLocale } from '../i18n/LocaleProvider';
import { remoteHackingPath } from '../networks/deviceNetworks';
import { LoadFailure } from '../networks/PlayerShell';
import { loadRemoteNetworks, useRemoteBreachEnded, type RemoteNetwork } from './remoteNetworks';

/** What the server calls a network that is played for (CROSSCUT-03). */
const networkTargetKind = 'network';

interface Challenge {
  readonly target: HackedTarget;
  /** The address of a challenge that already runs; `null` to start one. */
  readonly running: string | null;
}

function targetOf({ networkId, name, protectionLevel }: RemoteNetwork): HackedTarget {
  return {
    kind: networkTargetKind,
    id: networkId,
    name,
    level: protectionLevel,
    takesPlug: false,
  };
}

/** **Remote hacking** on the Computer screen: the networks that a bridge leads to (SPEC-50). */
export function RemoteHackingSection({
  networksHref,
  challengesHref,
  networkCode,
  isLostAccess,
}: {
  readonly networksHref: string;
  readonly challengesHref: string;
  readonly networkCode: string;
  readonly isLostAccess: (code: string) => boolean;
}) {
  const { t } = useLocale();
  const client = useDeviceApiClient();
  const navigate = useNavigate();
  const [attempt, setAttempt] = useState(0);
  const load = useLoad(() => loadRemoteNetworks(client, networksHref), attempt);
  const [, setHasEnded] = useRemoteBreachEnded();
  const [challenge, setChallenge] = useState<Challenge | null>(null);
  const [isPlaying, setIsPlaying] = useState(false);
  const [isGone, setIsGone] = useState(true);
  const failedCode = load.state === 'failed' ? load.code : null;
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;

  useEffect(() => {
    if (failedCode !== null) {
      isLostAccessRef.current(failedCode);
    }
  }, [failedCode]);

  // The panel also ends when the player leaves the page, who must then stay where they went.
  const isShown = useRef(true);
  useEffect(() => {
    isShown.current = true;
    return () => {
      isShown.current = false;
    };
  }, []);

  const enter = () => navigate(remoteHackingPath(networkCode));
  const { networks, open } = load.state === 'loaded' ? load.value : { networks: [], open: null };
  const closed = networks.filter(({ networkId }) => networkId !== open?.networkId);

  function play(target: HackedTarget, running: string | null) {
    setHasEnded(false);
    setChallenge({ target, running });
    setIsGone(false);
    setIsPlaying(true);
  }

  /** Its bridge may be gone, and the list may not be there yet; then the target has only the name of its kind. */
  function knownTarget({ kind, id }: ChallengeTarget): HackedTarget | null {
    if (kind !== networkTargetKind) {
      return null;
    }
    const known = networks.find(({ networkId }) => networkId === id);
    return targetOf(
      known ?? { networkId: id, name: t('hackingTargets.network'), protectionLevel: null },
    );
  }

  function onGone(outcome: TargetOutcome) {
    if (!isShown.current) {
      return;
    }
    if (outcome === 'opened') {
      enter();
      return;
    }
    setIsGone(true);
    // The bridge may be gone, or the network opened by an answer that never came.
    setAttempt((count) => count + 1);
  }

  return (
    <section className="hud-stack" aria-label={t('computer.remoteHacking')}>
      <h3>{t('computer.remoteHacking')}</h3>
      <p>{t('computer.remoteHackingHelp')}</p>
      {isGone && !isPlaying && (
        <RunningChallengeOffer
          challengesHref={challengesHref}
          nameOf={(target) => knownTarget(target)?.name ?? null}
          isLostAccess={isLostAccess}
          onContinue={({ target, href }) => {
            const known = knownTarget(target);
            if (known !== null) {
              play(known, href);
            }
          }}
        />
      )}
      {load.state === 'loading' && <LoadingLine />}
      {failedCode !== null && (
        <LoadFailure code={failedCode} onRetry={() => setAttempt((count) => count + 1)} />
      )}
      {open !== null && (
        <div className="form-buttons">
          <HudButton variant="main" onClick={enter}>
            {t('computer.returnToNetwork').replace('{0}', () => open.name)}
          </HudButton>
        </div>
      )}
      {load.state === 'loaded' && networks.length === 0 && open === null && (
        <p role="status">{t('computer.noBridge')}</p>
      )}
      {closed.length > 0 && (
        <div className="form-buttons">
          {closed.map((network) => (
            <HudButton key={network.networkId} onClick={() => play(targetOf(network), null)}>
              {t('computer.hackNetwork').replace('{0}', () => network.name)}
            </HudButton>
          ))}
        </div>
      )}
      {challenge !== null && (
        <HackingChallengeLayer
          open={isPlaying}
          target={challenge.target}
          challengesHref={challengesHref}
          continued={challenge.running}
          isLostAccess={isLostAccess}
          onOpened={() => undefined}
          onClose={() => setIsPlaying(false)}
          onGone={onGone}
        />
      )}
    </section>
  );
}
