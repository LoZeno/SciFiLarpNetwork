/** The game settings that decide a simulated hacking challenge (SPEC-26). */
export interface ChallengeSettings {
  readonly requiredHitsBase: number;
  readonly requiredHitsPerDifficulty: number;
  readonly durationBaseSeconds: number;
  readonly durationSecondsPerLevel: number;
}

export const defaultChallengeSettings: ChallengeSettings = {
  requiredHitsBase: 4,
  requiredHitsPerDifficulty: 1,
  durationBaseSeconds: 44,
  durationSecondsPerLevel: 12,
};

const maximumDurationSeconds = 3600;

export function requiredHits(settings: ChallengeSettings, difficulty: number): number {
  return Math.max(1, settings.requiredHitsBase + settings.requiredHitsPerDifficulty * difficulty);
}

/** @param effectiveLevel Counts with at most two decimals. Half a second is rounded up. */
export function durationSeconds(settings: ChallengeSettings, effectiveLevel: number): number {
  // In whole hundredths, since a product such as 50 × 1.15 falls just short of its half.
  const levelHundredths = Math.round(effectiveLevel * 100);
  const seconds =
    (settings.durationBaseSeconds * 100 + settings.durationSecondsPerLevel * levelHundredths) / 100;
  return Math.min(maximumDurationSeconds, Math.round(seconds));
}
