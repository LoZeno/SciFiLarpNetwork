import { useEffect, useRef, useState } from 'react';
import { ApiError } from '../api/client';
import { ClientRequests, isRefusal, type RecordCommand } from '../api/clientRequests';
import type { SirenAction, SirenEntity } from '../api/siren';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { findAction } from '../networks/characterSession';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { ChallengeKeySender } from './ChallengeKeySender';
import type { PanelCleanUps } from './PanelCleanUps';
import {
  closeStart,
  giveUpChallenge,
  loadChallenge,
  loadChallenges,
  nothingToTrackCode,
  readChallenge,
  startedChallengeHref,
  type ChallengeTarget,
  type HackingChallenge,
  type TargetOutcome,
} from './hackingChallenge';

export type ChallengeStage =
  | { readonly state: 'loading' }
  | {
      readonly state: 'ready';
      readonly isStarting: boolean;
      /** The code of the error that refused the last start. */
      readonly failure: string | null;
      /** The wait before a start is possible; `null` for none. */
      readonly cooldownSeconds: number | null;
      /** The player came back to it from the end of a challenge. */
      readonly isAnotherTry: boolean;
    }
  | {
      readonly state: 'playing';
      readonly challenge: HackingChallenge;
      readonly isLate: boolean;
      readonly isTimeOver: boolean;
    }
  | { readonly state: 'opened' }
  | { readonly state: 'failed'; readonly cooldownSeconds: number | null }
  /** The server refused to go on, for example because the target has changed. */
  | { readonly state: 'refused'; readonly code: string }
  | { readonly state: 'unanswered'; readonly retry: () => void };

const ready: Extract<ChallengeStage, { state: 'ready' }> = {
  state: 'ready',
  isStarting: false,
  failure: null,
  cooldownSeconds: null,
  isAnotherTry: false,
};

/** A challenge of which no answer has told the end yet. */
interface UnsettledChallenge {
  readonly href: string;
  /** Ends it when the player leaves; `null` for one they go on with later. */
  readonly giveUp: SirenAction | null;
}

/** Refusals because of the target, after which the server has no challenge of it to go on with. */
const targetRefusals: readonly string[] = ['errors.challengeTargetChanged', nothingToTrackCode];

/** Stands for the empty answer to a start that opened its target without a challenge. */
const openedAtOnce: SirenEntity = { class: ['opened-target'] };

/**
 * Plays the challenges of one target against the server (CROSSCUT-03, SPEC-64).
 * @param continued The address of a challenge that already runs, to go on with at once.
 * @param onOpened Called as soon as the target is open, unless the player has left.
 * @param cleanUps What the panels before this one still have to finish, and where this one leaves what it has to.
 */
