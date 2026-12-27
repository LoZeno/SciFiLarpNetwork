import { describe, expect, it } from 'vitest';
import {
  defaultChallengeSettings,
  durationSeconds,
  requiredHits,
} from '../../src/hacking/challengeRules';

describe('challenge rules (SPEC-26)', () => {
  it.each([
    [1, 5],
    [2, 6],
    [3, 7],
    [4, 8],
    [8, 12],
    [10, 14],
    [1_000_000, 1_000_004],
  ])('asks at difficulty %d for %d hits', (difficulty, hits) => {
    expect(requiredHits(defaultChallengeSettings, difficulty)).toBe(hits);
  });

  it('asks for at least one hit', () => {
    const settings = {
      ...defaultChallengeSettings,
      requiredHitsBase: 0,
      requiredHitsPerDifficulty: 0,
    };

    expect(requiredHits(settings, 4)).toBe(1);
  });

  it.each([
    [1, 56],
    [1.5, 62],
    [2, 68],
    [3, 80],
    [4, 92],
    [8, 140],
    [1_000_000, 3600],
  ])('gives level %d %d seconds', (level, seconds) => {
    expect(durationSeconds(defaultChallengeSettings, level)).toBe(seconds);
  });

  it.each([
    [10, 1.04, 10],
    [10, 1.05, 11],
    [10, 1.25, 13],
    [50, 1.15, 58],
  ])('rounds half a second up (%d seconds for each of %d levels)', (perLevel, level, seconds) => {
    const settings = {
      ...defaultChallengeSettings,
      durationBaseSeconds: 0,
      durationSecondsPerLevel: perLevel,
    };

    expect(durationSeconds(settings, level)).toBe(seconds);
  });
});
