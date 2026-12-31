import { cleanup, fireEvent, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { FakeBreachStory } from '../../stories/fakeApi/fakeBreachNews';
import { click, makeHits, pass } from '../hacking/openHackingChallenge';
import { headings, openBreached } from './openHackingAccess';

const listAddress = '/networks/enemy/hacking-access';
const fleetAddress = `${listAddress}?story=fleet`;
const changesPath = '/api/v1/device/breach/news/fleet/changes';

const fleet: FakeBreachStory = {
  storyId: 'fleet',
  title: 'Fleet arrives',
  body: 'The fleet docks **tonight**.',
  displayAuthor: 'Vex',
  level: 4,
};
const openFleet: FakeBreachStory = { ...fleet, isOpen: true };
const water: FakeBreachStory = {
  storyId: 'water',
  title: 'Water is back',
  body: 'Drink.',
  level: 2,
};

type Setting = NonNullable<Parameters<typeof openBreached>[0]>;

function openNews(
  news: readonly FakeBreachStory[],
  { breaches, path = listAddress, ...setting }: Setting = {},
) {
  return openBreached({ ...setting, path, breaches: { ...breaches, news } });
}

/** Opens the editor of a story that the hacker has already hacked. */
async function openEditor(setting: Setting = {}) {
  const opened = await openNews([openFleet, water], { path: fleetAddress, ...setting });
  await press(setting.locale === 'it' ? 'Modifica notizia' : 'Change story');
  return opened;
}

async function press(name: string | RegExp) {
  click(name);
  await pass(1_000);
}

function titleField() {
  return screen.getByLabelText<HTMLInputElement>('Title');
}

async function saveTitle(title: string) {
  fireEvent.change(titleField(), { target: { value: title } });
  await press('Save');
}

async function hackFleet() {
  await press('Change story');
  click('Start');
  await pass(100);
  await makeHits(3);
  await pass(1_000);
}

function changeBodies(requests: Awaited<ReturnType<typeof openBreached>>['requests']) {
  return requests
    .filter(({ path }) => path === changesPath)
    .map(({ body }) => body as { readonly requestId: string; readonly version: number });
}

function isDisabled(name: string): boolean {
  return screen.getByRole<HTMLButtonElement>('button', { name }).disabled;
}

beforeEach(() => {
  vi.useFakeTimers();
  window.localStorage.clear();
});

afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

describe('News of a breached network', () => {
  it('lists the active stories with their authors', async () => {
    await openNews([fleet, water]);

    expect(
      screen.getAllByRole('link', { name: /Fleet|Water/ }).map(({ textContent }) => textContent),
    ).toEqual([
      expect.stringMatching(/^Fleet arrivesVex/),
      expect.stringMatching(/^Water is back/),
    ]);
  });

  it('marks no story as unread', async () => {
    await openNews([fleet]);

    expect(screen.queryByText('Unread')).toBeNull();
  });

  it.each([
    ['en', 'There is no news right now.'],
    ['it', 'Al momento non ci sono notizie.'],
  ] as const)('says in %s that there is none', async (locale, text) => {
    await openNews([], { locale });

    expect(screen.queryByText(text)).not.toBeNull();
  });

  it('marks a story flagged as fake', async () => {
    await openNews([{ ...fleet, isFlaggedAsFake: true }, water]);

    expect(screen.getByRole('link', { name: /Fleet/ }).textContent).toContain('Flagged as fake');
  });

  it('drops a story once it ends', async () => {
    await openNews([{ ...fleet, endsInSeconds: 20 }]);

    await pass(21_000);

    expect(screen.queryByText('Fleet arrives')).toBeNull();
  });

  it('can be read again after a failure', async () => {
    await openNews([fleet], {
      prepare: (breaches) =>
        breaches.interrupt('GET /breach/news', { status: 500, code: 'errors.requestFailed' }),
    });

    await press('Retry');

    expect(screen.queryByText('Fleet arrives')).not.toBeNull();
  });
});

describe('Story of a breached network', () => {
  it('opens from the list', async () => {
    await openNews([fleet]);

    screen.getByRole('link', { name: /Fleet/ }).click();
    await pass(1_000);

    expect(screen.getByRole('region', { name: 'Text' }).textContent).toBe(
      'The fleet docks tonight.',
    );
  });

  it.each([
    ['en', 'Reported by: Vex'],
    ['it', 'Riportato da: Vex'],
  ] as const)('names in %s its author', async (locale, text) => {
    await openNews([fleet], { locale, path: fleetAddress });

    expect(screen.queryByText(text)).not.toBeNull();
  });

  it('shows that it is flagged as fake', async () => {
    await openNews([{ ...fleet, isFlaggedAsFake: true }], { path: fleetAddress });

    expect(headings()).toContain('Flagged as fake');
  });

  it.each([true, false])(
    'shows after a given up challenge whether it is flagged now: %s',
    async (isFlaggedAsFake) => {
      const { breaches } = await openNews([{ ...fleet, isFlaggedAsFake: !isFlaggedAsFake }], {
        path: fleetAddress,
      });
      await press('Change story');
      breaches.news.flag('fleet', isFlaggedAsFake);

      await press('Cancel');

      expect(headings().includes('Flagged as fake')).toBe(isFlaggedAsFake);
    },
  );

  it('shows after a cancelled change that it was flagged meanwhile', async () => {
    const { breaches } = await openNews([openFleet, water], { path: fleetAddress });
    breaches.news.flag('fleet');
    await press('Change story');

    await press('Cancel');

    expect(headings()).toContain('Flagged as fake');
  });

  it('sends nothing but reads', async () => {
    const { requests } = await openNews([fleet], { path: fleetAddress });

    expect(
      requests.filter(({ method, path }) => method !== 'GET' && path.includes('/news')),
    ).toEqual([]);
  });

  it('leads to the next one', async () => {
    await openNews([fleet, water], { path: fleetAddress });

    await press('Next');

    expect(headings()[1]).toBe('Water is back');
  });

  it.each([
    ['first', 'fleet', [true, false]],
    ['last', 'water', [false, true]],
  ] as const)('shows that it is the %s', async (_place, storyId, disabled) => {
    await openNews([fleet, water], { path: `${listAddress}?story=${storyId}` });

    expect([isDisabled('Previous'), isDisabled('Next')]).toEqual(disabled);
  });

  it('leads back to the news', async () => {
    await openNews([fleet, water], { path: fleetAddress });

    await press('Back to news');

    expect(headings()).toContain('Nodes');
  });

  it.each([
    [false, 'Locked'],
    [true, 'Encrypted, level 4'],
  ])('shows its lock, with levels shown to hackers: %s', async (showsLevels, text) => {
    await openNews([fleet], { path: fleetAddress, breaches: { showsLevels } });

    expect(screen.queryByText(text)).not.toBeNull();
  });

  it('is read again when the news lists a newer version', async () => {
    const { breaches } = await openNews([fleet, { ...water, endsInSeconds: 20 }], {
      path: fleetAddress,
    });
    breaches.news.edit('fleet', { title: 'Fleet delayed' });

    await pass(22_000);

    expect(headings()[1]).toBe('Fleet delayed');
  });

  it('can no longer be changed once it has ended', async () => {
    await openNews([{ ...fleet, endsInSeconds: 20 }], { path: fleetAddress });

    await pass(21_000);

    expect(screen.queryByRole('button', { name: 'Change story' })).toBeNull();
  });

  it.each([
    ['en', 'This story is no longer in the news.'],
    ['it', 'Questa notizia non è più tra le notizie.'],
  ] as const)('says in %s that it is gone', async (locale, text) => {
    await openNews([], { locale, path: fleetAddress });

    expect(screen.getByRole('alert').textContent).toContain(text);
  });
});

describe('Challenge of a story', () => {
  it('is on the story', async () => {
    const { requests } = await openNews([fleet], { path: fleetAddress });

    await press('Change story');
    await press('Start');

    expect(
      requests.find(({ method, path }) => method === 'POST' && path.endsWith('/hacking-challenges'))
        ?.body,
    ).toMatchObject({ target: 'newsStory', targetId: 'fleet' });
  });

  it('takes no plug', async () => {
    await openNews([fleet], { path: fleetAddress });

    await press('Change story');

    expect(screen.queryByLabelText('Plug code')).toBeNull();
  });

  it('opens the editor once it was won and closed', async () => {
    await openNews([fleet], { path: fleetAddress });
    await hackFleet();

    await press('Close');

    expect(titleField().value).toBe('Fleet arrives');
  });

  it('can go on after a reload', async () => {
    await openNews([fleet], {
      path: fleetAddress,
      challenges: { requiredHits: 3, running: { target: 'newsStory', targetId: 'fleet' } },
    });
    await press('Continue');
    await makeHits(3);
    await pass(1_000);

    await press('Close');

    expect(titleField().value).toBe('Fleet arrives');
  });

  it('opens the editor on what was saved since the story was read', async () => {
    const { breaches } = await openNews([openFleet, water], { path: fleetAddress });
    breaches.news.edit('fleet', { title: 'Fleet delayed' });

    await press('Change story');

    expect(titleField().value).toBe('Fleet delayed');
  });

  it('is not needed again for a story that is open', async () => {
    await openEditor();

    expect(titleField().value).toBe('Fleet arrives');
  });
});

describe('Change of a story', () => {
  it('shows the new text', async () => {
    await openEditor();

    await saveTitle('Fleet lost');

    expect(headings()[1]).toBe('Fleet lost');
  });

  it.each([
    ['en', 'Save', 'The story was changed.'],
    ['it', 'Salva', 'La notizia è stata modificata.'],
  ] as const)('is confirmed in %s', async (locale, save, text) => {
    await openEditor({ locale });

    await press(save);

    expect(screen.queryByText(text)).not.toBeNull();
  });

  it('shows a preview of the text', async () => {
    await openEditor();

    fireEvent.change(screen.getByLabelText('Text', { selector: 'textarea' }), {
      target: { value: 'All is **lost**.' },
    });
    await pass(1_000);

    expect(screen.queryByText('lost')).not.toBeNull();
  });

  it.each([
    [404, 'errors.breachStoryGone'],
    [403, 'errors.breachStoryLocked'],
    [409, 'errors.changedOnAnotherDevice'],
    [400, 'errors.playerMediaNotAllowed'],
  ])('keeps the typed text when it is refused: %s %s', async (status, code) => {
    await openEditor({
      prepare: (breaches) =>
        breaches.interrupt('POST /breach/news/fleet/changes', { status, code }),
    });

    await saveTitle('Fleet lost');

    expect([screen.queryByRole('alert') !== null, titleField().value]).toEqual([
      true,
      'Fleet lost',
    ]);
  });

  it('can start from what was saved meanwhile', async () => {
    const { breaches } = await openEditor();
    breaches.news.edit('fleet', { title: 'Fleet delayed' });
    await saveTitle('Fleet lost');

    await press('Reload');

    expect(titleField().value).toBe('Fleet delayed');
  });

  it('is locked again after cancelling when its difficulty was raised', async () => {
    const { breaches } = await openEditor();
    breaches.news.lock('fleet');
    await saveTitle('Fleet lost');

    await press('Cancel');

    expect(screen.queryByText('Locked')).not.toBeNull();
  });

  it('repeats a save whose answer was lost with the same request id', async () => {
    const { requests } = await openEditor({
      prepare: (breaches) => breaches.interrupt('POST /breach/news/fleet/changes', 'answerLost'),
    });
    await saveTitle('Fleet lost');

    await press('Save');

    const [first, second] = changeBodies(requests);
    expect(second?.requestId).toBe(first?.requestId);
  });

  it('goes on from a save whose answer was lost', async () => {
    const { requests } = await openEditor({
      prepare: (breaches) => breaches.interrupt('POST /breach/news/fleet/changes', 'answerLost'),
    });
    await saveTitle('Fleet lost');

    await saveTitle('Fleet found');

    expect(changeBodies(requests).at(-1)?.version).toBe(2);
  });

  it('asks before Leave loses the typed text', async () => {
    await openEditor();
    fireEvent.change(titleField(), { target: { value: 'Fleet lost' } });

    await press('Leave');

    expect(
      screen.queryByRole('dialog', { name: 'Save your changes before you leave?' }),
    ).not.toBeNull();
  });

  it('closes the page when the connection was closed', async () => {
    const { breaches } = await openEditor();
    breaches.end();

    await press('Save');

    expect(screen.queryByText('The connection was closed.')).not.toBeNull();
  });
});
