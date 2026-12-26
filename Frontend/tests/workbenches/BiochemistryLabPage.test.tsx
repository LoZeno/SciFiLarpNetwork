import { act, cleanup, fireEvent, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
  characterProductsFeature,
  FakeCharacterProducts,
  sampleProduct,
} from '../../stories/fakeApi/fakeCharacterProducts';
import { sampleToxin } from '../../stories/fakeApi/fakeSubstances';
import {
  biochemistryLabFeature,
  blackSalt,
  FakeWorkbench,
  nightRoot1,
  nightRoot2,
  samplePickupCode,
  usedUpCard,
  wrongCard,
  type FakeInputCard,
  type FakeWorkbenchOptions,
} from '../../stories/fakeApi/fakeWorkbench';
import type { RecordedRequest } from '../device/deviceTestServer';
import {
  facts,
  openPlayerPage,
  press,
  scanWith,
  type TestLocale,
} from '../identification/cardPage';
import { camera } from '../scanning/fakeCamera';

vi.mock('../../src/scanning/qrScanner', () => import('../scanning/fakeCamera'));

const words = {
  en: {
    scan: 'Scan card',
    type: 'Type card code',
    field: 'Code',
    add: 'Add card',
    make: 'Make',
    reset: 'Reset',
  },
  it: {
    scan: 'Scansiona cartellino',
    type: 'Digita il codice del cartellino',
    field: 'Codice',
    add: 'Aggiungi cartellino',
    make: 'Crea',
    reset: 'Svuota',
  },
} as const;

const stoppedText = 'This attempt was stopped. Nothing was used up. Try again.';
const usedUpText = 'A card on the bench was used up elsewhere. Replace it and try again.';

interface World {
  readonly lab: FakeWorkbench;
  readonly requests: readonly RecordedRequest[];
}

function openPage(
  options: FakeWorkbenchOptions = {},
  {
    locale = 'en',
    page = 'biochemistry-lab',
    hasFeature = true,
  }: {
    readonly locale?: TestLocale;
    readonly page?: string;
    readonly hasFeature?: boolean;
  } = {},
): World {
  const lab = new FakeWorkbench({ waitSeconds: 0, ...options });
  const features = hasFeature ? [biochemistryLabFeature] : [];
  const products = new FakeCharacterProducts([sampleProduct({ state: 'handedOver' })]);
  return {
    lab,
    requests: openPlayerPage({
      locale,
      page,
      features,
      server: { biochemistryLab: lab, products },
    }),
  };
}

async function enter({ code }: Pick<FakeInputCard, 'code'>, locale: TestLocale = 'en') {
  const { type, field, add } = words[locale];
  if (screen.queryByLabelText(field) === null) {
    await press(type);
  }
  fireEvent.change(await screen.findByLabelText(field), { target: { value: code } });
  await press(add);
}

/** Puts cards on the bench, one after the other. */
async function lay(cards: readonly FakeInputCard[], locale: TestLocale = 'en') {
  for (const [index, card] of cards.entries()) {
    await enter(card, locale);
    await waitFor(() => expect(countOnBench()).toBe(index + 1));
  }
}

/** Each row of the bench: the input, its mark, its count and its button. */
function bench() {
  return [...document.querySelectorAll('.bench-row')].map((row) => row.textContent);
}

function countOnBench() {
  return [...document.querySelectorAll('.bench-row-count')]
    .map((count) => Number(count.textContent?.replace('× ', '')))
    .reduce((sum, count) => sum + count, 0);
}

async function make(cards: readonly FakeInputCard[] = [nightRoot1], locale: TestLocale = 'en') {
  await lay(cards, locale);
  await press(words[locale].make);
}

async function startWaiting(cards: readonly FakeInputCard[] = [nightRoot1]) {
  await make(cards);
  await screen.findByText('Work in progress');
}

async function pass(ms: number) {
  await act(() => vi.advanceTimersByTimeAsync(ms));
}

