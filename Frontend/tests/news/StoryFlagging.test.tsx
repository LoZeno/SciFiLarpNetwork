import { cleanup, fireEvent, screen, waitFor, within } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { newsPath, newsStory, type FakeNewsStory } from '../../stories/fakeApi/fakeNews';
import { press, requestsTo, settle, type MailboxWorld } from '../mailbox/openMailbox';
import { headlines, newsPagePath, openNews, type NewsOptions } from './openNews';

const real = newsStory({
  storyId: 'story-planted',
  title: 'Reactor leaks',
  displayAuthor: 'Admiral Holt',
  body: 'Leave the station.',
  readVersion: 1,
});
const planted = { ...real, plantedAtLevel: 3 };
const flagged = { ...planted, isFlaggedAsFake: true };

const storyPath = `${newsPagePath}?story=${planted.storyId}`;

async function openStory(
  story: FakeNewsStory = planted,
  options: NewsOptions = {},
): Promise<MailboxWorld> {
  const world = openNews([story], { path: storyPath, cybersecurityLevel: 3, ...options });
  await screen.findByText('Leave the station.');
  await settle();
  return world;
}

function question() {
  return screen.findByRole('dialog', { name: /Reactor leaks”/ });
}

/** Presses the button as a browser does, which gives it the focus. */
async function ask(label = 'Flag as fake') {
  (await screen.findByRole('button', { name: label })).focus();
  await press(label);
}

/** Asks, and confirms the question. */
async function check(label = 'Flag as fake') {
  await ask(label);
  fireEvent.click(within(await question()).getByRole('button', { name: label }));
}

function checks(world: MailboxWorld): number {
  return requestsTo(world, 'POST', new RegExp(`^${newsPath}/[^/]+/fake-check$`)).length;
}

/** The mark in the open story, not the one of its headline behind it. */
function storyMark(name = 'Flagged as fake') {
  return screen.findByRole('heading', { name });
}

