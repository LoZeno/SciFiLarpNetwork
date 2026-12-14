import { composeStories, setProjectAnnotations } from '@storybook/react-vite';
import type { Store_CSFExports } from 'storybook/internal/types';
import { cleanup } from '@testing-library/react';
import { setupServer } from 'msw/node';
import { afterAll, afterEach, beforeAll, describe, expect, it, vi } from 'vitest';
import preview from '../../.storybook/preview';
import { setFakeBackend } from '../../stories/fakeApi/fakeBackend';

type StoryModule = Store_CSFExports;

/** The part of a composed story the test uses. */
interface RunnableStory {
  run(): Promise<void>;
}

const storyModules = import.meta.glob<StoryModule>('../../stories/**/*.stories.tsx', {
  eager: true,
});

const server = setupServer();
const annotations = setProjectAnnotations(preview);

beforeAll(async () => {
  server.listen({ onUnhandledFrame: 'error' });
  setFakeBackend(server);
  await annotations.beforeAll();
});

afterEach(() => {
  cleanup();
  document.body.innerHTML = '';
  vi.restoreAllMocks();
});

afterAll(() => server.close());

describe.each(Object.entries(storyModules))('%s', (_path, storyModule) => {
  it.each(Object.entries(composeStories(storyModule)) as [string, RunnableStory][])(
    '%s renders without errors',
    async (_name, story) => {
      const consoleError = vi.spyOn(console, 'error');

      await story.run();

      expect(consoleError.mock.calls).toEqual([]);
    },
  );
});
