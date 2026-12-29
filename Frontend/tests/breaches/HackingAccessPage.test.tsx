import { act, cleanup, fireEvent, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { QrScanner } from '../../src/scanning/qrScanner';
import { click, makeHits, pass, terminal } from '../hacking/openHackingChallenge';
import {
  chooseDatapad,
  headings,
  identifyWithCode,
  openAccess,
  openBreached,
  startNetworkChallenge,
} from './openHackingAccess';

const scannedCode = 'K7QM-3XRP-W9TD';

/** A camera that reads a card's code as soon as it starts. */
vi.mock('../../src/scanning/qrScanner', () => ({
  createBrowserQrScanner: (): QrScanner => ({
    getCameraAvailability: () => 'available',
    listCameras: async () => [],
    startCamera: async (_video, _deviceId, onDecoded) => {
      queueMicrotask(() => onDecoded(scannedCode));
      return { stop: () => undefined };
    },
    decodeImage: async () => scannedCode,
  }),
}));

const accessPath = '/api/v1/device/networks/enemy/hacking-access';
const closed = 'The connection was closed.';
const protectedNetwork = 'This network is protected. Hack it to get in.';
const giveUpQuestion = 'Give up? It counts as a failure.';
const saveQuestion = 'Save your changes before you leave?';
const identified = { session: { networkId: 'enemy' } };

beforeEach(() => {
  vi.useFakeTimers();
  window.localStorage.clear();
});

afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

describe('Sign-in screen', () => {
  it.each([
    ['en', 'Hacking access'],
    ['it', 'Accesso per hacking'],
  ] as const)('links to the hacking access of its network in %s', async (locale, name) => {
    await openAccess({ path: '/networks/enemy/sign-in', locale });

    expect(screen.getByRole('link', { name }).getAttribute('href')).toBe(
      '/networks/enemy/hacking-access',
    );
  });

  it('ends the hacking session when it opens', async () => {
    const { breaches } = await openAccess({
      path: '/networks/enemy/sign-in',
      breaches: identified,
    });

    expect(breaches.isOpen).toBe(false);
  });
});

describe('Identification', () => {
  it("shows the network's name", async () => {
    await openAccess();

    expect(headings()).toEqual(['Enemy Net', 'Hacking access']);
  });

  it('sends a typed access code', async () => {
    const { requests } = await openAccess();

    await identifyWithCode();

    expect(requests.find(({ path }) => path === accessPath)?.body).toEqual({
      accessCode: 'k7qm 3xrp',
    });
  });

  it('sends a scanned access card', async () => {
    const { requests } = await openAccess();

    click('Scan access card');
    await pass(1_000);

    expect(requests.find(({ path }) => path === accessPath)?.body).toEqual({
      accessCode: scannedCode,
    });
  });

  it('sends a username and password', async () => {
    const { requests } = await openAccess();

    click('Use username and password');
    fireEvent.change(screen.getByLabelText('Username'), { target: { value: 'kira' } });
    fireEvent.change(screen.getByLabelText('Password'), { target: { value: 'stardust-7' } });
    click('Connect');
    await pass(1_000);

    expect(requests.find(({ path }) => path === accessPath)?.body).toEqual({
      userName: 'kira',
      password: 'stardust-7',
    });
  });

  it.each([
    [401, 'errors.signInNotRecognised', 'This access code is not recognised.'],
    [403, 'errors.hackingNotAllowed', "This character can't hack."],
  ])('shows refusal %i %s as a sign-in refusal', async (status, code, text) => {
    await openAccess({
      prepare: (breaches) => breaches.interrupt('POST /hacking-access', { status, code }),
    });

    await identifyWithCode();

    expect(screen.getByRole('alert').textContent).toBe(`CREDENTIALS: INVALID${text}`);
  });

  it('leads back to the sign-in screen', async () => {
    await openAccess();

    fireEvent.click(screen.getByRole('link', { name: 'Back to sign in' }));
    await pass(1_000);

    expect(headings()).toEqual(['Enemy Net', 'Sign in']);
  });
});

describe('Challenge of the network', () => {
  it('waits for a hacker who has said who they are', async () => {
    await openAccess();

    await identifyWithCode();

    expect(screen.queryByText(protectedNetwork)).not.toBeNull();
  });

  it('is not needed for a network without protection', async () => {
    await openAccess({ breaches: { level: 0 } });

    await identifyWithCode();

    expect(headings()).toContain('Nodes');
  });

  it('is played for the network, without a plug', async () => {
    const { requests } = await openAccess({ breaches: identified });

    await startNetworkChallenge();

    expect(
      requests.find(({ method, path }) => method === 'POST' && path.endsWith('/hacking-challenges'))
        ?.body,
    ).toMatchObject({ target: 'network', targetId: 'enemy', plugCode: '' });
  });

  it('offers no plug', async () => {
    await openAccess({ breaches: identified });

    click('Start hacking');
    await pass(1_000);

    expect(screen.queryByLabelText('Plug code')).toBeNull();
  });

  it.each([
    [true, '4'],
    [false, undefined],
  ])('shows the level only when the server tells it: %s', async (showsLevels, level) => {
    await openAccess({ breaches: { ...identified, level: 4, showsLevels } });

    click('Start hacking');
    await pass(1_000);

    expect(screen.queryByText('Level')?.nextElementSibling?.textContent).toBe(level);
  });

  it('says that the hacker won before it shows what is inside', async () => {
    await openAccess({ breaches: identified });
    await startNetworkChallenge();

    await makeHits(3);
    await pass(1_000);

    expect(screen.queryByRole('heading', { name: 'ACCESS GRANTED' })).not.toBeNull();
  });

  it('opens the network when it is won', async () => {
    await openAccess({ breaches: identified });
    await startNetworkChallenge();
    await makeHits(3);
    await pass(1_000);

    click('Close');
    await pass(1_000);

    expect(headings()).toEqual(['Enemy Net', 'News', 'Nodes', 'Datapad for copies']);
  });

  it('keeps the session when it is lost, and shows the wait', async () => {
    await openAccess({
      breaches: identified,
      challenges: { secondsLeft: 5, cooldownSeconds: 120 },
    });
    await startNetworkChallenge();

    await pass(8_000);

    expect(screen.queryByText(/^You can try again in/)).not.toBeNull();
  });

  it('can be gone on with after a reload', async () => {
    await openAccess({
      breaches: identified,
      challenges: { running: { target: 'network', targetId: 'enemy' } },
    });

    click('Continue');
    await pass(1_000);

    expect(terminal()).toBeDefined();
  });
});

describe('Breached network', () => {
  it('goes on after a reload', async () => {
    await openBreached();

    expect(headings()).toEqual(['Enemy Net', 'News', 'Nodes', 'Datapad for copies']);
  });

  it.each([
    ['en', 'Nothing can be reached yet.'],
    ['it', 'Per ora non si può raggiungere nulla.'],
  ] as const)('says in %s that nothing can be reached yet', async (locale, text) => {
    await openBreached({ locale });

    expect(screen.getAllByText(text)).toHaveLength(2);
  });

  it('is loaded again when that failed', async () => {
    await openBreached({
      prepare: (breaches) => breaches.interrupt('GET /breach', 'answerLost'),
    });

    click('Retry');
    await pass(1_000);

    expect(headings()).toContain('Nodes');
  });

  it('does not go on with the session of another network', async () => {
    await openAccess({ breaches: { session: { networkId: 'other', isBreached: true } } });

    expect(headings()).toEqual(['Enemy Net', 'Hacking access']);
  });

  it('follows a hacker who went on to another network in another tab', async () => {
    const { breaches } = await openBreached();

    breaches.start('other');
    await pass(31_000);

    expect(headings()).toEqual(['Other Net', 'Hacking access']);
  });
});

describe('Bar of the hacked network', () => {
  it('has no About link, which would leave the page and close the connection', async () => {
    await openBreached();

    expect(screen.queryByRole('link', { name: 'About' })).toBeNull();
  });
});

describe('Datapad for copies', () => {
  const datapads = {
    'PAD-1': 'Captain’s log',
    'PAD-2': 'Spare',
    LOCKED: 'errors.datapadEncrypted',
  };

  it('is chosen by its access code', async () => {
    await openBreached({ breaches: { datapads } });

    await chooseDatapad('PAD-1');

    expect(screen.queryByText('Captain’s log')).not.toBeNull();
  });

  it('is chosen by the QR code of its card', async () => {
    await openBreached({ breaches: { datapads: { [scannedCode]: 'Scanned pad' } } });

    click('Scan datapad card');
    await pass(1_000);

    expect(screen.queryByText('Scanned pad')).not.toBeNull();
  });

  it('is remembered by the breach', async () => {
    await openBreached({ breaches: { datapadName: 'Captain’s log' } });

    expect(screen.queryByText('Captain’s log')).not.toBeNull();
  });

  it('can be changed', async () => {
    await openBreached({ breaches: { datapads, datapadName: 'Captain’s log' } });

    await chooseDatapad('PAD-2');

    expect([screen.queryByText('Captain’s log'), screen.queryByText('Spare')?.tagName]).toEqual([
      null,
      'DD',
    ]);
  });

  it('says why one is refused', async () => {
    await openBreached({ breaches: { datapads } });

    await chooseDatapad('LOCKED');

    expect(screen.getByRole('alert').textContent).toContain(
      'This datapad is encrypted. Use one that is not.',
    );
  });
});

describe('Leave', () => {
  it('ends the breach at once', async () => {
    const { requests } = await openBreached();

    click('Leave');
    await pass(100);

    expect(
      requests.filter(
        ({ method, path }) => method === 'DELETE' && path === '/api/v1/device/hacking-session',
      ),
    ).toHaveLength(1);
  });

  it('opens the sign-in screen, also when the server does not answer', async () => {
    await openBreached({
      prepare: (breaches) => breaches.interrupt('DELETE /hacking-session', 'requestLost'),
    });

    click('Leave');
    await pass(1_000);

    expect(headings()).toEqual(['Enemy Net', 'Sign in']);
  });

  it.each([
    ['the network', false],
    ['something inside it', true],
  ])('asks first during a challenge on %s', async (_target, isInside) => {
    const { breaches } = await (isInside
      ? openBreached({ hasTestPlace: true })
      : openAccess({ breaches: identified }));
    if (isInside) {
      click('Hack');
      await pass(1_000);
      click('Start');
      await pass(100);
    } else {
      await startNetworkChallenge();
    }

    click('Leave');
    await pass(1_000);

    expect([screen.queryByText(giveUpQuestion) !== null, breaches.isOpen]).toEqual([true, true]);
  });

  it('gives up the challenge and leaves once the hacker agrees', async () => {
    const { breaches, hackingChallenges } = await openAccess({ breaches: identified });
    await startNetworkChallenge();
    click('Leave');
    await pass(1_000);

    click('Give up');
    await pass(1_000);

    expect([hackingChallenges.isRunning, breaches.isOpen]).toEqual([false, false]);
  });

  it('asks first with unsaved text', async () => {
    const { breaches } = await openBreached({ hasTestPlace: true });
    fireEvent.change(screen.getByLabelText('Note'), { target: { value: 'Draft' } });

    click('Leave');
    await pass(1_000);

    expect([screen.queryByText(saveQuestion) !== null, breaches.isOpen]).toEqual([true, true]);
  });
});

describe('Connection', () => {
  it('is kept while the page stays open', async () => {
    const { breaches } = await openAccess({ breaches: identified });
    const before = breaches.contactCount;

    await pass(120_000);

    expect(breaches.contactCount - before).toBeGreaterThanOrEqual(3);
  });

  it('survives a lost request', async () => {
    const { breaches } = await openBreached();
    breaches.interrupt('GET /hacking-session', 'requestLost');

    await pass(31_000);

    expect(headings()).toContain('Nodes');
  });

  it('is tried again soon after a lost request, because a hidden tab is slow to ask again', async () => {
    const { breaches } = await openBreached();
    breaches.interrupt('GET /hacking-session', 'requestLost');
    await pass(30_000);
    const before = breaches.contactCount;

    await pass(10_000);

    expect(breaches.contactCount).toBe(before + 1);
  });

  it.each([
    ['en', closed],
    ['it', 'La connessione è stata chiusa.'],
  ] as const)('says in %s that it was closed', async (locale, text) => {
    const { breaches } = await openBreached({ locale });

    breaches.end();
    await pass(31_000);

    expect(screen.queryByText(text)).not.toBeNull();
  });

  it('is found closed by a request too', async () => {
    const { breaches } = await openBreached();
    breaches.end();

    await chooseDatapad('PAD-1');

    expect(screen.queryByText(closed)).not.toBeNull();
  });

  it('is checked when the hacker comes back to the page', async () => {
    const { breaches } = await openBreached();
    breaches.end();

    act(() => {
      document.dispatchEvent(new Event('visibilitychange'));
    });
    await pass(1_000);

    expect(screen.queryByText(closed)).not.toBeNull();
  });

  it('does not end a later session on the device when it was closed', async () => {
    const { breaches, requests } = await openBreached();
    breaches.end();
    await pass(31_000);

    expect(requests.filter(({ method }) => method === 'DELETE')).toEqual([]);
  });

  it('leads to the sign-in screen once it was closed', async () => {
    const { breaches } = await openBreached();
    breaches.end();
    await pass(31_000);

    fireEvent.click(screen.getByRole('link', { name: 'Back to sign in' }));
    await pass(1_000);

    expect(headings()).toEqual(['Enemy Net', 'Sign in']);
  });

  it('opens the registration screen when the device is no longer known', async () => {
    const { breaches } = await openBreached();
    breaches.interrupt('GET /hacking-session', {
      status: 403,
      code: 'errors.deviceNotRegistered',
    });

    await pass(32_000);

    expect(headings()).not.toContain('Enemy Net');
  });
});
