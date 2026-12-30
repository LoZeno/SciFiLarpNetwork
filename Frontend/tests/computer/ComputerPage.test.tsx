import { act, cleanup, fireEvent, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
  computerFeature,
  FakeEncryption,
  sampleRequestCode,
  type FakeEncryptionOptions,
} from '../../stories/fakeApi/fakeEncryption';
import type { RecordedRequest } from '../device/deviceTestServer';
import { playMinigame } from '../encryption/playMinigame';
import {
  facts,
  openPlayerPage,
  press,
  scanWith,
  unknownQrCode,
  type TestLocale,
} from '../identification/cardPage';
import { camera } from '../scanning/fakeCamera';

vi.mock('../../src/scanning/qrScanner', () => import('../scanning/fakeCamera'));

const words = {
  en: {
    type: 'Type request code',
    field: 'Request code',
    open: 'Open request',
    start: 'Start encryption',
    terminal: 'Fictional terminal display',
    complete: 'ENCRYPTED',
    expired:
      "This request is no longer valid, or it was made on another network. Sign in to the owner's network or ask for a new code.",
    noAnswer: 'No answer from the server. Your work is kept.',
  },
  it: {
    type: 'Digita il codice di richiesta',
    field: 'Codice di richiesta',
    open: 'Apri la richiesta',
    start: 'Avvia la cifratura',
    terminal: 'Schermata del terminale fittizio',
    complete: 'CIFRATO',
    expired:
      "Questa richiesta non è più valida, oppure è stata creata su un'altra rete. Accedi alla rete del proprietario o chiedi un nuovo codice.",
    noAnswer: 'Nessuna risposta dal server. Il tuo lavoro è conservato.',
  },
} as const;

const approvalRequest = 'POST /computer/encryption-requests/:id/approval';

interface World {
  readonly encryption: FakeEncryption;
  readonly requests: readonly RecordedRequest[];
}

function openPage(
  options: FakeEncryptionOptions = {},
  locale: TestLocale = 'en',
  hasFeature = true,
): World {
  const encryption = new FakeEncryption({
    waiting: [{ itemKind: 'folder', ownerInboxName: 'vex' }],
    level: 2,
    ...options,
  });
  return { encryption, requests: showPage(encryption, locale, hasFeature) };
}

function showPage(encryption: FakeEncryption, locale: TestLocale = 'en', hasFeature = true) {
  return openPlayerPage({
    locale,
    page: 'computer',
    features: hasFeature ? [computerFeature] : [],
    server: { encryption },
  });
}

async function openRequest(code: string = sampleRequestCode, locale: TestLocale = 'en') {
  await press(words[locale].type);
  fireEvent.change(await screen.findByLabelText(words[locale].field), { target: { value: code } });
  await press(words[locale].open);
}

async function openAndPlay(locale: TestLocale = 'en') {
  await openRequest(sampleRequestCode, locale);
  await press(words[locale].start);
  await playMinigame(words[locale].terminal);
}

async function progressBar() {
  return screen.findByRole<HTMLProgressElement>('progressbar', { name: 'Encryption progress' });
}

async function chooseLevel(level: number) {
  fireEvent.change(await screen.findByRole('combobox'), { target: { value: String(level) } });
}

function approvals(requests: readonly RecordedRequest[]) {
  return requests.filter(({ path }) => path.endsWith('/approval'));
}

