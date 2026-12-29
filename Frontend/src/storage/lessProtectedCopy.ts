import { useEffect, useRef, useState } from 'react';
import type { ApiClient } from '../api/client';
import type { SirenEntity } from '../api/siren';
import type { LevelChange } from '../encryption/encryptionRequest';
import { useLiveSignal } from '../liveUpdates/LiveSignals';

/** A copy saved to the Storage would be less protected than what it is made of (SPEC-69). */
export interface LessProtectedCopy {
  /** From the level of the source to the Storage's; `null` when the player may not see levels. */
  readonly levels: LevelChange | null;
}

/** What the server says of a copy of the message or file in `entity`; `null` when there is nothing to warn about. */
export function readLessProtectedCopy({ properties }: SirenEntity): LessProtectedCopy | null {
  const value = properties?.lessProtectedCopy;
  if (typeof value !== 'object' || value === null) {
    return null;
  }
  const { levelBefore, levelAfter } = value as Readonly<Record<string, unknown>>;
  return {
    levels:
      typeof levelBefore === 'number' && typeof levelAfter === 'number'
        ? { levelBefore, levelAfter }
        : null,
  };
}

/**
 * The warning of the message or file that is open, asked for again when the level of the Storage changes meanwhile.
 * @param href The message or file.
 * @param first The warning it was opened with.
 * @param inboxLevel The level of the inbox a message is read in, which counts too.
 */
export function useLessProtectedCopy(
  client: ApiClient,
  href: string,
  first: LessProtectedCopy | null,
  inboxLevel = 0,
): LessProtectedCopy | null {
  const [copy, setCopy] = useState(first);
  const round = useRef(0);
  const readAgain = useRef(() => undefined as void);
  readAgain.current = () => {
    round.current += 1;
    const mine = round.current;
    client.getResource(href).then(
      (entity) => {
        if (mine === round.current) {
          setCopy(readLessProtectedCopy(entity));
        }
      },
      // The warning stays as it is; whatever is asked for next reports what is wrong.
      () => undefined,
    );
  };
  useLiveSignal('storage', () => readAgain.current());

  const shownLevel = useRef(inboxLevel);
  useEffect(() => {
    if (shownLevel.current !== inboxLevel) {
      shownLevel.current = inboxLevel;
      readAgain.current();
    }
  }, [inboxLevel]);

  useEffect(
    () => () => {
      round.current += 1;
    },
    [],
  );
  return copy;
}
