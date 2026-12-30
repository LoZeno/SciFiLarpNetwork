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

interface Reading {
  readonly answer: Promise<LessProtectedCopy | null>;
  failed: boolean;
}

/** The inbox a message is read in, as the page knows it. */
export interface ReadInbox {
  readonly level: number;
  /** Whether nothing has changed in the inbox since its level was read. */
  readonly isUpToDate: boolean;
}

const noInbox: ReadInbox = { level: 0, isUpToDate: true };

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

/** The warning of an open message or file, and whether a level changed since it was read. */
export interface LessProtectedCopyWarning {
  readonly copy: LessProtectedCopy | null;
  /** Whether a level changed and the server has not said yet what that means for a copy. */
  readonly isOutOfDate: () => boolean;
  /** Waits for the answer of the server, and asks again when it could not be reached the last time. */
  readonly latest: () => Promise<LessProtectedCopy | null>;
}

/**
 * The warning of the message or file that is open, asked for again when the level of the Storage changes meanwhile.
 * @param href The message or file.
 * @param first The warning it was opened with.
 * @param inbox The inbox of a message, whose level counts too; left out for a file.
 */
export function useLessProtectedCopy(
  client: ApiClient,
  href: string,
  first: LessProtectedCopy | null,
  inbox = noInbox,
): LessProtectedCopyWarning {
  const [copy, setCopy] = useState(first);
  /** The last question to the server, until it is answered; it stays when it failed. */
  const reading = useRef<Reading | null>(null);

  function read(): Reading {
    const mine: Reading = {
      answer: client.getResource(href).then(readLessProtectedCopy),
      failed: false,
    };
    reading.current = mine;
    mine.answer.then(
      (answer) => {
        if (reading.current === mine) {
          reading.current = null;
          setCopy(answer);
        }
      },
      // Nothing to say yet: the player hears of it only when a copy is saved.
      () => {
        mine.failed = true;
      },
    );
    return mine;
  }

  async function latest(): Promise<LessProtectedCopy | null> {
    const known = reading.current;
    // While the inbox is out of date, a read that has begun may be older than its change.
    const mine = known === null || known.failed || !inbox.isUpToDate ? read() : known;
    try {
      const answer = await mine.answer;
      return isReplaced(mine) ? await latest() : answer;
    } catch (error: unknown) {
      if (isReplaced(mine)) {
        return latest();
      }
      throw error;
    }
  }

  function isReplaced(mine: Reading): boolean {
    return reading.current !== null && reading.current !== mine;
  }

  const readAgain = useRef(read);
  readAgain.current = read;
  useLiveSignal('storage', () => void readAgain.current());

  const shownLevel = useRef(inbox.level);
  useEffect(() => {
    if (shownLevel.current !== inbox.level) {
      shownLevel.current = inbox.level;
      readAgain.current();
    }
  }, [inbox.level]);

  return { copy, isOutOfDate: () => reading.current !== null || !inbox.isUpToDate, latest };
}