export function useHackingChallenge({
  target,
  challengesHref,
  continued,
  isLostAccess,
  onOpened,
  cleanUps,
}: {
  readonly target: ChallengeTarget;
  readonly challengesHref: string;
  readonly continued: string | null;
  readonly isLostAccess: (code: string) => boolean;
  readonly onOpened: () => void;
  readonly cleanUps: PanelCleanUps;
}) {
  const client = useDeviceApiClient();
  const [stage, setStage] = useState<ChallengeStage>(
    continued === null ? ready : { state: 'loading' },
  );
  const isShown = useRef(true);
  const sender = useRef<ChallengeKeySender | null>(null);
  const closeAction = useRef<SirenAction | null>(null);
  const lastStart = useRef<RecordCommand | null>(null);
  const unsettled = useRef<UnsettledChallenge | null>(null);
  /** The latest request that starts, loads or gives up a challenge, which may still be under way when the player leaves. */
  const lastWork = useRef<Promise<void>>(Promise.resolve());
  const wasOpened = useRef(false);
  const closedStarts = useRef(0);
  const [requests] = useState(
    () =>
      new ClientRequests(
        async (action, values) =>
          (await client.submitAction(action, values, { mayGiveUp: true })) ?? openedAtOnce,
        async (kind, requestId) => {
          if (closeAction.current === null) {
            throw new Error('A start is closed only after one was sent.');
          }
          const closed = await closeStart(client, closeAction.current, kind, requestId);
          closedStarts.current += 1;
          return closed;
        },
      ),
  );

  function work(request: Promise<void>) {
    lastWork.current = request;
  }

  function show(next: ChallengeStage) {
    if (isShown.current) {
      setStage(next);
    }
  }

  /** @param retry What to do when the player asks again after no answer. */
  function showFailure(error: unknown, retry: () => void) {
    const code = errorCodeOf(error);
    if (targetRefusals.includes(code)) {
      unsettled.current = null;
    }
    if (!isShown.current || isLostAccess(code)) {
      return;
    }
    show(isRefusal(error) ? { state: 'refused', code } : { state: 'unanswered', retry });
  }

  function showOpened() {
    wasOpened.current = true;
    if (isShown.current) {
      setStage({ state: 'opened' });
      onOpened();
    }
  }

  function showEnd({ outcome, cooldownSeconds }: HackingChallenge) {
    unsettled.current = null;
    if (outcome === 'succeeded') {
      showOpened();
    } else {
      show({ state: 'failed', cooldownSeconds });
    }
  }

  function play(challenge: HackingChallenge) {
    if (challenge.outcome !== 'running') {
      showEnd(challenge);
      return;
    }
    if (!isShown.current) {
      if (unsettled.current?.giveUp === null) {
        unsettled.current = null;
      }
      return;
    }
    const change = (values: Partial<Extract<ChallengeStage, { state: 'playing' }>>) =>
      setStage((current) => (current.state === 'playing' ? { ...current, ...values } : current));
    sender.current?.stop();
    sender.current = new ChallengeKeySender(client, challenge, {
      onAnswer: (answer) => {
        if (answer.outcome === 'running') {
          change({ challenge: answer });
        } else {
          showEnd(answer);
        }
      },
      onLate: (isLate) => change({ isLate }),
      onRefused: (error) => showFailure(error, () => work(resume(challenge.href))),
      onSilence: () => show({ state: 'unanswered', retry: () => work(resume(challenge.href)) }),
    });
    setStage({ state: 'playing', challenge, isLate: false, isTimeOver: false });
  }

  async function resume(href: string) {
    unsettled.current ??= { href, giveUp: null };
    show({ state: 'loading' });
    try {
      play(await loadChallenge(client, href));
    } catch (error: unknown) {
      showFailure(error, () => work(resume(href)));
    }
  }

  async function goOnWith(earlierStart: SirenEntity) {
    takeClosedStart(earlierStart);
    if (unsettled.current === null) {
      showOpened();
    } else {
      await resume(unsettled.current.href);
    }
  }

  /** Remembers what a start had done whose answer was lost. */
  function takeClosedStart(closedStart: SirenEntity) {
    const href = startedChallengeHref(closedStart);
    if (href === null) {
      wasOpened.current = true;
    } else {
      unsettled.current = { href, giveUp: findAction(closedStart, 'give-up') };
    }
  }

  async function start(plugCode: string) {
    unsettled.current = null;
    setStage({ ...ready, isStarting: true });
    try {
      await cleanUps.done;
      if (!isShown.current) {
        return;
      }
      const challenges = await loadChallenges(client, challengesHref);
      if (!isShown.current) {
        return;
      }
      closeAction.current = challenges.closeStart;
      const command: RecordCommand = {
        kind: 'start',
        subject: target.id,
        action: challenges.start,
        values: { target: target.kind, targetId: target.id, plugCode },
      };
      lastStart.current = command;
      const settled = await requests.settle(command);
      if (settled !== null) {
        await goOnWith(settled.result);
        return;
      }
      if (!isShown.current) {
        return;
      }
      const answer = await requests.send(command);
      if (answer === openedAtOnce) {
        showOpened();
      } else {
        const challenge = readChallenge(answer);
        unsettled.current = { href: challenge.href, giveUp: challenge.giveUp };
        play(challenge);
      }
    } catch (error: unknown) {
      await showStartFailure(error);
    }
  }

  async function showStartFailure(error: unknown) {
    const code = errorCodeOf(error);
    if (!isShown.current || isLostAccess(code)) {
      return;
    }
    if (targetRefusals.includes(code)) {
      show({ state: 'refused', code });
    } else if (
      code === 'errors.challengeCooldown' &&
      error instanceof ApiError &&
      error.retryAfterSeconds !== null
    ) {
      show({ ...ready, cooldownSeconds: error.retryAfterSeconds });
    } else if (code === 'errors.challengeRunning') {
      await goOnWithRunning();
    } else {
      show({ ...ready, failure: code });
    }
  }

  /** Another start is refused while a challenge runs; when it is for this very target, the player goes on with it. */
  async function goOnWithRunning() {
    const { running } = await loadChallenges(client, challengesHref).catch(() => ({
      running: null,
    }));
    if (running?.target.kind === target.kind && running.target.id === target.id) {
      await resume(running.href);
    } else {
      show({ ...ready, failure: 'errors.challengeRunning' });
    }
  }

  async function giveUpOn(challenge: HackingChallenge) {
    if (challenge.giveUp === null) {
      return;
    }
    show({ state: 'loading' });
    try {
      showEnd(await giveUpChallenge(client, challenge.giveUp));
    } catch (error: unknown) {
      showFailure(error, () => work(giveUpOn(challenge)));
    }
  }

  useEffect(() => {
    isShown.current = true;
    return () => {
      isShown.current = false;
      sender.current?.stop();
    };
  }, []);

  /** A panel opened again while it folds away can get another `continued`, which must not stop its game. */
  const resumeRef = useRef(resume);
  resumeRef.current = resume;
  useEffect(() => {
    if (continued !== null) {
      work(resumeRef.current(continued));
    }
  }, [continued]);

  /**
   * A start without an answer must not leave a challenge running that the player never saw.
   * @returns whether there was one, so that the server does nothing more for it.
   */
  async function closeLastStart(): Promise<boolean> {
    const closedBefore = closedStarts.current;
    const settled =
      lastStart.current === null
        ? null
        : await requests.settle(lastStart.current, { evenIfSame: true });
    if (settled !== null) {
      takeClosedStart(settled.result);
    }
    return closedStarts.current > closedBefore;
  }

  /** Ends or asks for the challenge whose end is not known yet. */
  async function finish(): Promise<TargetOutcome> {
    if (!(await closeLastStart().catch(() => false))) {
      await lastWork.current;
    }
    try {
      await closeLastStart();
      if (unsettled.current !== null) {
        const { href, giveUp } = unsettled.current;
        const last = await (giveUp === null
          ? loadChallenge(client, href)
          : giveUpChallenge(client, giveUp));
        wasOpened.current = last.outcome === 'succeeded';
      }
    } catch (error: unknown) {
      return targetRefusals.includes(errorCodeOf(error)) ? 'notOpened' : 'unknown';
    }
    return wasOpened.current ? 'opened' : 'notOpened';
  }

  const finishRef = useRef(finish);
  finishRef.current = finish;
  useEffect(() => {
    cleanUps.enter(isShown);
    return () => cleanUps.leave(isShown, () => finishRef.current());
  }, [cleanUps]);

  return {
    stage,
    start: (plugCode: string) => {
      work(start(plugCode));
    },
    press: (key: string) => sender.current?.press(key),
    endTime: () => {
      setStage((current) =>
        current.state === 'playing' ? { ...current, isTimeOver: true } : current,
      );
      sender.current?.endTime();
    },
    giveUp: () => {
      if (stage.state === 'playing') {
        sender.current?.stop();
        const { href, giveUp } = stage.challenge;
        unsettled.current = { href, giveUp };
        work(giveUpOn(stage.challenge));
      }
    },
    prepare: () => setStage({ ...ready, isAnotherTry: true }),
    endCooldown: () => setStage(ready),
  };
}
