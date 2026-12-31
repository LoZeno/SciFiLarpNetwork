import { useRef, useState } from 'react';
import { LoadingSign } from '../hud/Crt';
import { HudButton } from '../hud/HudButton';
import { TitledPanel } from '../hud/TitledPanel';
import { useLocale } from '../i18n/LocaleProvider';
import { errorMessageKey } from '../i18n/messages';
import type { QrScanner } from '../scanning/qrScanner';
import { FrontLayer } from '../signedIn/FrontLayer';
import { useAskBeforeGivingUp, useLeaveGame, type GivenUp } from '../signedIn/unsavedText';
import { ChallengeEnd, ChallengeFailed } from './ChallengeEnd';
import { ChallengeStartForm } from './ChallengeStartForm';
import { nothingToTrackCode, type ChallengeTarget, type TargetOutcome } from './hackingChallenge';
import { PanelCleanUps } from './PanelCleanUps';
import { useSessionCleanUp } from './sessionCleanUp';
import { TheatricalHackingSimulation } from './TheatricalHackingSimulation';
import { useHackingChallenge, type ChallengeStage } from './useHackingChallenge';

/** What the player hacks, with no more than they may know about it. */
export interface HackedTarget extends ChallengeTarget {
  readonly name: string;
  /** Its level, only when the server told it because **Show levels to hackers** is on (SPEC-26). */
  readonly level: number | null;
  readonly takesPlug: boolean;
}

/** Texts of a feature whose challenge is no break-in, such as tracking a hacker (SPEC-70). */
export interface ChallengeWords {
  readonly title: string;
  readonly succeeded: string;
  readonly failed: string;
}

interface ChallengePanelProps {
  readonly target: HackedTarget;
  readonly challengesHref: string;
  /** The address of a challenge that already runs, to go on with it instead of starting one. */
  readonly continued?: string | null;
  readonly words?: ChallengeWords;
  /** Reads the plug's card, in place of the camera of the browser. */
  readonly scanner?: QrScanner;
  readonly isLostAccess: (code: string) => boolean;
  /**
   * The target is open, so the feature can go on; the panel still shows it until the player closes it. Not called once
   * the player has left: see `onGone`.
   */
  readonly onOpened: () => void;
  readonly onClose: () => void;
  /**
   * The panel has gone, and its last request is over. Only now does the server tell for sure whether a challenge still
   * runs, so this is when a page may offer to go on with one again. Called once for a panel that was opened again
   * before it had finished, also for another target.
   * @param outcome Also right when the answer came after the player had left. The page loads its target again unless it
   * is `notOpened`.
   */
  readonly onGone: (outcome: TargetOutcome) => void;
}

const givingUp: GivenUp = {
  question: 'hacking.leaveQuestion',
  leave: 'hacking.giveUp',
  stay: 'hacking.keepPlaying',
};

/** The one screen part every hacking feature plays its challenges in, in front of its page (SPEC-64). */
export function HackingChallengeLayer({
  open,
  onGone,
  ...panel
}: ChallengePanelProps & { readonly open: boolean }) {
  const { t } = useLocale();
  const leaveGame = useLeaveGame();
  const onGoneRef = useRef(onGone);
  onGoneRef.current = onGone;
  const session = useSessionCleanUp();
  const [cleanUps] = useState(
    () => new PanelCleanUps(session, (outcome) => onGoneRef.current(outcome)),
  );
  return (
    <FrontLayer
      open={open}
      label={panel.words?.title ?? t('hacking.title')}
      onDismiss={() => leaveGame(panel.onClose)}
    >
      {/* While the panel folds away, another target may be opened, which must not take over its challenge. */}
      <ChallengePanel
        key={`${panel.target.kind} ${panel.target.id}`}
        {...panel}
        cleanUps={cleanUps}
      />
    </FrontLayer>
  );
}

function ChallengePanel({
  target,
  challengesHref,
  continued = null,
  words,
  scanner,
  isLostAccess,
  onOpened,
  onClose,
  cleanUps,
}: Omit<ChallengePanelProps, 'onGone'> & { readonly cleanUps: PanelCleanUps }) {
  const { t } = useLocale();
  const leaveGame = useLeaveGame();
  const { stage, start, press, endTime, giveUp, prepare, endCooldown } = useHackingChallenge({
    target,
    challengesHref,
    continued,
    isLostAccess,
    onOpened,
    cleanUps,
  });
  useAskBeforeGivingUp(stage.state === 'playing', givingUp, giveUp);
  const isOver = !['loading', 'ready', 'playing'].includes(stage.state);

  return (
    <div className="front-panel">
      <TitledPanel title={words?.title ?? t('hacking.title')} className="minigame-panel">
        {stage.state === 'loading' && <LoadingSign />}
        {stage.state === 'ready' && (
          <ChallengeStartForm
            target={target}
            {...(scanner === undefined ? {} : { scanner })}
            starting={stage.isStarting}
            failure={stage.failure}
            cooldownSeconds={stage.cooldownSeconds}
            isAnotherTry={stage.isAnotherTry}
            onStart={start}
            onCooldownOver={endCooldown}
            onCancel={onClose}
          />
        )}
        {stage.state === 'playing' && (
          <TheatricalHackingSimulation
            challenge={{ ...stage.challenge, penaltyCharacters: [], outcome: 'active' }}
            heading={target.name}
            notice={noticeOf(stage, t)}
            onAttempt={(_id, key) => {
              press(key);
              return Promise.resolve({
                hits: stage.challenge.hits,
                penaltyCharacters: [],
                outcome: 'active',
              });
            }}
            onExpired={endTime}
            onGiveUp={() => leaveGame(() => undefined)}
          />
        )}
        {stage.state === 'opened' && (
          <ChallengeEnd kind="success" word={words?.succeeded ?? t('hacking.complete')} />
        )}
        {stage.state === 'failed' && (
          <ChallengeFailed
            word={words?.failed ?? t('hacking.denied')}
            cooldownSeconds={stage.cooldownSeconds}
            onTryAgain={prepare}
          />
        )}
        {stage.state === 'refused' && stage.code === nothingToTrackCode && (
          <ChallengeEnd kind="warning">
            <p>{t(errorMessageKey(stage.code))}</p>
          </ChallengeEnd>
        )}
        {stage.state === 'refused' && stage.code !== nothingToTrackCode && (
          <ChallengeEnd kind="error">
            <p>{t(errorMessageKey(stage.code))}</p>
            <HudButton variant="main" onClick={prepare}>
              {t('hacking.tryAgain')}
            </HudButton>
          </ChallengeEnd>
        )}
        {stage.state === 'unanswered' && (
          <ChallengeEnd kind="error">
            <p>{t('hacking.noAnswer')}</p>
            <HudButton variant="main" onClick={stage.retry}>
              {t('common.retry')}
            </HudButton>
          </ChallengeEnd>
        )}
        {isOver && (
          <div className="form-buttons">
            <HudButton onClick={onClose}>{t('common.close')}</HudButton>
          </div>
        )}
      </TitledPanel>
    </div>
  );
}

function noticeOf(
  { isLate, isTimeOver }: Extract<ChallengeStage, { state: 'playing' }>,
  t: (key: string) => string,
): string | null {
  if (isTimeOver) {
    return t('hacking.sendingLastKeys');
  }
  return isLate ? t('hacking.weakSignal') : null;
}
