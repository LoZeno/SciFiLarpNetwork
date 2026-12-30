import { composeStories, composeStory, setProjectAnnotations } from '@storybook/react-vite';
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
  readonly play?: unknown;
}

const storyModules = import.meta.glob<StoryModule>('../../stories/**/*.stories.tsx', {
  eager: true,
});

const server = setupServer();
const annotations = setProjectAnnotations(preview);

beforeAll(async () => {
  // jsdom draws nothing: it gives every element an empty box, but has no box at all for a range.
  Range.prototype.getBoundingClientRect ??= () => document.body.getBoundingClientRect();
  server.listen({ onUnhandledFrame: 'error' });
  setFakeBackend(server);
  await annotations.beforeAll();
});

afterEach(() => {
  cleanup();
  document.body.innerHTML = '';
  vi.restoreAllMocks();
});

afterAll(async () => {
  await takeDownLastStory();
  server.close();
});

/**
 * Storybook takes a story down only when the next one runs. The last one would go on, with its clock and its
 * connection, and React would fail when the test page is gone before it.
 */
async function takeDownLastStory(): Promise<void> {
  await composeStory({ render: () => <></> }, {}).run();
  await new Promise((resolve) => setTimeout(resolve));
}

describe.each(Object.entries(storyModules))('%s', (_path, storyModule) => {
  const stories = Object.entries(composeStories(storyModule)) as [string, RunnableStory][];

  it.each(stories)('%s has a play function, so a wrong fake answer fails it', (_name, story) => {
    expect(typeof story.play).toBe('function');
  });

  it.each(stories)('%s renders without errors', async (_name, story) => {
    const consoleError = vi.spyOn(console, 'error');

    await story.run();

    expect(consoleError.mock.calls).toEqual([]);
  });
});
