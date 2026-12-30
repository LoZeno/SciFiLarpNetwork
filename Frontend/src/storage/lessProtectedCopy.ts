import type { SirenEntity } from '../api/siren';
import type { LevelChange } from '../encryption/encryptionRequest';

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
