import { renderHook } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { useKeystrokeCap } from '../../src/hacking/useKeystrokeCap';

const cap = 3;
const seconds = 60;

/** Types steadily for a minute, and says how many keys counted. */
function countAt(keysPerSecond: number): number {
  let now = 1_000;
  vi.spyOn(performance, 'now').mockImplementation(() => now);
  const { result } = renderHook(() => useKeystrokeCap(cap));
  let counted = 0;
  for (let key = 0; key < keysPerSecond * seconds; key++) {
    now = 1_000 + (key * 1_000) / keysPerSecond;
    counted += result.current() ? 1 : 0;
  }
  return counted;
}

describe('Keystroke cap (SPEC-73)', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it.each([3, 3.1, 3.5, 4.5, 5, 8])('counts at least the cap at %d keys a second', (rate) => {
    expect(countAt(rate)).toBeGreaterThanOrEqual(cap * seconds);
  });

  it.each([3, 3.1, 3.5, 4.5, 5, 8])(
    'counts at most one second of saved keys more at %d keys a second',
    (rate) => {
      expect(countAt(rate)).toBeLessThanOrEqual(cap * seconds + cap);
    },
  );

  it('counts every key below the cap', () => {
    expect(countAt(2)).toBe(2 * seconds);
  });

  it('has nothing saved up when a game goes on', () => {
    vi.spyOn(performance, 'now').mockReturnValue(1_000);
    const { result } = renderHook(() => useKeystrokeCap(cap, true));

    expect(result.current()).toBe(false);
  });
});
