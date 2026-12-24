import { cleanup, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { newsNow, newsStory, type FakeNews } from '../../stories/fakeApi/fakeNews';
import { press, settle } from '../mailbox/openMailbox';
import {
  controlTime,
  failNextFeedReads,
  feedReaders,
  feedReads,
  headlines,
  homePath,
  newsPagePath,
  openNews,
  passSeconds,
} from './openNews';

const noNews = 'There is no news right now.';
const fiveWeeks = 5 * 7 * 24 * 3600;

function startingIn(news: FakeNews, seconds: number) {
  return newsStory({ startsAtUtc: news.timeIn(seconds), endsAtUtc: news.timeIn(seconds + 9000) });
}

function endingIn(news: FakeNews, seconds: number) {
  return newsStory({ endsAtUtc: news.timeIn(seconds) });
}

const older = newsStory({
  storyId: 'story-old',
  title: 'Market day',
  startsAtUtc: '2026-05-28T07:15:00Z',
});
const newer = newsStory({
  storyId: 'story-new',
  title: 'Harbour closed',
  startsAtUtc: '2026-06-01T11:00:00Z',
});

describe('News updates without reloading (WEBFORM-36)', () => {
  afterEach(() => {
    cleanup();
    vi.useRealTimers();
    vi.unstubAllGlobals();
    window.localStorage.clear();
  });

  it('shows a story published while the feed is open', async () => {
    const world = openNews();
    await screen.findByText(noNews);
    await settle();

    world.news.publish(newsStory());
    world.live.signalFeedChanged();

    expect(await headlines()).toEqual(['Fleet arrives']);
  });

  it('does not read the feed again for an inbox signal', async () => {
    const world = openNews();
    await screen.findByText(noNews);
    await settle();
    const before = feedReads(world);

    world.live.signalInboxChanged();
    await settle();

    expect(feedReads(world)).toBe(before);
  });

  it('shows a story published while the connection was down', async () => {
    const world = openNews();
    await screen.findByText(noNews);
    await settle();
    world.live.goDown();
    world.news.publish(newsStory());
    world.live.signalFeedChanged();

    world.live.comeBack();

    expect(await headlines()).toEqual(['Fleet arrives']);
  });

  it('reads the feed once for each reader when the connection comes back by itself', async () => {
    const world = openNews();
    await screen.findByText(noNews);
    await settle();
    const before = feedReads(world);

    world.live.reconnect();
    await settle();

    expect(feedReads(world)).toBe(before + feedReaders);
  });

  it.each([
    { device: 'right', deviceNow: newsNow },
    { device: 'two days ahead', deviceNow: '2026-06-03T12:00:00Z' },
    { device: 'two days behind', deviceNow: '2026-05-30T12:00:00Z' },
  ])('shows a scheduled story at its start on a device whose clock is $device', async (clock) => {
    controlTime(clock.deviceNow);
    openNews((news) => [startingIn(news, 600)]);
    await screen.findByText(noNews);
    await passSeconds(1);

    await passSeconds(601);

    expect(await headlines()).toEqual(['Fleet arrives']);
  });

  it('does not show a scheduled story before its start', async () => {
    controlTime();
    openNews((news) => [startingIn(news, 600)]);
    await screen.findByText(noNews);
    await passSeconds(1);

    await passSeconds(570);

    expect(screen.queryByText('Fleet arrives')).toBeNull();
  });

  it('takes an ended story away at its end', async () => {
    controlTime();
    openNews((news) => [endingIn(news, 600)]);
    await headlines();
    await passSeconds(1);

    await passSeconds(601);

    expect(await screen.findByText(noNews)).toBeDefined();
  });

  it('shows a story scheduled while a feed with nothing coming was open', async () => {
    controlTime();
    const world = openNews();
    await screen.findByText(noNews);
    await passSeconds(1);
    world.news.publish(startingIn(world.news, 600));
    world.live.signalFeedChanged();

    await passSeconds(601);

    expect(await headlines()).toEqual(['Fleet arrives']);
  });

  it('reads the feed no more often than hourly for a story beyond the browser timer limit', async () => {
    controlTime();
    const world = openNews((news) => [startingIn(news, fiveWeeks)]);
    await screen.findByText(noNews);
    await passSeconds(1);
    const before = feedReads(world);

    await passSeconds(3601);
    await passSeconds(3601);
    await passSeconds(3601);

    expect(feedReads(world)).toBe(before + 3 * feedReaders);
  });

  it('never reads the feed again by itself when nothing is coming', async () => {
    controlTime();
    const world = openNews();
    await screen.findByText(noNews);
    await passSeconds(1);
    const before = feedReads(world);

    await passSeconds(24 * 3600);

    expect(feedReads(world)).toBe(before);
  });

  it('waits at least five seconds before it reads the feed again', async () => {
    controlTime();
    const world = openNews((news) => [startingIn(news, 3)]);
    await screen.findByText(noNews);
    await passSeconds(1);
    const before = feedReads(world);

    await passSeconds(3.5);

    expect(feedReads(world)).toBe(before);
  });

  it('tries again by itself after a failed read, and keeps the headlines meanwhile', async () => {
    controlTime();
    const world = openNews([older]);
    await headlines();
    await passSeconds(1);
    world.news.publish(newer);
    failNextFeedReads(world, { status: 500, code: 'errors.requestFailed' });
    world.live.signalFeedChanged();
    await screen.findByText('Market day');
    await screen.findByRole('button', { name: 'Retry' });

    await passSeconds(31);

    expect(await headlines()).toEqual(['Harbour closed', 'Market day']);
  });

  it('keeps the open story when the feed is read again', async () => {
    const world = openNews([older], { path: `${newsPagePath}?story=story-old` });
    await screen.findByRole('dialog', { name: 'News' });
    await settle();
    world.news.publish(newer);
    world.live.signalFeedChanged();
    await waitFor(async () => expect(await headlines()).toHaveLength(2));

    expect(screen.getByRole('heading', { name: 'Market day' })).toBeDefined();
  });

  it('gives an open story its place beside a new one', async () => {
    const world = openNews([older], { path: `${newsPagePath}?story=story-old` });
    await screen.findByRole('dialog', { name: 'News' });
    await settle();
    world.news.publish(newer);
    world.live.signalFeedChanged();
    await waitFor(async () => expect(await headlines()).toHaveLength(2));

    await press('Previous');

    expect(await screen.findByRole('heading', { name: 'Harbour closed' })).toBeDefined();
  });

  describe('an open story that was edited', () => {
    const openPath = { path: `${newsPagePath}?story=story-old` };

    it('shows its new text when another device read the edit first', async () => {
      const world = openNews([{ ...older, readVersion: 1 }], openPath);
      await screen.findByText('tonight');
      await settle();

      world.news.edit('story-old', { body: 'Fresh fruit.' });
      world.news.answer('POST', '/api/v1/device/news/story-old/read', { version: 2 });
      world.live.signalFeedChanged();

      expect(await screen.findByText('Fresh fruit.')).toBeDefined();
    });

    it('shows its new text by itself after a failed read', async () => {
      controlTime();
      const world = openNews([{ ...older, readVersion: 1 }], openPath);
      await screen.findByText('tonight');
      await passSeconds(1);
      world.news.edit('story-old', { body: 'Fresh fruit.' });
      world.news.interrupt('GET /:id', { status: 500, code: 'errors.requestFailed' });
      world.live.signalFeedChanged();
      await passSeconds(1);

      await passSeconds(31);

      expect(await screen.findByText('Fresh fruit.')).toBeDefined();
    });

    it('is tried again after each failed read', async () => {
      controlTime();
      const world = openNews([{ ...older, readVersion: 1 }], openPath);
      await screen.findByText('tonight');
      await passSeconds(1);
      world.news.edit('story-old', { body: 'Fresh fruit.' });
      world.news.interrupt('GET /:id', { status: 500, code: 'errors.requestFailed' });
      world.news.interrupt('GET /:id', { status: 500, code: 'errors.requestFailed' });
      world.live.signalFeedChanged();
      await passSeconds(1);

      await passSeconds(31);
      await passSeconds(31);

      expect(await screen.findByText('Fresh fruit.')).toBeDefined();
    });

    it('is marked read by itself when the first try is lost', async () => {
      controlTime();
      const world = openNews([{ ...older, readVersion: 1 }], openPath);
      await screen.findByText('tonight');
      await passSeconds(1);
      world.news.edit('story-old', { body: 'Fresh fruit.' });
      world.news.interrupt('POST /:id/read', 'requestLost');
      world.live.signalFeedChanged();
      await screen.findByText('Fresh fruit.');
      await passSeconds(1);

      await passSeconds(31);

      expect(world.news.stories[0]?.readVersion).toBe(2);
    });
  });

  it.each([
    { name: 'Previous', title: 'Third' },
    { name: 'Next', title: 'First' },
  ])(
    'keeps the place of an ended story among those with its start, so $name leads to $title',
    async ({ name, title }) => {
      controlTime();
      openNews(
        (news) => [
          newsStory({ storyId: 'story-1', title: 'First' }),
          { ...endingIn(news, 600), storyId: 'story-2', title: 'Second' },
          newsStory({ storyId: 'story-3', title: 'Third' }),
        ],
        { path: `${newsPagePath}?story=story-2` },
      );
      await screen.findByText('tonight');
      await passSeconds(1);
      await passSeconds(601);
      await screen.findByText('Ended');

      await press(name);

      expect(await screen.findByRole('heading', { name: title })).toBeDefined();
    },
  );

  describe('a story that ends while it is open', () => {
    async function openAndEnd() {
      controlTime();
      const world = openNews((news) => [older, endingIn(news, 600), newer], {
        path: `${newsPagePath}?story=story-fleet`,
      });
      await screen.findByText('tonight');
      await passSeconds(1);
      await passSeconds(601);
      await screen.findByText('Ended');
      return world;
    }

    it('stays readable, with a notice', async () => {
      await openAndEnd();

      expect(screen.getByText('tonight')).toBeDefined();
    });

    it.each([
      { name: 'Previous', title: 'Harbour closed' },
      { name: 'Next', title: 'Market day' },
    ])('keeps its place, so $name leads to $title', async ({ name, title }) => {
      await openAndEnd();

      await press(name);

      expect(await screen.findByRole('heading', { name: title })).toBeDefined();
    });
  });
});

describe('News tile on Home (WEBFORM-36, WEBFORM-38)', () => {
  afterEach(() => {
    cleanup();
    vi.useRealTimers();
    vi.unstubAllGlobals();
    window.localStorage.clear();
  });

  it.each([
    { unread: 2, locale: 'en', title: 'News', text: 'News: 2 unread' },
    { unread: 0, locale: 'en', title: 'News', text: 'News: no unread' },
    { unread: 2, locale: 'it', title: 'Notizie', text: 'Notizie: 2 da leggere' },
    { unread: 0, locale: 'it', title: 'Notizie', text: 'Notizie: niente da leggere' },
  ])('shows "$text" in $locale', async ({ unread, locale, title, text }) => {
    openNews([older, newer].slice(0, unread), { path: homePath, locale, title });

    expect(await screen.findByRole('link', { name: text })).toBeDefined();
  });

  it('counts a story when it starts', async () => {
    controlTime();
    openNews((news) => [startingIn(news, 600)], { path: homePath });
    await screen.findByRole('link', { name: 'News: no unread' });
    await passSeconds(1);

    await passSeconds(601);

    expect(await screen.findByRole('link', { name: 'News: 1 unread' })).toBeDefined();
  });

  it('stops counting a story when it ends', async () => {
    controlTime();
    openNews((news) => [endingIn(news, 600)], { path: homePath });
    await screen.findByRole('link', { name: 'News: 1 unread' });
    await passSeconds(1);

    await passSeconds(601);

    expect(await screen.findByRole('link', { name: 'News: no unread' })).toBeDefined();
  });

  it('stops counting a story read on another device', async () => {
    const world = openNews([older], { path: homePath });
    await screen.findByRole('link', { name: 'News: 1 unread' });
    await settle();

    world.news.answer('POST', '/api/v1/device/news/story-old/read', { version: 1 });
    world.live.signalFeedChanged();

    expect(await screen.findByRole('link', { name: 'News: no unread' })).toBeDefined();
  });

  it('leads to the news', async () => {
    openNews([], { path: homePath });

    expect(
      (await screen.findByRole('link', { name: 'News: no unread' })).getAttribute('href'),
    ).toBe(newsPagePath);
  });
});
