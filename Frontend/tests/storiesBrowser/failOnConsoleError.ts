import { afterEach, beforeEach, expect, vi } from 'vitest';

beforeEach(() => {
  vi.spyOn(console, 'error');
});

afterEach(() => {
  const logged = vi.mocked(console.error).mock.calls;
  vi.restoreAllMocks();
  expect(logged).toEqual([]);
});
