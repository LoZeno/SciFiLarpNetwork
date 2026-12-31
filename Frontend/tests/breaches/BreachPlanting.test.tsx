import { cleanup, fireEvent, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { FakePlanting } from '../../stories/fakeApi/fakeBreachNews';
import { click, makeHits, pass } from '../hacking/openHackingChallenge';
import { headings, openBreached } from './openHackingAccess';

const listAddress = '/networks/enemy/hacking-access';
const plantingAddress = `${listAddress}?plant=1`;
const storiesPath = '/api/v1/device/breach/news/planting/stories';
const locked: FakePlanting = { networkId: 'enemy', level: 5 };
const won: FakePlanting = { ...locked, isOpen: true };

type Setting = NonNullable<Parameters<typeof openBreached>[0]>;
type Requests = Awaited<ReturnType<typeof openBreached>>['requests'];

function openPlanting(
  planting: FakePlanting | undefined,
  { breaches, path = plantingAddress, ...setting }: Setting = {},
) {
  return openBreached({
    ...setting,
    path,
    breaches: { ...breaches, ...(planting === undefined ? {} : { planting }) },
  });
}

async function press(name: string) {
  click(name);
  await pass(1_000);
}

function field(label: string) {
  return screen.getByLabelText<HTMLInputElement>(label, { selector: 'input, textarea' });
}

function type(label: string, value: string) {
  fireEvent.change(field(label), { target: { value } });
}

function fillIn(title = 'Dock closed') {
  type('Title', title);
  type('Byline', 'Port Authority');
  type('Text', 'Stay **away**.');
}

async function plant(title?: string) {
  fillIn(title);
  await press('Plant a story');
}

function plantBodies(requests: Requests) {
  return requests
    .filter(({ path }) => path === storiesPath)
    .map(({ body }) => body as { readonly requestId: string });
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

describe('Offer to plant a story', () => {
  it.each([
    ['en', 'Plant a story'],
    ['it', 'Pubblica una notizia falsa'],
  ] as const)('is in the news in %s', async (locale, name) => {
    await openPlanting(locked, { locale, path: listAddress });

    expect(screen.queryByRole('button', { name })).not.toBeNull();
  });

  it('is missing when the server does not make it', async () => {
    await openPlanting(undefined, { path: listAddress });

    expect(screen.queryByRole('button', { name: 'Plant a story' })).toBeNull();
  });

  it('leads to the challenge of the news service', async () => {
    await openPlanting(locked, { path: listAddress });

    await press('Plant a story');

    expect(
      screen.queryByText('The news service is protected. Hack it to plant a story.'),
    ).not.toBeNull();
  });
});

describe('Challenge of the news service', () => {
  it('is on the network, for a planted story', async () => {
    const { requests } = await openPlanting(locked);

    await press('Start hacking');
    await press('Start');

    expect(
      requests.find(({ method, path }) => method === 'POST' && path.endsWith('/hacking-challenges'))
        ?.body,
    ).toMatchObject({ target: 'plantedStory', targetId: 'enemy' });
  });

  it('takes no plug', async () => {
    await openPlanting(locked);

    await press('Start hacking');

    expect(screen.queryByLabelText('Plug code')).toBeNull();
  });

  it('opens the editor once it was won and closed', async () => {
    await openPlanting(locked);
    await press('Start hacking');
    click('Start');
    await pass(100);
    await makeHits(3);
    await pass(1_000);

    await press('Close');

    expect(field('Byline').value).toBe('');
  });

  it('can go on after a reload', async () => {
    await openPlanting(locked, {
      challenges: { requiredHits: 3, running: { target: 'plantedStory', targetId: 'enemy' } },
    });

    expect(screen.queryByRole('button', { name: 'Continue' })).not.toBeNull();
  });

  it.each([
    [false, 'Locked'],
    [true, 'Encrypted, level 5'],
  ])('shows its lock, with levels shown to hackers: %s', async (showsLevels, text) => {
    await openPlanting(locked, { breaches: { showsLevels } });

    expect(screen.queryByText(text)).not.toBeNull();
  });

  it('is not offered to a hacker who may not plant', async () => {
    await openPlanting(undefined);

    expect(screen.queryByRole('alert')).not.toBeNull();
  });

  it('leads back to the news', async () => {
    await openPlanting(locked);

    await press('Back to news');

    expect(headings()).toContain('Nodes');
  });
});

describe('Planting a story', () => {
  it('sends the title, the byline and the text', async () => {
    const { requests } = await openPlanting(won);

    await plant();

    expect(plantBodies(requests)).toEqual([
      expect.objectContaining({
        title: 'Dock closed',
        byline: 'Port Authority',
        body: 'Stay **away**.',
      }),
    ]);
  });

  it('leads to the news with the story in it', async () => {
    await openPlanting(won);

    await plant();

    expect(screen.getByRole('link', { name: /Dock closed/ }).textContent).toContain(
      'Port Authority',
    );
  });

  it.each([
    ['en', ['Title', 'Byline', 'Plant a story'], 'Your story is online.'],
    ['it', ['Titolo', 'Firma', 'Pubblica una notizia falsa'], 'La tua notizia è in rete.'],
  ] as const)('is confirmed in %s', async (locale, [title, byline, button], text) => {
    await openPlanting(won, { locale });
    type(title, 'Dock closed');
    type(byline, 'Port Authority');

    await press(button);

    expect(screen.queryByText(text)).not.toBeNull();
  });

  it('shows a preview of the text', async () => {
    await openPlanting(won);

    type('Text', 'Stay **away**.');
    await pass(1_000);

    expect(screen.queryByText('away')).not.toBeNull();
  });

  it('takes no byline longer than the server does', async () => {
    await openPlanting(won);

    expect(field('Byline').maxLength).toBe(64);
  });

  it.each([
    [403, 'errors.plantingNotAllowed'],
    [403, 'errors.plantingLocked'],
    [409, 'errors.plantedStoryLive'],
    [400, 'errors.invalidByline'],
    [400, 'errors.playerMediaNotAllowed'],
  ])('keeps the typed text when it is refused: %s %s', async (status, code) => {
    await openPlanting(won, {
      prepare: (breaches) =>
        breaches.interrupt('POST /breach/news/planting/stories', { status, code }),
    });

    await plant();

    expect([screen.queryByRole('alert') !== null, field('Title').value]).toEqual([
      true,
      'Dock closed',
    ]);
  });

  it('repeats a try whose answer was lost with the same request id', async () => {
    const { requests } = await openPlanting(won, {
      prepare: (breaches) => breaches.interrupt('POST /breach/news/planting/stories', 'answerLost'),
    });
    await plant();

    await press('Plant a story');

    const [first, second] = plantBodies(requests);
    expect(second?.requestId).toBe(first?.requestId);
  });

  it('plants no second story when the first one turns out to be online', async () => {
    const { requests } = await openPlanting(won, {
      prepare: (breaches) => breaches.interrupt('POST /breach/news/planting/stories', 'answerLost'),
    });
    await plant();

    await plant('Dock open');

    expect([plantBodies(requests).length, screen.queryByText('Dock closed') !== null]).toEqual([
      1,
      true,
    ]);
  });

  it('goes back to the news on Cancel without asking', async () => {
    await openPlanting(won);
    fillIn();

    await press('Cancel');

    expect(headings()).toContain('Nodes');
  });

  it('asks before Leave loses the typed text', async () => {
    await openPlanting(won);
    fillIn();

    await press('Leave');

    expect(
      screen.queryByRole('dialog', { name: 'Save your changes before you leave?' }),
    ).not.toBeNull();
  });

  it('closes the page when the connection was closed', async () => {
    const { breaches } = await openPlanting(won);
    breaches.end();

    await plant();

    expect(screen.queryByText('The connection was closed.')).not.toBeNull();
  });
});
