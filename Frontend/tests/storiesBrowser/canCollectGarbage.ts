import { beforeAll, expect } from 'vitest';

/** Without it, the stories that use `forgetFinishedAnimations` would pass without testing anything (SPEC-62). */
beforeAll(() => {
  expect(globalThis).toHaveProperty('gc');
});
