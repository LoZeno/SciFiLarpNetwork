import { act, screen } from '@testing-library/react';
import { vi } from 'vitest';
import type { Interruption } from '../../stories/fakeApi/fakeContacts';
import {
  FakeNews,
  newsFeature,
  newsNow,
  newsPath,
  type FakeNewsStory,
} from '../../stories/fakeApi/fakeNews';
import { createWorld, openApp, requestsTo, type MailboxWorld } from '../mailbox/openMailbox';

export const newsPagePath = '/networks/public/news';
export const homePath = '/networks/public/home';

export interface NewsOptions {
  readonly path?: string;
  readonly locale?: string;
  /** The feature's name, as the server translates it. */
  readonly title?: string;
  /** Absent for a character without Access Cybersecurity. */
  readonly cybersecurityLevel?: number;
}

/**
 * Opens the app as a signed-in character whose network has these stories, given or made with the fake server's news.
 * The server's clock is its own: `newsNow`, whatever the device's shows.
 */
export function openNews(
  stories: readonly FakeNewsStory[] | ((news: FakeNews) => readonly FakeNewsStory[]) = [],
  {
    path = newsPagePath,
    locale = 'en',
    title = newsFeature.title,
    cybersecurityLevel,
  }: NewsOptions = {},
): MailboxWorld {
  const news = new FakeNews(
    typeof stories === 'function' ? [] : stories,
    newsNow,
    cybersecurityLevel,
  );
  if (typeof stories === 'function') {
    stories(news).forEach((story) => news.publish(story));
  }
  const world = createWorld({ news, features: [{ ...newsFeature, title }] });
  openApp(world, path, locale);
  return world;
}

/** Fake timers that also run with real time, so waiting for the page still works. */
export function controlTime(deviceNow: string = newsNow): void {
  vi.useFakeTimers({ shouldAdvanceTime: true });
  vi.setSystemTime(new Date(deviceNow));
}

export async function passSeconds(seconds: number): Promise<void> {
  await act(async () => {
    await vi.advanceTimersByTimeAsync(seconds * 1000);
  });
}

/** The news page or the Home tile, and the notice in the top bar: each reads the feed for itself (SPEC-61). */
export const feedReaders = 2;

/** Every reader's next read of the feed fails. */
export function failNextFeedReads(world: MailboxWorld, failure: Interruption): void {
  for (let reader = 0; reader < feedReaders; reader += 1) {
    world.news.interrupt('GET', failure);
  }
}

export function feedReads(world: MailboxWorld): number {
  return requestsTo(world, 'GET', new RegExp(`^${newsPath}$`)).length;
}

/** The headlines' titles, in the order shown. */
export async function headlines(): Promise<readonly (string | null)[]> {
  const list = await screen.findByRole('list', { name: 'Headlines', hidden: true });
  return [...list.querySelectorAll('.mailbox-row-title')].map((title) => title.textContent);
}