describe('Computer page (WEBFORM-22)', () => {
  beforeEach(() => {
    window.localStorage.clear();
    camera.reads = null;
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  it.each([
    [
      'en',
      [
        ['Requested by', 'vex'],
        ['To encrypt', 'Folder'],
      ],
    ],
    [
      'it',
      [
        ['Richiesta da', 'vex'],
        ['Da cifrare', 'Cartella'],
      ],
    ],
  ] as const)('shows in %s the owner and the kind of item', async (locale, shown) => {
    openPage({}, locale);
    await openRequest(sampleRequestCode, locale);
    await screen.findByText('vex');

    expect(facts()).toEqual(shown);
  });

  it.each([
    ['en', 'inbox', 'Inbox'],
    ['en', 'storage', 'Storage'],
    ['it', 'inbox', 'Casella'],
    ['it', 'storage', 'Archivio'],
  ] as const)('names in %s a whole %s', async (locale, itemKind, name) => {
    openPage({ waiting: [{ itemKind, ownerInboxName: 'vex' }] }, locale);
    await openRequest(sampleRequestCode, locale);
    await screen.findByText('vex');

    expect(facts()[1]?.[1]).toBe(name);
  });

  it('names no owner without an inbox on this network', async () => {
    openPage({ waiting: [{ itemKind: 'file' }] });
    await openRequest();
    await screen.findByText('File');

    expect(facts()).toEqual([['To encrypt', 'File']]);
  });

  it('opens a request by its scanned code', async () => {
    openPage();
    await scanWith('Scan request code', sampleRequestCode);

    expect(await screen.findByText('vex')).toBeTruthy();
  });

  it('opens a request typed in lower case', async () => {
    openPage();
    await openRequest(sampleRequestCode.toLowerCase());

    expect(await screen.findByText('vex')).toBeTruthy();
  });

  it.each([
    ['en', 'This request code is not recognised.'],
    ['it', 'Questo codice di richiesta non è riconosciuto.'],
  ] as const)('says in %s that a code is unknown', async (locale, text) => {
    openPage({}, locale);
    await openRequest('ZZZZZZ', locale);

    expect(await screen.findByText(text)).toBeTruthy();
  });

  it('says that a QR code of something else is unknown', async () => {
    openPage();
    await scanWith('Scan request code', unknownQrCode);

    expect(await screen.findByText('This request code is not recognised.')).toBeTruthy();
  });

  it.each(['en', 'it'] as const)('says in %s that a used request is over', async (locale) => {
    openPage({ waiting: [{ state: 'used' }] }, locale);
    await openRequest(sampleRequestCode, locale);

    expect(await screen.findByText(words[locale].expired)).toBeTruthy();
  });

  it.each(['en', 'it'] as const)('says in %s that the item is encrypted', async (locale) => {
    openPage({}, locale);
    await openAndPlay(locale);

    expect(await screen.findByText(words[locale].complete)).toBeTruthy();
  });

  it.each([
    ['en', ['Level 1, at least 30 s', 'Level 2, at least 1 min', 'Level 3, at least 1 min 30 s']],
    ['it', ['Livello 1, almeno 30 s', 'Livello 2, almeno 1 min', 'Livello 3, almeno 1 min 30 s']],
  ] as const)('offers in %s every level up to the own one', async (locale, choices) => {
    openPage({ level: 3 }, locale);
    await openRequest(sampleRequestCode, locale);
    const { options } = await screen.findByRole<HTMLSelectElement>('combobox');

    expect([...options].map(({ text }) => text)).toEqual(choices);
  });

  it('preselects the own level', async () => {
    openPage({ level: 3 });
    await openRequest();

    expect((await screen.findByRole<HTMLSelectElement>('combobox')).value).toBe('3');
  });

  it('gives the level the helper chose', async () => {
    const { encryption } = openPage({ level: 4 });
    await openRequest();
    await chooseLevel(2);
    await press('Start encryption');
    await playMinigame();
    await screen.findByText('ENCRYPTED');

    expect(encryption.requests[0]?.level).toBe(2);
  });

  it.each([
    ['en', "You can't give that level."],
    ['it', 'Non puoi assegnare quel livello.'],
  ] as const)('says in %s that the level is no longer allowed', async (locale, text) => {
    const { encryption } = openPage({}, locale);
    encryption.interrupt(approvalRequest, {
      status: 403,
      code: 'errors.encryptionLevelNotAllowed',
    });
    await openAndPlay(locale);

    expect(await screen.findByText(text)).toBeTruthy();
  });

  it.each([
    [1, 90],
    [4, 360],
  ])('asks for level %d for %d keys', async (level, keys) => {
    openPage({ level });
    await openRequest();
    await press('Start encryption');

    expect((await progressBar()).max).toBe(keys);
  });

  it('shows the minigame in place of the facts', async () => {
    openPage();
    await openRequest();
    await press('Start encryption');
    await progressBar();

    expect(facts()).toEqual([]);
  });

  it('sends nothing before every key is pressed', async () => {
    const { requests } = openPage();
    await openRequest();
    await press('Start encryption');
    fireEvent.keyDown(await screen.findByRole('group', { name: words.en.terminal }), { key: 'A' });

    expect(approvals(requests)).toEqual([]);
  });

  it('can be played with the buttons of the keypad', async () => {
    const { requests } = openPage({ level: 1, encryptionSecondsPerLevel: 0 });
    await openRequest();
    await press('Start encryption');
    await press('Show accessible keypad');
    await press('Enter character A');
    await screen.findByText('ENCRYPTED');

    expect(approvals(requests)).toHaveLength(1);
  });

  it.each([
    ['expires', 'expired', 'en'],
    ['expires', 'expired', 'it'],
    ['is cancelled', 'cancelled', 'en'],
  ] as const)('says that a request %s during the minigame (%s, %s)', async (_, state, locale) => {
    const { encryption } = openPage({}, locale);
    await openRequest(sampleRequestCode, locale);
    await press(words[locale].start);
    encryption.endLast(state);
    await playMinigame(words[locale].terminal);

    expect(await screen.findByText(words[locale].expired)).toBeTruthy();
  });

  it('never says encrypted when the approval is refused', async () => {
    const { encryption } = openPage();
    await openRequest();
    await press('Start encryption');
    encryption.endLast('expired');
    await playMinigame();
    await screen.findByText(words.en.expired);

    expect(screen.queryByText('ENCRYPTED')).toBeNull();
  });

  it.each(['en', 'it'] as const)('says in %s that the approval got no answer', async (locale) => {
    const { encryption } = openPage({}, locale);
    encryption.interrupt(approvalRequest, 'requestLost');
    await openAndPlay(locale);

    expect(await screen.findByText(words[locale].noAnswer)).toBeTruthy();
  });

  it.each([
    ['had arrived', 'answerLost'],
    ['had not arrived', 'requestLost'],
  ] as const)('tries again without a new minigame when the approval %s', async (_, lost) => {
    const { encryption } = openPage();
    encryption.interrupt(approvalRequest, lost);
    await openAndPlay();
    await press('Try again');

    expect(await screen.findByText('ENCRYPTED')).toBeTruthy();
  });

  it('sends the same request id again after a lost answer', async () => {
    const { encryption, requests } = openPage();
    encryption.interrupt(approvalRequest, 'answerLost');
    await openAndPlay();
    await press('Try again');
    await screen.findByText('ENCRYPTED');
    const ids = approvals(requests).map(({ body }) => (body as { requestId: string }).requestId);

    expect([ids.length, new Set(ids).size]).toEqual([2, 1]);
  });

  describe('pace of the minigame', () => {
    beforeEach(() => {
      vi.useFakeTimers({ shouldAdvanceTime: false });
    });

    afterEach(() => {
      vi.useRealTimers();
    });

    /** Lets everything that waits for an answer or an animation go on. */
    async function settle() {
      for (let step = 0; step < 5; step++) {
        await pass(200);
      }
    }

    async function pass(ms: number) {
      await act(() => vi.advanceTimersByTimeAsync(ms));
    }

    function click(name: string) {
      fireEvent.click(screen.getByRole('button', { name }));
    }

    async function startGame(options: FakeEncryptionOptions = {}) {
      const world = openPage({ level: 1, ...options });
      await settle();
      await resumeGame();
      return world;
    }

    /** Enters the same code again, which goes on with the game. */
    async function resumeGame() {
      click('Type request code');
      await settle();
      fireEvent.change(screen.getByLabelText('Request code'), {
        target: { value: sampleRequestCode },
      });
      click('Open request');
      await settle();
      click('Start encryption');
      await settle();
    }

    function bar() {
      return screen.getByRole<HTMLProgressElement>('progressbar', { name: 'Encryption progress' });
    }

    function type(count: number) {
      for (let key = 0; key < count; key++) {
        fireEvent.keyDown(screen.getByRole('group', { name: words.en.terminal }), { key: 'a' });
      }
    }

    /** Types ten keys a second, more than three times the cap. */
    async function mash(seconds: number) {
      for (let tenth = 0; tenth < seconds * 10; tenth++) {
        type(1);
        await pass(100);
      }
    }

    it('fills half the bar with half the keys', async () => {
      await startGame({ encryptionSecondsPerLevel: 2 });
      type(3);

      expect(bar().value / bar().max).toBe(0.5);
    });

    it('does not count keys faster than the cap', async () => {
      await startGame();
      type(10);

      expect(bar().value).toBe(3);
    });

    it('goes on from the same key after it is closed', async () => {
      await startGame();
      await mash(10);
      const reached = bar().value;
      click('Close');
      await settle();
      await resumeGame();

      expect(bar().value).toBe(reached);
    });

    it('goes on from the same key after a reload', async () => {
      const { encryption } = await startGame();
      await mash(10);
      const reached = bar().value;
      cleanup();
      showPage(encryption);
      await settle();
      await resumeGame();

      expect(bar().value).toBe(reached);
    });

    it('does not count the time away as playing', async () => {
      const { encryption, requests } = await startGame();
      await mash(10);
      cleanup();
      await pass(60_000);
      showPage(encryption);
      await settle();
      await resumeGame();
      await mash(19);

      expect([bar().value < bar().max, approvals(requests)]).toEqual([true, []]);
    });

    it('does not show the progress of another character on the device', async () => {
      await startGame();
      await mash(5);
      cleanup();
      showPage(
        new FakeEncryption({
          characterId: 'character-2',
          waiting: [{ itemKind: 'folder', ownerInboxName: 'vex' }],
          level: 1,
        }),
      );
      await settle();
      await resumeGame();

      expect(bar().value).toBe(0);
    });

    it('cannot end level 1 before 30 seconds, however fast the helper types', async () => {
      const { requests } = await startGame();
      await mash(29.9);

      expect([bar().value, approvals(requests)]).toEqual([89, []]);
    });

    it('ends level 1 after 30 seconds for a helper who types at the cap', async () => {
      const { requests } = await startGame();
      await mash(30.1);
      await settle();

      expect(approvals(requests)).toHaveLength(1);
    });
  });

  it('shows the time of each level as the server worked it out', async () => {
    openPage({ level: 2, filesToEncrypt: 3 });
    await openRequest();
    const choices = await screen.findAllByRole('option');

    expect(choices.map(({ textContent }) => textContent)).toEqual([
      'Level 1, at least 1 min 30 s',
      'Level 2, at least 3 min',
    ]);
  });

  it('offers only the level of the folder for a move', async () => {
    openPage({
      level: 4,
      waiting: [{ itemKind: 'file', move: { parentFolderId: 'folder-notes', level: 3 } }],
    });
    await openRequest();
    const choices = await screen.findAllByRole<HTMLOptionElement>('option');

    expect(choices.map(({ value }) => value)).toEqual(['3']);
  });

  it.each([
    ['en', 'This goes into an encrypted folder, so its level is fixed.'],
    ['it', 'Va in una cartella cifrata, quindi il livello è fisso.'],
  ] as const)('says in %s why a move has only one level', async (locale, text) => {
    openPage(
      {
        level: 4,
        waiting: [{ itemKind: 'file', move: { parentFolderId: 'folder-notes', level: 3 } }],
      },
      locale,
    );
    await openRequest(sampleRequestCode, locale);

    expect(await screen.findByText(text)).toBeTruthy();
  });

  it('says nothing of a fixed level when it is for no move', async () => {
    openPage();
    await openRequest();
    await screen.findByRole('combobox');

    expect(screen.queryByText(/its level is fixed/)).toBeNull();
  });

  it.each([
    ['en', 'This needs an encryption level of 3.'],
    ['it', 'Serve un livello di cifratura 3.'],
  ] as const)('says in %s which level a helper lacks', async (locale, text) => {
    openPage(
      {
        level: 2,
        waiting: [{ itemKind: 'file', move: { parentFolderId: 'folder-notes', level: 3 } }],
      },
      locale,
    );
    await openRequest(sampleRequestCode, locale);

    expect(await screen.findByText(text)).toBeTruthy();
  });

  it.each([
    ['en', 'The encryption is not finished yet.'],
    ['it', 'La cifratura non è ancora finita.'],
  ] as const)('says in %s that the approval came too early', async (locale, text) => {
    const { encryption } = openPage({}, locale);
    encryption.interrupt(approvalRequest, { status: 409, code: 'errors.encryptionTooEarly' });
    await openAndPlay(locale);

    expect(await screen.findByText(text)).toBeTruthy();
  });

  it.each(['errors.encryptionTooEarly', 'errors.concurrentChange'])(
    'can send an approval again after %s',
    async (code) => {
      const { encryption } = openPage();
      encryption.interrupt(approvalRequest, { status: 409, code });
      await openAndPlay();
      await press('Try again');

      expect(await screen.findByText('ENCRYPTED')).toBeTruthy();
    },
  );

  it('goes back to the code entry when the request is closed', async () => {
    openPage();
    await openRequest();
    await screen.findByText('vex');
    await press('Close');

    await waitFor(() => expect(screen.queryByText('vex')).toBeNull());
  });

  it('is not there for a character without the skill', async () => {
    openPage({}, 'en', false);

    expect(await screen.findByRole('alert')).toBeTruthy();
  });

  it('can load the screen again after a failure', async () => {
    const { encryption } = openPage();
    encryption.interrupt('GET /computer', { status: 500, code: 'errors.requestFailed' });
    await press('Retry');

    expect(await screen.findByRole('button', { name: 'Scan request code' })).toBeTruthy();
  });
});
