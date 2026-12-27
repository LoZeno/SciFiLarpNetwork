import { act, cleanup, fireEvent, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
  fakeItems,
  itemIdentificationFeature,
  itemPrintedCode,
  sampleItem,
} from '../../stories/fakeApi/fakeItems';
import {
  fakeSubstances,
  sampleSubstance,
  sampleToxin,
  substanceIdentificationFeature,
  substancePrintedCode,
  toxinPrintedCode,
} from '../../stories/fakeApi/fakeSubstances';
import type { RecordedRequest } from '../device/deviceTestServer';
import { openPlayerPage, press, submitCode, typeCode, type TestLocale } from './cardPage';

const running = 'Identification in progress';

function openItems(waitSeconds: number, locale: TestLocale = 'en') {
  const cards = fakeItems({ stored: [sampleItem()], waitSeconds });
  const requests = openPlayerPage({
    locale,
    page: 'identify-item',
    features: [itemIdentificationFeature],
    server: { items: cards },
  });
  return { cards, requests };
}

function openSubstances(waitSeconds: number, locale: TestLocale = 'en') {
  const cards = fakeSubstances({ stored: [sampleSubstance(), sampleToxin()], waitSeconds });
  const requests = openPlayerPage({
    locale,
    page: 'identify-substance',
    features: [substanceIdentificationFeature],
    server: { substances: cards },
  });
  return { cards, requests };
}

async function pass(ms: number) {
  await act(() => vi.advanceTimersByTimeAsync(ms));
}

function sent(requests: readonly RecordedRequest[], method: string) {
  return requests.filter(
    (request) => request.method === method && request.path.includes('/identifications'),
  );
}

