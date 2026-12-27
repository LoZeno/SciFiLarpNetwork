import { useEffect, useRef, useState } from 'react';
import type { ApiClient } from '../api/client';
import { isRefusal, newRequestId } from '../api/clientRequests';
import type { SirenAction, SirenEntity } from '../api/siren';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import type { CodeSource } from '../scanning/CodeEntry';
import type { ResultFailure } from './ResultFailureMessage';

/** Something the server gives the result of only after a wait. */
export interface WaitedRun {
  readonly href: string;
  /** How long the server still waits, by its own clock. */
  readonly secondsLeft: number;
  /** The action that stops it; `null` once it is complete. */
  readonly stop: SirenAction | null;
}

/** One start with an entered code; a retry after a lost answer carries the same request id. */
export interface CodeStart {
  readonly requestId: string;
  readonly source: CodeSource;
  readonly code: string;
}

/** The run on screen. */
export interface ShownRun<Run extends WaitedRun> {
  readonly run: Run;
  readonly failure: ResultFailure | null;
  /** The player asked again after a failure, so the seconds left are not waited for once more. */
  readonly asksNow: boolean;
}

/**
 * Keeps one run at a time. The result is asked for after the seconds the server says are left, never by comparing this
 * device's clock with the server's. Leaving the screen stops the run.
 *
 * @param readRun Reads the server's answer; it throws an `ApiError` when it cannot.
 */
export function useWaitedResult<Run extends WaitedRun>(
  client: ApiClient,
  readRun: (entity: SirenEntity) => Run,
  isLostAccess: (code: string) => boolean,
) {
  const [shown, setShown] = useState<ShownRun<Run> | null>(null);
  const unanswered = useRef<CodeStart | null>(null);
  const hasLeft = useRef(false);
  const latest = useRef({ client, readRun, isLostAccess, shown });
  latest.current = { client, readRun, isLostAccess, shown };

  useEffect(() => {
    hasLeft.current = false;
    return () => {
      hasLeft.current = true;
      if (latest.current.shown !== null) {
        stopRun(latest.current.client, latest.current.shown.run);
      }
    };
  }, []);

  useEffect(() => {
    if (shown === null || shown.failure !== null || shown.run.stop === null) {
      return undefined;
    }
    const { run, asksNow } = shown;
    let active = true;
    const ask = async () => {
      try {
        const answer = latest.current.readRun(await latest.current.client.getResource(run.href));
        if (active) {
          setShown(started(answer));
        }
      } catch (error: unknown) {
        const code = errorCodeOf(error);
        if (active && !latest.current.isLostAccess(code)) {
          setShown({ run, failure: { code, isFinal: isRefusal(error) }, asksNow: false });
        }
      }
    };
    const timer = setTimeout(() => void ask(), asksNow ? 0 : Math.max(1, run.secondsLeft) * 1000);
    return () => {
      active = false;
      clearTimeout(timer);
    };
  }, [shown]);

  return {
    shown,
    /**
     * Starts a run; the same code after a lost answer repeats the same start.
     * @param submit Sends the start and returns the server's answer.
     */
    async start(
      code: string,
      source: CodeSource,
      submit: (start: CodeStart) => Promise<SirenEntity>,
    ): Promise<Run> {
      const request =
        unanswered.current?.code === code && unanswered.current.source === source
          ? unanswered.current
          : { requestId: newRequestId(), source, code };
      unanswered.current = request;
      try {
        const run = readRun(await submit(request));
        unanswered.current = null;
        if (hasLeft.current) {
          stopRun(client, run);
        }
        return run;
      } catch (error: unknown) {
        if (isRefusal(error)) {
          unanswered.current = null;
        }
        throw error;
      }
    },
    show(run: Run): void {
      setShown(started(run));
    },
    askAgain(): void {
      setShown((current) =>
        current === null ? null : { ...current, failure: null, asksNow: true },
      );
    },
    /** Puts the run away, and stops it when it has not ended. */
    close(): void {
      if (shown !== null) {
        stopRun(client, shown.run);
      }
      setShown(null);
    },
  };
}

function started<Run extends WaitedRun>(run: Run): ShownRun<Run> {
  return { run, failure: null, asksNow: false };
}

/** One that cannot be stopped only runs to its end unseen, so a failure is not reported. */
function stopRun(client: ApiClient, { stop }: WaitedRun): void {
  if (stop !== null) {
    client.submitAction(stop, {}, { mayGiveUp: true }).catch(() => undefined);
  }
}