function sent(requests: readonly RecordedRequest[], method: string, route: RegExp) {
  return requests.filter((request) => request.method === method && route.test(request.path));
}

function startIds(requests: readonly RecordedRequest[]) {
  return sent(requests, 'POST', /\/attempts$/).map(
    ({ body }) => (body as { requestId: string }).requestId,
  );
}

describe('Biochemistry lab page (WEBFORM-23)', () => {
  beforeEach(() => {
    window.localStorage.clear();
    camera.reads = null;
    vi.useFakeTimers({ shouldAdvanceTime: true });
  });

  afterEach(() => {
    cleanup();
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  describe('the bench', () => {
    it('shows each input once with its count', async () => {
      openPage();
      await lay([nightRoot1, blackSalt, nightRoot2]);

      expect(bench()).toEqual(['Night root× 2−1', 'Black salt× 1−1']);
    });

    it('takes a scanned card', async () => {
      openPage();
      await scanWith(words.en.scan, blackSalt.code);

      expect(await screen.findByText('Black salt')).toBeTruthy();
    });

    it('removes one card of an input', async () => {
      openPage();
      await lay([nightRoot1, nightRoot2]);
      await press('Remove one: Night root');

      expect(bench()).toEqual(['Night root× 1−1']);
    });

    it('keeps the keyboard focus when the last card of an input goes', async () => {
      openPage();
      await lay([nightRoot1]);
      await press('Remove one: Night root');

      expect(document.activeElement?.textContent).toBe('On the bench');
    });

    it('takes a removed card again', async () => {
      openPage();
      await lay([nightRoot1]);
      await press('Remove one: Night root');
      await lay([nightRoot1]);

      expect(bench()).toEqual(['Night root× 1−1']);
    });

    it.each([
      ['en', 'The bench is empty. Scan a card to begin.'],
      ['it', 'Il banco è vuoto. Scansiona un cartellino per iniziare.'],
    ] as const)('is empty in %s after a reset', async (locale, text) => {
      openPage({}, { locale });
      await lay([nightRoot1, blackSalt], locale);
      await press(words[locale].reset);

      expect(await screen.findByText(text)).toBeTruthy();
    });

    it.each([
      ['en', usedUpCard, 'This card is used up.'],
      ['it', usedUpCard, 'Questo cartellino è esaurito.'],
      ['en', wrongCard, "This card can't be used here."],
      ['it', wrongCard, 'Questo cartellino non può essere usato qui.'],
      ['en', { code: 'NONE' }, 'This code is not recognized.'],
      ['it', { code: 'NONE' }, 'Questo codice non è riconosciuto.'],
    ] as const)('refuses in %s the card %o', async (locale, card, text) => {
      openPage({}, { locale });
      await enter(card, locale);

      expect(await screen.findByText(text)).toBeTruthy();
    });

    it.each([
      ['en', 'This card is already on the bench.'],
      ['it', 'Questo cartellino è già sul banco.'],
    ] as const)('refuses in %s a card scanned twice', async (locale, text) => {
      openPage({}, { locale });
      await lay([nightRoot1], locale);
      await enter(nightRoot1, locale);

      expect(await screen.findByText(text)).toBeTruthy();
    });

    it('takes no more cards than a mix can hold', async () => {
      openPage({ maximumCards: 1 });
      await lay([nightRoot1]);

      expect(await screen.findByText('The bench is full.')).toBeTruthy();
    });

    it('cannot make anything while it is empty', async () => {
      openPage();

      expect(await screen.findByRole('button', { name: 'Make' })).toHaveProperty('disabled', true);
    });

    it('keeps its cards while the player looks at My products', async () => {
      openPage();
      await lay([nightRoot1]);
      fireEvent.click(screen.getByRole('link', { name: 'My products' }));
      await screen.findByText('You have no products to collect.');
      await press('Navigation');
      fireEvent.click(await screen.findByRole('link', { name: 'Biochemistry lab' }));
      await screen.findByText('On the bench');

      expect(bench()).toEqual(['Night root× 1−1']);
    });
  });

  describe('a success', () => {
    it.each([
      [
        'en',
        [
          ['Name', 'Nightshade'],
          ['Type', 'Poison'],
          ['Role', 'Toxin'],
          ['Description', 'A powder.'],
          ['Effect', 'Sleep.'],
          ['Use mode', 'Ingestion'],
          ['Efficacy', '3'],
          ['Expires on', '5/1/2027'],
        ],
      ],
      [
        'it',
        [
          ['Nome', 'Nightshade'],
          ['Tipo', 'Poison'],
          ['Ruolo', 'Tossina'],
          ['Descrizione', 'A powder.'],
          ['Effetto', 'Sleep.'],
          ["Modo d'uso", 'Ingestione'],
          ['Efficacia', '3'],
          ['Scade il', '01/05/2027'],
        ],
      ],
    ] as const)('shows in %s what was made', async (locale, expected) => {
      const product = { ...sampleToxin(), description: 'A powder.', effect: 'Sleep.' };
      openPage({ product }, { locale });
      await make([nightRoot1], locale);
      await screen.findByText(samplePickupCode);

      expect(facts()).toEqual(expected);
    });

    it('shows its picture', async () => {
      openPage();
      await make();

      expect((await screen.findByRole('img', { name: 'Nightshade' })).getAttribute('src')).toMatch(
        /\/api\/v1\/device\/substance-images\/image-antidote$/,
      );
    });

    it('clears the bench', async () => {
      openPage();
      await make([nightRoot1, blackSalt]);
      await screen.findByText(samplePickupCode);

      expect(bench()).toEqual([]);
    });

    it('is not cancelled when it is closed', async () => {
      const { requests } = openPage();
      await make();
      await screen.findByText(samplePickupCode);
      await press('Make something else');
      await waitFor(() => expect(screen.queryByText(samplePickupCode)).toBeNull());

      expect(sent(requests, 'DELETE', /attempts/)).toEqual([]);
    });
  });

  describe('a mix that makes nothing', () => {
    it.each([
      ['en', 'beyondSkill', false, 'These parts make something beyond your skill.'],
      ['it', 'beyondSkill', false, 'Queste parti creano qualcosa al di là delle tue capacità.'],
      ['en', 'nothing', false, "These parts don't make anything."],
      ['it', 'nothing', false, 'Queste parti non creano nulla.'],
      ['en', 'nothing', true, "These parts don't make anything. They were used up."],
      ['it', 'nothing', true, 'Queste parti non creano nulla. Sono state consumate.'],
    ] as const)(
      'says so in %s: %s, using up the cards: %s',
      async (locale, comesTo, failureUsesUpCards, text) => {
        openPage({ comesTo, failureUsesUpCards }, { locale });
        await make([nightRoot1], locale);

        expect(await screen.findByText(text)).toBeTruthy();
      },
    );

    it.each([
      ['beyondSkill', true, 'These parts make something beyond your skill.', 1],
      ['nothing', false, "These parts don't make anything.", 1],
      ['nothing', true, "These parts don't make anything. They were used up.", 0],
    ] as const)(
      'after %s, using up the cards: %s, leaves the right cards',
      async (comesTo, failureUsesUpCards, text, left) => {
        openPage({ comesTo, failureUsesUpCards });
        await make();
        await screen.findByText(text);

        expect(countOnBench()).toBe(left);
      },
    );

    it.each([
      ['en', 'If these parts make nothing, the cards are used up.'],
      ['it', 'Se queste parti non creano nulla, i cartellini vengono consumati.'],
    ] as const)('warns in %s before Make when it uses up the cards', async (locale, text) => {
      openPage({ failureUsesUpCards: true }, { locale });

      expect(await screen.findByText(text)).toBeTruthy();
    });

    it('does not warn when it uses up nothing', async () => {
      openPage();
      await screen.findByText('On the bench');

      expect(screen.queryByText('If these parts make nothing, the cards are used up.')).toBeNull();
    });
  });

  describe('a switch turned on while the bench is open', () => {
    const warning = 'If these parts make nothing, the cards are used up.';

    async function makeAfterTheSwitch(locale: TestLocale = 'en') {
      const world = openPage({ comesTo: 'nothing' }, { locale });
      await lay([nightRoot1], locale);
      world.lab.turnOnFailureUsesUpCards();
      await press(words[locale].make);
      return world;
    }

    it.each([
      ['en', 'The risk changed. Nothing was used up. Read the warning, then press Make again.'],
      [
        'it',
        "Il rischio è cambiato. Non è stato consumato nulla. Leggi l'avviso, poi premi di nuovo Crea.",
      ],
    ] as const)('refuses Make in %s', async (locale, text) => {
      await makeAfterTheSwitch(locale);

      expect(await screen.findByText(text)).toBeTruthy();
    });

    it('shows the warning', async () => {
      await makeAfterTheSwitch();

      expect(await screen.findByText(warning)).toBeTruthy();
    });

    it('keeps the cards on the bench', async () => {
      await makeAfterTheSwitch();
      await screen.findByText(warning);

      expect(countOnBench()).toBe(1);
    });

    it('lets the warned player make it', async () => {
      await makeAfterTheSwitch();
      await screen.findByText(warning);
      await press('Make');

      expect(
        await screen.findByText("These parts don't make anything. They were used up."),
      ).toBeTruthy();
    });
  });

  describe('a card used up elsewhere', () => {
    it('is marked when Make is refused, and the others are kept', async () => {
      const { lab } = openPage();
      await lay([nightRoot1, nightRoot2, blackSalt]);
      lab.useUpElsewhere(nightRoot2);
      await press('Make');
      await screen.findByText(usedUpText);

      expect(bench()).toEqual(['Night root× 1−1', 'Night rootUsed up× 1−1', 'Black salt× 1−1']);
    });

    it('is marked when it was used up during the wait', async () => {
      const { lab } = openPage({ waitSeconds: 5 });
      await startWaiting([nightRoot1, blackSalt]);
      lab.useUpElsewhere(blackSalt);
      await pass(5000);
      await screen.findByText(usedUpText);

      expect(bench()).toEqual(['Night root× 1−1', 'Black saltUsed up× 1−1']);
    });

    it('can be replaced', async () => {
      const { lab } = openPage();
      await lay([nightRoot1]);
      lab.useUpElsewhere(nightRoot1);
      await press('Make');
      await press('Remove one: Night root (Used up)');
      await make([nightRoot2]);

      expect(await screen.findByText(samplePickupCode)).toBeTruthy();
    });
  });

  describe('the wait', () => {
    it.each([
      ['ahead of', -3_600_000],
      ['behind', 3_600_000],
    ])(
      'asks on time after a repeated Make when the device clock is %s the server',
      async (_, clockAheadMs) => {
        const { lab } = openPage({ waitSeconds: 30, clockAheadMs });
        lab.interrupt('POST /attempts', 'answerLost');
        await make();
        await screen.findByRole('alert');
        await press('Make');
        await screen.findByText('Work in progress');
        await pass(30_000);

        expect(await screen.findByText(samplePickupCode)).toBeTruthy();
      },
    );

    it.each([
      ['ahead of', -3_600_000],
      ['behind', 3_600_000],
    ])('does not ask early when the device clock is %s the server', async (_, clockAheadMs) => {
      const { requests } = openPage({ waitSeconds: 30, clockAheadMs });
      await startWaiting();
      await pass(25_000);

      expect(sent(requests, 'POST', /\/result$/)).toEqual([]);
    });

    it('waits again when the server says that seconds are left', async () => {
      const { requests } = openPage({ waitSeconds: 30 });
      const now = vi.spyOn(performance, 'now');
      await startWaiting();
      const askedAt = performance.now() + 28_000;
      now.mockImplementation(() => askedAt);
      await pass(30_000);
      await waitFor(() => expect(sent(requests, 'POST', /\/result$/)).toHaveLength(1));
      now.mockRestore();
      await pass(3000);

      expect(await screen.findByText(samplePickupCode)).toBeTruthy();
    });

    it('can ask again for a result that was not received', async () => {
      const { lab } = openPage({ waitSeconds: 5 });
      lab.interrupt('POST /attempts/:id/result', 'answerLost');
      await startWaiting();
      await pass(5000);
      await press('Retry');

      expect(await screen.findByText(samplePickupCode)).toBeTruthy();
    });

    it.each([
      ['en', stoppedText],
      ['it', 'Questo tentativo è stato interrotto. Non è stato consumato nulla. Riprova.'],
    ] as const)('says in %s that the attempt was stopped elsewhere', async (locale, text) => {
      const { lab } = openPage({ waitSeconds: 5 }, { locale });
      await make([nightRoot1], locale);
      await screen.findByRole('dialog');
      lab.stop();
      await pass(5000);

      expect(await screen.findByText(text)).toBeTruthy();
    });

    it('keeps the list of a stopped attempt', async () => {
      const { lab } = openPage({ waitSeconds: 5 });
      await startWaiting([nightRoot1, blackSalt]);
      lab.stop();
      await pass(5000);
      await screen.findByText(stoppedText);

      expect(bench()).toEqual(['Night root× 1−1', 'Black salt× 1−1']);
    });

    it('cancels the attempt when the player presses Stop', async () => {
      const { requests } = openPage({ waitSeconds: 30 });
      await startWaiting();
      await press('Stop');

      await waitFor(() => expect(sent(requests, 'DELETE', /attempts/)).toHaveLength(1));
    });

    it('keeps the list when the player presses Stop', async () => {
      openPage({ waitSeconds: 30 });
      await startWaiting();
      await press('Stop');
      await waitFor(() => expect(screen.queryByText('Work in progress')).toBeNull());

      expect(bench()).toEqual(['Night root× 1−1']);
    });

    it('still tells what was made when the result overtakes Stop', async () => {
      openPage({ waitSeconds: 5 });
      const answerNow = globalThis.fetch;
      let release = () => undefined as void;
      const released = new Promise<void>((resolve) => {
        release = resolve;
      });
      vi.stubGlobal('fetch', async (...request: Parameters<typeof fetch>) => {
        const answer = await answerNow(...request);
        if (String(request[0]).endsWith('/result')) {
          await released;
        }
        return answer;
      });
      await startWaiting();
      await pass(5000);
      await press('Stop');
      await waitFor(() => expect(screen.queryByText('Work in progress')).toBeNull());
      release();

      expect(await screen.findByText(samplePickupCode)).toBeTruthy();
    });

    it('still tells what was made when the result was lost before Stop', async () => {
      const { lab } = openPage({ waitSeconds: 5 });
      lab.interrupt('POST /attempts/:id/result', 'answerLost');
      await startWaiting();
      await pass(5000);
      await screen.findByRole('button', { name: 'Retry' });
      await press('Stop');

      expect(await screen.findByText(samplePickupCode)).toBeTruthy();
    });

    it('makes nothing after Stop when the server never got the request', async () => {
      const { lab, requests } = openPage({ waitSeconds: 5 });
      lab.interrupt('POST /attempts/:id/result', 'requestLost');
      await startWaiting();
      await pass(5000);
      await screen.findByRole('button', { name: 'Retry' });
      await press('Stop');
      await waitFor(() => expect(sent(requests, 'POST', /result$/)).toHaveLength(2));

      expect(bench()).toEqual(['Night root× 1−1']);
    });

    it('does not ask for the result when Stop did not reach the server', async () => {
      const { lab, requests } = openPage({ waitSeconds: 5 });
      lab.interrupt('POST /attempts/:id/result', 'requestLost');
      lab.interrupt('DELETE /attempts/:id', 'requestLost');
      await startWaiting();
      await pass(5000);
      await screen.findByRole('button', { name: 'Retry' });
      await press('Stop');
      await pass(1000);

      expect(sent(requests, 'POST', /result$/)).toHaveLength(1);
    });

    it('cancels the attempt when the player leaves the page', async () => {
      const { requests } = openPage({ waitSeconds: 30 });
      await startWaiting();
      cleanup();

      await waitFor(() => expect(sent(requests, 'DELETE', /attempts/)).toHaveLength(1));
    });
  });

  describe('a start whose answer was lost', () => {
    async function loseStart(options: FakeWorkbenchOptions = {}) {
      const world = openPage(options);
      world.lab.interrupt('POST /attempts', 'answerLost');
      await make();
      await screen.findByRole('alert');
      return world;
    }

    it('is repeated with the same request id for the same cards', async () => {
      const { requests } = await loseStart();
      await press('Make');
      await screen.findByText(samplePickupCode);

      expect(new Set(startIds(requests)).size).toBe(1);
    });

    it('is never repeated by itself', async () => {
      const { requests } = await loseStart();
      await pass(60_000);

      expect(startIds(requests)).toHaveLength(1);
    });

    it('is closed before other cards are used', async () => {
      const { requests } = await loseStart();
      await enter(blackSalt);
      await screen.findByText('Black salt');
      await press('Make');
      await screen.findByText(samplePickupCode);

      expect(sent(requests, 'POST', /\/closed-requests$/).map(({ body }) => body)).toEqual([
        { requestId: startIds(requests)[0] },
      ]);
    });

    it('has its attempt cancelled before other cards are used', async () => {
      const { requests } = await loseStart({ waitSeconds: 30 });
      await enter(blackSalt);
      await screen.findByText('Black salt');
      await press('Make');
      await screen.findByText('Work in progress');

      expect(sent(requests, 'DELETE', /\/attempt-1$/)).toHaveLength(1);
    });
  });

  it.each([
    ['en', 'Too many attempts. Wait a minute and try again.'],
    ['it', 'Troppi tentativi. Attendi un minuto e riprova.'],
  ] as const)('says in %s that there were too many attempts', async (locale, text) => {
    const { lab } = openPage({}, { locale });
    lab.interrupt('POST /attempts', { status: 429, code: 'errors.tooManyWorkbenchAttempts' });
    await make([nightRoot1], locale);

    expect(await screen.findByText(text)).toBeTruthy();
  });

  it('can load again after a failure', async () => {
    const lab = new FakeWorkbench().interrupt('GET', 'requestLost');
    openPlayerPage({
      locale: 'en',
      page: 'biochemistry-lab',
      features: [biochemistryLabFeature],
      server: { biochemistryLab: lab },
    });
    await press('Retry');

    expect(await screen.findByText('On the bench')).toBeTruthy();
  });

  it('is refused when the session does not offer it', async () => {
    openPage({}, { hasFeature: false });

    expect(await screen.findByRole('alert')).toBeTruthy();
  });

  it('is opened from the character home', async () => {
    openPage({}, { page: 'home' });
    fireEvent.click(await screen.findByRole('link', { name: 'Biochemistry lab' }));

    expect(await screen.findByRole('button', { name: 'Scan card' })).toBeTruthy();
  });

  it('is not needed for the My products tile', async () => {
    openPlayerPage({
      locale: 'en',
      page: 'home',
      features: [characterProductsFeature],
      server: { products: new FakeCharacterProducts([sampleProduct()]) },
    });
    fireEvent.click(await screen.findByRole('link', { name: 'My products' }));

    expect(await screen.findByText('K7QM2X')).toBeTruthy();
  });
});
