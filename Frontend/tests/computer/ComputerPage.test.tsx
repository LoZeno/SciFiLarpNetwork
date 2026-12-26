import { cleanup, fireEvent, screen, waitFor } from '@testing-library/react';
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
  return {
    encryption,
    requests: openPlayerPage({
      locale,
      page: 'computer',
      features: hasFeature ? [computerFeature] : [],
      server: { encryption },
    }),
  };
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
        ['Encryption level you give', '2'],
      ],
    ],
    [
      'it',
      [
        ['Richiesta da', 'vex'],
        ['Da cifrare', 'Cartella'],
        ['Livello di cifratura che dai', '2'],
      ],
    ],
  ] as const)('shows in %s the owner, the kind of item and the level', async (locale, shown) => {
    openPage({}, locale);
    await openRequest(sampleRequestCode, locale);
    await screen.findByText('vex');

    expect(facts()).toEqual(shown);
  });

  it('names no owner without an inbox on this network', async () => {
    openPage({ waiting: [{ itemKind: 'file' }] });
    await openRequest();
    await screen.findByText('File');

    expect(facts()).toEqual([
      ['To encrypt', 'File'],
      ['Encryption level you give', '2'],
    ]);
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

  it('asks for as many keys as the level', async () => {
    openPage({ level: 3 });
    await openRequest();
    await press('Start encryption');

    expect(await screen.findByRole('progressbar', { name: 'Keys found' })).toHaveProperty('max', 3);
  });

  it('shows the minigame in place of the facts', async () => {
    openPage();
    await openRequest();
    await press('Start encryption');
    await screen.findByRole('progressbar', { name: 'Keys found' });

    expect(facts()).toEqual([]);
  });

  it('sends nothing before every key is found', async () => {
    const { requests } = openPage();
    await openRequest();
    await press('Start encryption');
    fireEvent.keyDown(await screen.findByRole('group', { name: words.en.terminal }), { key: 'A' });

    expect(approvals(requests)).toEqual([]);
  });

  it('can be played with the buttons of the keypad', async () => {
    const { requests } = openPage({ level: 1 });
    await openRequest();
    await press('Start encryption');
    await press('Show accessible keypad');
    for (const key of 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789') {
      const button = screen.queryByRole('button', { name: `Enter character ${key}` });
      if (button !== null) {
        fireEvent.click(button);
      }
    }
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