describe('Flagging fake news (SPEC-71)', () => {
  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
    window.localStorage.clear();
  });

  it('does not offer to flag without Access Cybersecurity', async () => {
    openNews([planted], { path: storyPath });
    await screen.findByText('Leave the station.');

    expect(screen.queryByRole('button', { name: 'Flag as fake' })).toBeNull();
  });

  it('does not offer to flag a flagged story', async () => {
    await openStory(flagged);

    expect(screen.queryByRole('button', { name: 'Flag as fake' })).toBeNull();
  });

  it('sends nothing when the question is cancelled', async () => {
    const world = await openStory();
    await press('Flag as fake');

    fireEvent.click(within(await question()).getByRole('button', { name: 'Cancel' }));
    await settle();

    expect(checks(world)).toBe(0);
  });

  it.each([
    { locale: 'en', label: 'Flag as fake', mark: 'Flagged as fake' },
    { locale: 'it', label: 'Segnala come falsa', mark: 'Segnalata come falsa' },
  ])('shows the mark in $locale once the proof is found', async ({ locale, label, mark }) => {
    await openStory(planted, { locale });

    await check(label);

    expect(await storyMark(mark)).toBeDefined();
  });

  it.each([
    { locale: 'en', label: 'Flag as fake', text: 'No proof found.' },
    { locale: 'it', label: 'Segnala come falsa', text: 'Nessuna prova trovata.' },
  ])('says in $locale that there is no proof', async ({ locale, label, text }) => {
    await openStory(planted, { locale, cybersecurityLevel: 2 });

    await check(label);

    expect(await screen.findByText(text)).toBeDefined();
  });

  it('shows the same for a real story as for one of a stronger hacker', async () => {
    const shown: (string | undefined)[] = [];
    for (const { story, cybersecurityLevel } of [
      { story: real, cybersecurityLevel: 3 },
      { story: planted, cybersecurityLevel: 2 },
    ]) {
      await openStory(story, { cybersecurityLevel });
      await check();
      await screen.findByText('No proof found.');
      await waitFor(() =>
        expect(screen.queryByRole('dialog', { name: /Reactor leaks”/ })).toBeNull(),
      );
      shown.push(screen.getByRole('dialog', { name: 'News' }).textContent ?? undefined);
      cleanup();
    }

    expect(shown[0]).toBe(shown[1]);
  });

  it('can check again after no proof was found', async () => {
    const world = await openStory(planted, { cybersecurityLevel: 2 });
    await check();
    await screen.findByText('No proof found.');
    await settle();

    await check();

    await waitFor(() => expect(checks(world)).toBe(2));
  });

  it('moves the focus to the heading when the button goes away', async () => {
    await openStory();

    await check();
    await storyMark();

    await waitFor(() => expect(document.activeElement?.textContent).toBe('Reactor leaks'));
  });

  it('says that the story has ended when it did meanwhile', async () => {
    const world = await openStory();
    world.news.end(planted.storyId);

    await check();

    expect(await screen.findByText('This story is no longer in the news.')).toBeDefined();
  });

  it('says in the question that the check failed', async () => {
    const world = await openStory();
    world.news.interrupt('POST /:id/fake-check', { status: 500, code: 'errors.requestFailed' });

    await check();

    expect(
      await within(await question()).findByText('The request could not be completed.'),
    ).toBeDefined();
  });

  it('can try again after a failure', async () => {
    const world = await openStory();
    world.news.interrupt('POST /:id/fake-check', { status: 500, code: 'errors.requestFailed' });
    await check();
    await screen.findByText('The request could not be completed.');
    await settle();

    fireEvent.click(within(await question()).getByRole('button', { name: 'Flag as fake' }));

    expect(await storyMark()).toBeDefined();
  });

  it('marks a flagged headline', async () => {
    openNews([flagged]);
    await headlines();

    expect(screen.getByText('Flagged as fake')).toBeDefined();
  });

  it('shows a flag set by another character without reloading', async () => {
    const world = await openStory();

    world.news.flag(planted.storyId);
    world.live.signalFeedChanged();

    expect(await storyMark()).toBeDefined();
  });

  it('offers to flag again once a game master removed the flag', async () => {
    const world = await openStory(flagged);

    world.news.flag(planted.storyId, false);
    world.live.signalFeedChanged();

    expect(await screen.findByRole('button', { name: 'Flag as fake' })).toBeDefined();
  });

  it('no longer offers to flag a story that has ended', async () => {
    const world = await openStory();

    world.news.end(planted.storyId);
    world.live.signalFeedChanged();
    await screen.findByRole('heading', { name: 'Ended' });

    expect(screen.queryByRole('button', { name: 'Flag as fake' })).toBeNull();
  });

  describe.each([
    {
      change: 'flagged by another character',
      apply: (world: MailboxWorld) => world.news.flag(planted.storyId),
      heading: 'Flagged as fake',
    },
    {
      change: 'ended',
      apply: (world: MailboxWorld) => world.news.end(planted.storyId),
      heading: 'Ended',
    },
  ])('when the story is $change while the question is open', ({ apply, heading }) => {
    async function changeWhileAsking() {
      const world = await openStory();
      await ask();
      await question();
      await settle();
      apply(world);
      world.live.signalFeedChanged();
      await storyMark(heading);
      return world;
    }

    it('closes the question', async () => {
      await changeWhileAsking();

      await waitFor(() =>
        expect(screen.queryByRole('dialog', { name: /Reactor leaks”/ })).toBeNull(),
      );
    });

    it('moves the focus to the heading of the story', async () => {
      await changeWhileAsking();

      await waitFor(() => expect(document.activeElement?.textContent).toBe('Reactor leaks'));
    });
  });

  it('does not ask again by itself once a flag set meanwhile is removed', async () => {
    const world = await openStory();
    await press('Flag as fake');
    await question();
    world.news.flag(planted.storyId);
    world.live.signalFeedChanged();
    await storyMark();
    await settle();

    world.news.flag(planted.storyId, false);
    world.live.signalFeedChanged();
    await screen.findByRole('button', { name: 'Flag as fake' });

    expect(screen.queryByRole('dialog', { name: /Reactor leaks”/ })).toBeNull();
  });

  it('closes the question when the check whose answer was lost had set the flag', async () => {
    const world = await openStory();
    world.news.interrupt('POST /:id/fake-check', 'answerLost');
    await check();
    await screen.findByText(/could not be reached|could not be completed/);

    world.live.signalFeedChanged();
    await storyMark();

    await waitFor(() =>
      expect(screen.queryByRole('dialog', { name: /Reactor leaks”/ })).toBeNull(),
    );
  });

  it('does not make a flagged story unread', async () => {
    const world = openNews([planted]);
    await headlines();
    await settle();

    world.news.flag(planted.storyId);
    world.live.signalFeedChanged();
    await screen.findByText('Flagged as fake');

    expect(screen.queryByText('Unread')).toBeNull();
  });
});
