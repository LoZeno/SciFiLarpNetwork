/** The game settings the encryption minigame goes by, as they were when the request was opened (SPEC-26). */
export interface EncryptionPace {
  readonly maxKeystrokesPerSecond: number;
  readonly secondsPerLevel: number;
}

/** How long an encryption of this level takes at least. */
export function shortestSeconds({ secondsPerLevel }: EncryptionPace, level: number): number {
  return secondsPerLevel * level;
}

export function encryptionKeys(pace: EncryptionPace, level: number): number {
  return Math.max(1, pace.maxKeystrokesPerSecond * shortestSeconds(pace, level));
}
