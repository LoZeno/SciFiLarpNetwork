import { expect, it } from 'vitest';

const sources = import.meta.glob<string>('../../src/**/*.{ts,tsx}', {
  query: '?raw',
  import: 'default',
  eager: true,
});

/** The browser story `NextCodeAfterClosing` shows what happens to an animation that is not kept (SPEC-62). */
it('is the only place that starts an animation', () => {
  const starting = Object.keys(sources).filter((path) => sources[path]!.includes('.animate('));

  expect(starting).toEqual(['../../src/hud/animate.ts']);
});
