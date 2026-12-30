import { unreadable } from '../identification/cardIdentification';

/** A level that can be given, with the shortest time its minigame takes, as the server worked it out (SPEC-73). */
export interface EncryptionChoice {
  readonly level: number;
  readonly seconds: number;
}

/** One playing of the minigame, which can be gone on with later. */
export interface EncryptionGame {
  /** The server's name for it, another one for each character. */
  readonly gameId: string;
  readonly choice: EncryptionChoice;
  readonly maxKeystrokesPerSecond: number;
}

export function encryptionKeys({ choice, maxKeystrokesPerSecond }: EncryptionGame): number {
  return Math.max(1, maxKeystrokesPerSecond * choice.seconds);
}

/** @throws when `value` is no list of choices. */
export function readChoices(value: unknown): readonly EncryptionChoice[] {
  if (!Array.isArray(value)) {
    throw unreadable();
  }
  return value.map((choice: unknown) => {
    const { level, seconds } = (choice ?? {}) as Readonly<Record<string, unknown>>;
    if (typeof level !== 'number' || typeof seconds !== 'number') {
      throw unreadable();
    }
    return { level, seconds };
  });
}

/** The choice for `level`, or the highest one when there is no such level. */
export function choiceOf(
  choices: readonly EncryptionChoice[],
  level: number | null,
): EncryptionChoice | null {
  return choices.find((choice) => choice.level === level) ?? choices.at(-1) ?? null;
}
