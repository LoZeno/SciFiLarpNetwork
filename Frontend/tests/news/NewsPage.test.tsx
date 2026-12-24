import { cleanup, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { newsStory } from '../../stories/fakeApi/fakeNews';
import { follow, press, settle } from '../mailbox/openMailbox';
import { failNextFeedReads, headlines, newsPagePath, openNews } from './openNews';

const fleet = newsStory();
const harbour = newsStory({
  storyId: 'story-harbour',
  title: 'Harbour closed',
  displayAuthor: 'Harbour Authority',
  body: 'Nobody leaves.',
  startsAtUtc: '2026-05-30T18:00:00Z',
});
const market = newsStory({
  storyId: 'story-market',
  title: 'Market day',
  body: 'Fresh fruit.',
  startsAtUtc: '2026-05-28T07:15:00Z',
});

const all = [market, fleet, harbour];

function at(storyId: string) {
  return { path: `${newsPagePath}?story=${storyId}` };
}

async function isDisabled(name: string): Promise<boolean> {
  return (await screen.findByRole<HTMLButtonElement>('button', { name })).disabled;
}

describe('News page (WEBFORM-36)', () => {
  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
    window.localStorage.clear();
  });

  it('lists the headlines, newest start first', async () => {
    openNews(all);

    expect(await headlines()).toEqual(['Fleet arrives', 'Harbour closed', 'Market day']);
  });

  it('marks the unread headlines', async () => {
    openNews([fleet, { ...harbour, readVersion: 1 }]);

    await headlines();

    expect(screen.getAllByText('Unread')).toHaveLength(1);
  });

  it.each([
    { locale: 'en', text: 'There is no news right now.' },
    { locale: 'it', text: 'Al momento non ci sono notizie.' },
  ])('says so in $locale when there is no news', async ({ locale, text }) => {
    openNews([], { locale });

    expect(await screen.findByText(text)).toBeDefined();
  });

  it('offers to read the feed again after a failure', async () => {
    const world = openNews(() => []);
    world.live.holdStarts();
    failNextFeedReads(world, { status: 500, code: 'errors.requestFailed' });
    await press('Retry');

    expect(await screen.findByText('There is no news right now.')).toBeDefined();
  });

  it('opens a story in full from its headline', async () => {
    openNews(all);

    await follow(/Harbour closed/);

    expect(await screen.findByText('Nobody leaves.')).toBeDefined();
  });

  it.each([
    { locale: 'en', text: 'Reported by: Harbour Authority' },
    { locale: 'it', text: 'Riportato da: Harbour Authority' },
  ])('shows in $locale who reported the story, in bold', async ({ locale, text }) => {
    openNews([harbour], { ...at('story-harbour'), locale });

    expect((await screen.findByText(text)).tagName).toBe('STRONG');
  });

  it.each([
    { locale: 'en', text: /^Sent on: .*2026/ },
    { locale: 'it', text: /^Inviato il: .*2026/ },
  ])('shows in $locale when the story was sent', async ({ locale, text }) => {
    openNews([harbour], { ...at('story-harbour'), locale });
    await screen.findByText('Nobody leaves.');

    const line = document.querySelector('.news-story-origin span');

    expect(line?.textContent).toMatch(text);
  });

  it('names nobody when the author no longer exists', async () => {
    openNews([{ ...harbour, displayAuthor: null }], at('story-harbour'));
    await screen.findByText('Nobody leaves.');

    expect(screen.queryByText(/Reported by/)).toBeNull();
  });

  it('gives a picture its text for screen readers', async () => {
    openNews(
      [{ ...fleet, media: { mediaId: 'media-1', text: 'The fleet', kind: 'picture' } }],
      at('story-fleet'),
    );

    expect(await screen.findByRole('img', { name: 'The fleet' })).toBeDefined();
  });

  it('shows markup in a story as text', async () => {
    openNews([{ ...fleet, body: '<img src=x onerror=alert(1)>' }], at('story-fleet'));

    expect(await screen.findByText('<img src=x onerror=alert(1)>')).toBeDefined();
  });

  it('goes to the older story with Next', async () => {
    openNews(all, at('story-fleet'));
    await screen.findByText('tonight');

    await press('Next');

    expect(await screen.findByText('Nobody leaves.')).toBeDefined();
  });

  it('goes to the newer story with Previous', async () => {
    openNews(all, at('story-market'));
    await screen.findByText('Fresh fruit.');

    await press('Previous');

    expect(await screen.findByText('Nobody leaves.')).toBeDefined();
  });

  it('moves the focus to the heading of the story it goes to', async () => {
    openNews(all, at('story-fleet'));
    await screen.findByText('tonight');

    await press('Next');
    await screen.findByText('Nobody leaves.');

    expect(document.activeElement?.textContent).toBe('Harbour closed');
  });

  it.each([
    { storyId: 'story-fleet', previous: true, next: false },
    { storyId: 'story-harbour', previous: false, next: false },
    { storyId: 'story-market', previous: false, next: true },
  ])('stays inside the feed at $storyId', async ({ storyId, previous, next }) => {
    openNews(all, at(storyId));

    expect([await isDisabled('Previous'), await isDisabled('Next')]).toEqual([previous, next]);
  });

  it('has nowhere to go from a single story', async () => {
    openNews([fleet], at('story-fleet'));

    expect([await isDisabled('Previous'), await isDisabled('Next')]).toEqual([true, true]);
  });

  it('closes the story and keeps the headlines', async () => {
    const world = openNews(all, at('story-fleet'));

    await press('Close');

    expect(world.location().search).toBe('');
  });

  it('marks an opened story read', async () => {
    const world = openNews(all, at('story-fleet'));

    await waitFor(() => expect(world.news.stories[1]?.readVersion).toBe(1));
  });

  it('marks a story reached with Next read', async () => {
    const world = openNews(all, at('story-fleet'));
    await screen.findByText('tonight');

    await press('Next');

    await waitFor(() => expect(world.news.stories[2]?.readVersion).toBe(1));
  });

  it('shows an edited open story again, with its new text', async () => {
    const world = openNews(all, at('story-fleet'));
    await screen.findByText('tonight');
    await settle();

    world.news.edit('story-fleet', { body: 'The fleet is late.' });
    world.live.signalFeedChanged();

    expect(await screen.findByText('The fleet is late.')).toBeDefined();
  });

  it('marks an edited open story read again', async () => {
    const world = openNews(all, at('story-fleet'));
    await screen.findByText('tonight');
    await settle();

    world.news.edit('story-fleet', { body: 'The fleet is late.' });
    world.live.signalFeedChanged();

    await waitFor(() => expect(world.news.stories[1]?.readVersion).toBe(2));
  });

  it('marks the story read later when the first try is lost', async () => {
    const world = openNews(all, at('story-fleet'));
    world.news.interrupt('POST /:id/read', 'requestLost');
    await screen.findByText('tonight');
    await settle();

    world.live.signalFeedChanged();

    await waitFor(() => expect(world.news.stories[1]?.readVersion).toBe(1));
  });

  it('opens the story by itself after a failed read, once the feed is read again', async () => {
    const world = openNews([{ ...fleet, readVersion: 1 }], at('story-fleet'));
    world.news.interrupt('GET /:id', { status: 500, code: 'errors.requestFailed' });
    await settle();

    world.live.signalFeedChanged();

    expect(await screen.findByText('tonight')).toBeDefined();
  });

  it('says that a story named in the address is not in the news', async () => {
    openNews(all, at('story-gone'));

    expect(await screen.findByText('This story is no longer in the news.')).toBeDefined();
  });

  it('goes to the sign-in screen when the session has ended', async () => {
    const world = openNews(all);
    await headlines();
    await settle();

    failNextFeedReads(world, { status: 401, code: 'errors.characterSessionEnded' });
    world.live.signalFeedChanged();

    expect(await screen.findByText('Your session has ended. Sign in again.')).toBeDefined();
  });
});
