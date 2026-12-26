import { useEffect, useRef, useState } from 'react';
import type { ApiClient } from '../api/client';
import { isRefusal } from '../api/clientRequests';
import { usePageRequests } from '../mailbox/mailboxRequests';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import {
  askForResult,
  cancelActionOf,
  cancelAttempt,
  closeStartRequest,
  failureNowUsesUpCards,
  idsOf,
  readAttempt,
  startCommand,
  usedUpCardIds,
  type BenchCard,
  type Workbench,
  type WorkbenchAttempt,
} from './workbench';

/** Why the result could not be read; a refusal is final, after anything else the player may ask again. */
export interface ResultFailure {
  readonly code: string;
  readonly isFinal: boolean;
}

/** The attempt on screen. */
export interface ShownAttempt {
  readonly attempt: WorkbenchAttempt;
  readonly cardIds: readonly string[];
  readonly failure: ResultFailure | null;
  /** The player asked again after a failure, so the seconds left are not waited for once more. */
  readonly asksNow: boolean;
}

type ChangeBench = (change: (bench: readonly BenchCard[]) => readonly BenchCard[]) => void;

/**
 * Runs one attempt at a time and takes the cards it used up off the bench. The result is asked for after the seconds
 * the server says are left, never by comparing this device's clock with the server's. Leaving the screen cancels the
 * running attempt.
 */
export function useWorkbenchAttempt(
  client: ApiClient,
  changeBench: ChangeBench,
  isLostAccess: (code: string) => boolean,
) {
  const [shown, setShown] = useState<ShownAttempt | null>(null);
  const [isStarting, setIsStarting] = useState(false);
  const [startFailure, setStartFailure] = useState<string | null>(null);
  const [wasToldOfUsingUp, setWasToldOfUsingUp] = useState(false);
  const { requests, close: closeStart } = usePageRequests(client, closeStartRequest);
  const hasLeft = useRef(false);
  const lastAsked = useRef<WorkbenchAttempt | null>(null);
  const latest = useRef({ client, changeBench, isLostAccess, shown });
  latest.current = { client, changeBench, isLostAccess, shown };

  useEffect(() => {
    hasLeft.current = false;
    return () => {
      hasLeft.current = true;
      void cancelAttempt(latest.current.client, latest.current.shown?.attempt.cancel ?? null);
    };
  }, []);

  useEffect(() => {
    if (shown === null || shown.failure !== null || shown.attempt.outcome !== null) {
      return undefined;
    }
    const { attempt, cardIds, asksNow } = shown;
    let active = true;
    const ask = async () => {
      lastAsked.current = attempt;
      try {
        const answer = await askForResult(latest.current.client, attempt);
        takeResult(answer, cardIds, active);
      } catch (error: unknown) {
        latest.current.changeBench(markUsedUp(usedUpCardIds(error)));
        const code = errorCodeOf(error);
        if (active && !latest.current.isLostAccess(code)) {
          setShown({
            attempt,
            cardIds,
            failure: { code, isFinal: isRefusal(error) },
            asksNow: false,
          });
        }
      }
    };
    const timer = setTimeout(() => void ask(), asksNow ? 0 : attempt.secondsLeft * 1000);
    return () => {
      active = false;
      clearTimeout(timer);
    };
  }, [shown]);

  /** The result can overtake the player's Stop. The cards are used up then, so what they made is still told. */
  function takeResult(answer: WorkbenchAttempt, cardIds: readonly string[], isAwaited: boolean) {
    const { outcome } = answer;
    if (outcome?.kind === 'made' || outcome?.kind === 'nothingMadeUsedUp') {
      latest.current.changeBench(without(cardIds));
    }
    const cameAfterStop = outcome !== null && latest.current.shown === null && !hasLeft.current;
    if (isAwaited || cameAfterStop) {
      setShown(running(answer, cardIds));
    }
  }

  /**
   * Cancels the attempt. When its result was asked for but no answer came, it may be complete already, so it is asked
   * for once more. That waits for the cancellation: a result asked for before it could still use up the cards.
   */
  async function stop({ attempt, cardIds, failure }: ShownAttempt): Promise<void> {
    const isCancelled = await cancelAttempt(client, attempt.cancel);
    if (!isCancelled || lastAsked.current !== attempt || failure?.isFinal === true) {
      return;
    }
    try {
      takeResult(await askForResult(client, attempt), cardIds, false);
    } catch {
      // The attempt was stopped in time, so there is nothing to tell.
    }
  }

  async function start(
    workbench: Workbench,
    bench: readonly BenchCard[],
    sawFailureWarning: boolean,
  ): Promise<void> {
    const cardIds = idsOf(bench);
    const command = startCommand(workbench, cardIds, sawFailureWarning);
    closeStart.current = workbench.closeStart;
    setIsStarting(true);
    setStartFailure(null);
    try {
      const settled = await requests.settle(command);
      if (settled !== null) {
        void cancelAttempt(client, cancelActionOf(settled.result));
      }
      const attempt = readAttempt(await requests.send(command));
      if (hasLeft.current) {
        void cancelAttempt(client, attempt.cancel);
      } else {
        setShown(running(attempt, cardIds));
      }
    } catch (error: unknown) {
      changeBench(markUsedUp(usedUpCardIds(error)));
      const code = errorCodeOf(error);
      if (code === failureNowUsesUpCards) {
        setWasToldOfUsingUp(true);
      }
      if (!hasLeft.current && !isLostAccess(code)) {
        setStartFailure(code);
      }
    }
    setIsStarting(false);
  }

  return {
    shown,
    isStarting,
    /** Why the last start was refused, until the bench changes. */
    startFailure,
    clearStartFailure: () => setStartFailure(null),
    /** The server refused a start because a failure uses up the cards now, which the screen did not say. */
    wasToldOfUsingUp,
    /** Starts an attempt with the cards on the bench. */
    start,
    askAgain(): void {
      setShown((current) =>
        current === null ? null : { ...current, failure: null, asksNow: true },
      );
    },
    /** Puts the attempt away, and cancels it when it still runs. */
    close(): void {
      if (shown !== null) {
        void stop(shown);
      }
      setShown(null);
    },
  };
}

function running(attempt: WorkbenchAttempt, cardIds: readonly string[]): ShownAttempt {
  return { attempt, cardIds, failure: null, asksNow: false };
}

function without(cardIds: readonly string[]) {
  return (bench: readonly BenchCard[]) => bench.filter(({ cardId }) => !cardIds.includes(cardId));
}

function markUsedUp(cardIds: readonly string[]) {
  return (bench: readonly BenchCard[]) =>
    bench.map((card) => (cardIds.includes(card.cardId) ? { ...card, isUsedUp: true } : card));
}
