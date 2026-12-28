import { useEffect, useRef, useState } from 'react';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { HudButton } from '../hud/HudButton';
import { StatusMessage } from '../hud/StatusMessage';
import { useLocale } from '../i18n/LocaleProvider';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { loadChallenges, type ChallengeTarget, type RunningChallenge } from './hackingChallenge';
import { useSessionCleanUp } from './sessionCleanUp';
import { useCountdown } from './useCountdown';

/**
 * Offers to go on with a challenge that still runs, for example after the browser was reloaded (SPEC-64). It shows
 * nothing when none runs, when its time is over, when it is for a target of another page, or when the server does not
 * answer. It asks the server once, after every panel that has gone has finished, so a page takes it away while a
 * challenge panel is open, and puts it back in the panel's `onGone`.
 */
export function RunningChallengeOffer({
  challengesHref,
  nameOf,
  isLostAccess,
  onContinue,
}: {
  readonly challengesHref: string;
  /** The name of a target of this page, or `null` for any other. */
  readonly nameOf: (target: ChallengeTarget) => string | null;
  readonly isLostAccess: (code: string) => boolean;
  readonly onContinue: (running: RunningChallenge) => void;
}) {
  const client = useDeviceApiClient();
  const cleanUp = useSessionCleanUp();
  const [running, setRunning] = useState<RunningChallenge | null>(null);
  const isLostAccessRef = useRef(isLostAccess);
  isLostAccessRef.current = isLostAccess;

  useEffect(() => {
    let active = true;
    async function load() {
      await cleanUp.done;
      if (!active) {
        return;
      }
      try {
        const { running: found } = await loadChallenges(client, challengesHref);
        if (active) {
          setRunning(found);
        }
      } catch (error: unknown) {
        if (active) {
          isLostAccessRef.current(errorCodeOf(error));
        }
      }
    }
    void load();
    return () => {
      active = false;
    };
  }, [client, cleanUp, challengesHref]);

  const name = running === null ? null : nameOf(running.target);
  return running === null || name === null ? null : (
    <Offer
      name={name}
      secondsLeft={running.secondsLeft}
      onContinue={() => onContinue(running)}
      onOver={() => setRunning(null)}
    />
  );
}

function Offer({
  name,
  secondsLeft,
  onContinue,
  onOver,
}: {
  readonly name: string;
  readonly secondsLeft: number;
  readonly onContinue: () => void;
  /** The time of the challenge is over, so there is nothing left to go on with. */
  readonly onOver: () => void;
}) {
  const { t } = useLocale();
  useCountdown(secondsLeft, true, onOver);
  return (
    <StatusMessage kind="warning">
      <p>{t('hacking.stillRunning').replace('{0}', name)}</p>
      <HudButton variant="main" onClick={onContinue}>
        {t('hacking.continue')}
      </HudButton>
    </StatusMessage>
  );
}
