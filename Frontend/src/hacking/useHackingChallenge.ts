import { useCallback, useEffect, useRef, useState } from 'react';
import { ApiError } from '../api/client';
import { ClientRequests, isRefusal, type RecordCommand } from '../api/clientRequests';
import type { SirenAction, SirenEntity } from '../api/siren';
import { useDeviceApiClient } from '../device/useDeviceApiClient';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { ChallengeKeySender } from './ChallengeKeySender';
import {
  closeStart,
  giveUpChallenge,
  giveUpStarted,
  loadChallenge,
  loadChallenges,
  readChallenge,
  startedChallengeHref,
  type ChallengeTarget,
  type HackingChallenge,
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

/** Stands for the empty answer to a start that opened its target without a challenge. */
const openedAtOnce: SirenEntity = { class: ['opened-target'] };

/**
 * Plays the challenges of one target against the server (CROSSCUT-03, SPEC-64).
 * @param continued The address of a challenge that already runs, to go on with at once.
 * @param onOpened Called as soon as the target is open, unless the player has left.
 * @param onGone Called after the player has left, once no request of this panel can change a challenge any more.
 * It is told whether the target was opened, also when that was answered too late for `onOpened`.
 */
export function useHackingChallenge({
  target,
  challengesHref,
  continued,
  isLostAccess,
  onOpened,
  onGone,
}: {
  readonly target: ChallengeTarget;
  readonly challengesHref: string;
  readonly continued: string | null;
  readonly isLostAccess: (code: string) => boolean;
  readonly onOpened: () => void;
  readonly onGone: (wasOpened: boolean) => void;
}) {
  const client = useDeviceApiClient();
  const [stage, setStage] = useState<ChallengeStage>(
    continued === null ? ready : { state: 'loading' },
  );
  const isShown = useRef(true);
  const sender = useRef<ChallengeKeySender | null>(null);
  const closeAction = useRef<SirenAction | null>(null);
  const lastStart = useRef<RecordCommand | null>(null);
  /** The start of the challenge that runs in this panel, until it ends or the player gives it up. */
  const runningStart = useRef<SirenEntity | null>(null);
  /** The latest start or give-up, which may still be under way when the player leaves. */
  const lastWork = useRef<Promise<void>>(Promise.resolve());
  const wasOpened = useRef(false);
  const onGoneRef = useRef(onGone);
  onGoneRef.current = onGone;
  const [requests] = useState(
    () =>
      new ClientRequests(
        async (action, values) =>
          (await client.submitAction(action, values, { mayGiveUp: true })) ?? openedAtOnce,
        (kind, requestId) => {
          if (closeAction.current === null) {
            throw new Error('A start is closed only after one was sent.');
          }
          return closeStart(client, closeAction.current, kind, requestId);
        },
      ),
  );

  const giveUpUnseen = useCallback(
    async (started: SirenEntity) => {
      const ended = await giveUpStarted(client, started);
      if (ended?.outcome === 'succeeded') {
        wasOpened.current = true;
      }
    },
    [client],
  );

  function show(next: ChallengeStage) {
    if (isShown.current) {
      setStage(next);
    }
  }

  /** @param retry What to do when the player asks again after no answer. */
  function showFailure(error: unknown, retry: () => void) {
    const code = errorCodeOf(error);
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
    runningStart.current = null;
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
      onRefused: (error) => showFailure(error, () => void resume(challenge.href)),
      onSilence: () => show({ state: 'unanswered', retry: () => void resume(challenge.href) }),
    });
    setStage({ state: 'playing', challenge, isLate: false, isTimeOver: false });
  }

  async function resume(href: string) {
    show({ state: 'loading' });
    try {
      play(await loadChallenge(client, href));
    } catch (error: unknown) {
      showFailure(error, () => void resume(href));
    }
  }

  async function goOnWith(earlierStart: SirenEntity) {
    const href = startedChallengeHref(earlierStart);
    if (href === null) {
      showOpened();
    } else {
      await keepOrGiveUp(earlierStart);
      await resume(href);
    }
  }

  /** The panel still takes answers while it folds away, so what it keeps here is given up when it has gone. */
  async function keepOrGiveUp(started: SirenEntity) {
    if (isShown.current) {
      runningStart.current = started;
    } else {
      await giveUpUnseen(started);
    }
  }

  async function start(plugCode: string) {
    setStage({ ...ready, isStarting: true });
    try {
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
        await keepOrGiveUp(answer);
        play(readChallenge(answer));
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
    if (code === 'errors.challengeTargetChanged') {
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
      showFailure(error, () => void giveUpOn(challenge));
    }
  }

  const resumeRef = useRef(resume);
  resumeRef.current = resume;
  useEffect(() => {
    isShown.current = true;
    if (continued !== null) {
      void resumeRef.current(continued);
    }
    return () => {
      isShown.current = false;
      sender.current?.stop();
    };
  }, [continued]);

  useEffect(() => {
    /** A start without an answer must not leave a challenge running that the player never saw. */
    async function closeLastStart() {
      if (lastStart.current !== null) {
        const settled = await requests.settle(lastStart.current, { evenIfSame: true });
        if (settled === null) {
          return;
        }
        if (startedChallengeHref(settled.result) === null) {
          wasOpened.current = true;
        } else {
          await giveUpUnseen(settled.result);
        }
      }
    }

    async function giveUpRunning() {
      const started = runningStart.current;
      runningStart.current = null;
      if (started !== null) {
        await giveUpUnseen(started);
      }
    }

    return () => {
      void Promise.allSettled([closeLastStart(), giveUpRunning(), lastWork.current]).then(() => {
        if (!isShown.current) {
          onGoneRef.current(wasOpened.current);
        }
      });
    };
  }, [giveUpUnseen, requests]);

  return {
    stage,
    start: (plugCode: string) => {
      lastWork.current = start(plugCode);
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
        runningStart.current = null;
        lastWork.current = giveUpOn(stage.challenge);
      }
    },
    prepare: () => setStage({ ...ready, isAnotherTry: true }),
  };
}