describe.each([
  { kind: 'item', open: openItems, code: itemPrintedCode, name: 'Medkit' },
  { kind: 'substance', open: openSubstances, code: substancePrintedCode, name: 'Antidote' },
])('Waiting for an identified $kind (SPEC-63)', ({ kind, open, code, name }) => {
  beforeEach(() => {
    window.localStorage.clear();
    vi.useFakeTimers({ shouldAdvanceTime: true });
  });

  afterEach(() => {
    cleanup();
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  async function startWaiting(waitSeconds = 5) {
    const world = open(waitSeconds);
    await typeCode(code);
    await screen.findByText(running);
    return world;
  }

  it.each([
    ['en', running, 'Stop'],
    ['it', 'Identificazione in corso', 'Interrompi'],
  ] as const)('is shown in %s in front of the scan panel', async (locale, text, stop) => {
    open(5, locale);
    await typeCode(code, locale);
    const dialog = within(await screen.findByRole('dialog'));

    expect([
      dialog.getAllByRole('status')[0]?.textContent,
      dialog.getByRole('button').textContent,
    ]).toEqual([text, stop]);
  });

  it('asks for nothing before the wait is over', async () => {
    const { requests } = await startWaiting(30);
    await pass(25_000);

    expect(sent(requests, 'GET')).toEqual([]);
  });

  it('ends with the card', async () => {
    await startWaiting();
    await pass(5000);

    expect(await screen.findByRole('heading', { name })).toBeTruthy();
  });

  it('is gone once the card is shown', async () => {
    await startWaiting();
    await pass(5000);
    await screen.findByRole('heading', { name });

    expect(screen.queryByText(running)).toBeNull();
  });

  it('moves the focus to the name of the card', async () => {
    await startWaiting();
    await pass(5000);
    await screen.findByRole('heading', { name });

    await waitFor(() => expect(document.activeElement?.textContent).toBe(name));
  });

  it('is left out for a code that is not recognized', async () => {
    open(5);
    await typeCode('ZZZZ-ZZZZ-ZZZZ');
    await screen.findByText('This code is not recognized.');

    expect(screen.queryByRole('dialog')).toBeNull();
  });

  it('is stopped with Stop', async () => {
    const { requests } = await startWaiting();
    await press('Stop');

    await waitFor(() => expect(sent(requests, 'DELETE')).toHaveLength(1));
  });

  it('is put away by Stop', async () => {
    await startWaiting();
    await press('Stop');

    await waitFor(() => expect(screen.queryByText(running)).toBeNull());
  });

  it('shows no card after Stop', async () => {
    const { requests } = await startWaiting();
    await press('Stop');
    await pass(10_000);

    expect([sent(requests, 'GET'), screen.queryByRole('heading', { name })]).toEqual([[], null]);
  });

  it('is stopped with Escape', async () => {
    const { requests } = await startWaiting();
    fireEvent.keyDown(document.activeElement ?? document.body, { key: 'Escape' });

    await waitFor(() => expect(sent(requests, 'DELETE')).toHaveLength(1));
  });

  it('is stopped when the player leaves the page', async () => {
    const { requests } = await startWaiting();
    cleanup();

    await waitFor(() => expect(sent(requests, 'DELETE')).toHaveLength(1));
  });

  it('is stopped when the player left before the start was answered', async () => {
    const { requests } = open(5);
    await typeCode(code);
    cleanup();

    await waitFor(() => expect(sent(requests, 'DELETE')).toHaveLength(1));
  });

  it('stops nothing when the shown card is closed', async () => {
    const { requests } = await startWaiting();
    await pass(5000);
    await screen.findByRole('heading', { name });
    await press('Close');
    await waitFor(() => expect(screen.queryByRole('heading', { name })).toBeNull());

    expect(sent(requests, 'DELETE')).toEqual([]);
  });

  it.each([
    ['en', 'This identification was stopped. Start it again.'],
    ['it', 'Questa identificazione è stata interrotta. Avviala di nuovo.'],
  ] as const)('says in %s that it was stopped elsewhere', async (locale, text) => {
    const { cards } = open(5, locale);
    await typeCode(code, locale);
    await screen.findByRole('dialog');
    cards.stop();
    await pass(5000);

    expect(await screen.findByText(text)).toBeTruthy();
  });

  it('offers only Close once it was stopped elsewhere', async () => {
    const { cards } = await startWaiting();
    cards.stop();
    await pass(5000);
    await screen.findByRole('alert');

    expect(
      within(screen.getByRole('dialog'))
        .getAllByRole('button')
        .map((button) => button.textContent),
    ).toEqual(['Close']);
  });

  describe('when the result was not received', () => {
    async function loseResult() {
      const world = open(5);
      world.cards.interrupt('GET /identifications/:id', 'answerLost');
      await typeCode(code);
      await screen.findByText(running);
      await pass(5000);
      await screen.findByRole('button', { name: 'Retry' });
      return world;
    }

    it('asks again with Retry', async () => {
      await loseResult();
      await press('Retry');

      expect(await screen.findByRole('heading', { name })).toBeTruthy();
    });

    it('starts nothing new with Retry', async () => {
      const { requests } = await loseResult();
      await press('Retry');
      await screen.findByRole('heading', { name });

      expect(sent(requests, 'POST')).toHaveLength(1);
    });

    it('never asks again by itself', async () => {
      const { requests } = await loseResult();
      await pass(60_000);

      expect(sent(requests, 'GET')).toHaveLength(1);
    });
  });

  it('repeats a start whose answer was lost with the same request id', async () => {
    const { cards, requests } = open(5);
    cards.interrupt('POST /identifications', 'answerLost');
    await typeCode(code);
    await screen.findByRole('alert');
    await submitCode(code);
    await screen.findByText(running);

    const ids = sent(requests, 'POST').map(({ body }) => (body as { requestId: string }).requestId);
    expect([ids.length, new Set(ids).size]).toEqual([2, 1]);
  });

  it('tells a player who starts too many to wait a minute', async () => {
    const { cards } = open(5);
    cards.interrupt('POST /identifications', {
      status: 429,
      code: 'errors.tooManyIdentifications',
    });
    await typeCode(code);

    expect(
      await screen.findByText('Too many identifications. Wait a minute and try again.'),
    ).toBeTruthy();
  });

  if (kind === 'substance') {
    it('looks the same for a substance the character cannot read', async () => {
      open(5);
      await typeCode(toxinPrintedCode);

      expect(await screen.findByText(running)).toBeTruthy();
    });

    it.each([
      ['en', "You can't identify this substance."],
      ['it', 'Non puoi identificare questa sostanza.'],
    ] as const)(
      'says in %s only after it that a substance cannot be read',
      async (locale, text) => {
        open(5, locale);
        await typeCode(toxinPrintedCode, locale);
        await screen.findByRole('dialog');
        const toldEarly = screen.queryByText(text) !== null;
        await pass(5000);

        expect([toldEarly, (await screen.findByText(text)).textContent]).toEqual([false, text]);
      },
    );
  }
});
