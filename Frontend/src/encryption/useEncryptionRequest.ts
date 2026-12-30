import { useEffect, useRef, useState } from 'react';
import { ApiError, type ApiClient } from '../api/client';
import { isRefusal } from '../api/clientRequests';
import { errorCodeOf } from '../networks/useDeviceNetworks';
import { useIsLeaving } from '../signedIn/PageStage';
import {
  cancelEncryptionRequest,
  readEncryptionRequest,
  type EncryptionRequest,
} from './encryptionRequest';

/** How long an open pop-over waits between two checks of its request. */
export const encryptionCheckIntervalMs = 3_000;

/** Why no request could be created; a refusal stays until the player changes something. */
export interface CreationFailure {
  readonly code: string;
  readonly isRefused: boolean;
}

export interface EncryptionRequesting {
  readonly request: EncryptionRequest | null;
  readonly failure: CreationFailure | null;
  /** Asks for a new request, with a new code. */
  readonly start: () => void;
  /** Checks the request now instead of waiting for the next check. */
  readonly refresh: () => void;
  /** Gives the request up, also one that is still being created. */
  readonly cancel: () => void;
  /** The request was used, so there is nothing left to check or to cancel. */
  readonly finish: () => void;
}

/**
 * The encryption request of an open pop-over: created when it opens, unless one is `held` from before, and then
 * checked every few seconds. The caller holds it, since a message keeps it while its pop-over is closed.
 * @param isPaused Stops the checks while a confirmation is on its way, or got no answer: a request it used up would
 * look expired.
 * @param onRefused Receives the error the server refused to create a request with.
 */
export function useEncryptionRequest({
  client,
  held,
  hold,
  create,
  isPaused,
  isLostAccess,
  onRefused,
}: {
  readonly client: ApiClient;
  readonly held: EncryptionRequest | null;
  readonly hold: (request: EncryptionRequest | null) => void;
  readonly create: () => Promise<EncryptionRequest>;
  readonly isPaused: boolean;
  readonly isLostAccess: (code: string) => boolean;
  readonly onRefused?: (error: unknown) => void;
}): EncryptionRequesting {
  const isLeaving = useIsLeaving();
  const [failure, setFailure] = useState<CreationFailure | null>(null);
  const [refreshes, setRefreshes] = useState(0);
  /** Counts the requests asked for, so that the late answer of one given up is not shown. */
  const round = useRef(0);
  const isDone = useRef(false);
  const checksNow = useRef(true);
  const latest = useRef({ held, hold, create, isLostAccess, onRefused });
  latest.current = { held, hold, create, isLostAccess, onRefused };

  const start = useRef(() => {
    round.current += 1;
    const mine = round.current;
    isDone.current = false;
    latest.current.hold(null);
    setFailure(null);
    latest.current.create().then(
      (created) => {
        if (mine !== round.current) {
          // A helper is at work on one that was gone on with, so it stays kept.
          if (!created.isStarted) {
            cancelEncryptionRequest(client, created);
          }
          return;
        }
        checksNow.current = false;
        latest.current.hold(created);
      },
      (error: unknown) => {
        const code = errorCodeOf(error);
        if (mine !== round.current || latest.current.isLostAccess(code)) {
          return;
        }
        setFailure({ code, isRefused: isRefusal(error) });
        if (isRefusal(error)) {
          latest.current.onRefused?.(error);
        }
      },
    );
  }).current;

  useEffect(() => {
    if (!isLeaving && (latest.current.held === null || isDone.current)) {
      start();
    }
  }, [isLeaving, start]);

  useEffect(() => {
    if (isPaused) {
      checksNow.current = true;
      return undefined;
    }
    if (held === null || held.state === 'over' || isLeaving || isDone.current) {
      return undefined;
    }
    let active = true;
    const check = async () => {
      try {
        const answer = await readEncryptionRequest(client, held.href);
        if (active) {
          latest.current.hold(answer);
        }
      } catch (error: unknown) {
        if (active && !latest.current.isLostAccess(errorCodeOf(error))) {
          const isGone = error instanceof ApiError && error.status === 404;
          // A copy, so that a check without an answer is followed by another one.
          latest.current.hold(isGone ? { ...held, state: 'over' } : { ...held });
        }
      }
    };
    const timer = setTimeout(
      () => {
        checksNow.current = false;
        void check();
      },
      checksNow.current ? 0 : encryptionCheckIntervalMs,
    );
    return () => {
      active = false;
      clearTimeout(timer);
    };
  }, [client, held, isLeaving, isPaused, refreshes]);

  return {
    request: held,
    failure,
    start,
    refresh() {
      checksNow.current = true;
      setRefreshes((count) => count + 1);
    },
    cancel() {
      round.current += 1;
      if (held !== null && !isDone.current) {
        cancelEncryptionRequest(client, held);
      }
      isDone.current = true;
    },
    finish() {
      isDone.current = true;
    },
  };
}
