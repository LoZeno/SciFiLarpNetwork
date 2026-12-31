import { cleanup, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { FakeBreachNode } from '../../stories/fakeApi/fakeBreaches';
import type { FakeBreachMessage } from '../../stories/fakeApi/fakeBreachMessages';
import { click, makeHits, pass } from '../hacking/openHackingChallenge';
import { chooseDatapad, headings, openBreached } from './openHackingAccess';

const inboxAddress = '/networks/enemy/hacking-access?node=inbox-1';
const sentAddress = `${inboxAddress}&view=sent`;
const supplyAddress = `${inboxAddress}&message=supply`;
const copiesPath = '/api/v1/device/breach/copies';
const captainsLog = { 'PAD-7': "Captain's log", 'PAD-8': 'Field notes' };

const supply: FakeBreachMessage = {
  placeId: 'supply',
  title: 'Supply run',
  body: 'Meet at the **dock**.',
  addresses: ['rook@enemy'],
  attachments: [{ attachmentId: 'map', title: 'Dock map', body: 'Gate 4.' }],
};
const encrypted: FakeBreachMessage = { ...supply, level: 4 };
const hidden: FakeBreachMessage = { ...supply, isHidden: true };
const reply: FakeBreachMessage = {
  placeId: 'reply',
  view: 'sent',
  title: 'On my way',
  body: 'Soon.',
  addresses: ['rook@enemy', 'vex@enemy'],
};

type Setting = NonNullable<Parameters<typeof openBreached>[0]>;

function openInbox(
  messages: readonly FakeBreachMessage[],
  { breaches, path = inboxAddress, ...setting }: Setting = {},
) {
  const inbox: FakeBreachNode = {
    nodeId: 'inbox-1',
    kind: 'inbox',
    label: 'mira@enemy',
    isOpen: true,
    messages,
  };
  return openBreached({
    ...setting,
    path,
    breaches: { datapads: captainsLog, ...breaches, nodes: [inbox] },
  });
}

/** Opens the supply message with a datapad chosen for the copies. */
function openSupply({ breaches, ...setting }: Setting = {}) {
  return openInbox([supply], {
    path: supplyAddress,
    breaches: { datapadName: captainsLog['PAD-7'], ...breaches },
    ...setting,
  });
}

function copyBodies(requests: Awaited<ReturnType<typeof openBreached>>['requests']) {
  return requests
    .filter(({ path }) => path === copiesPath)
    .map(({ body }) => body as { readonly requestId: string; readonly attachmentId?: string });
}

async function press(name: string | RegExp) {
  click(name);
  await pass(1_000);
}

async function follow(name: string | RegExp) {
  screen.getByRole('link', { name }).click();
  await pass(1_000);
}

async function hack() {
  await press(/rook@enemy/);
  click('Start');
  await pass(100);
  await makeHits(3);
  await pass(1_000);
}

function rows() {
  return screen.queryAllByRole('listitem').map(({ textContent }) => textContent);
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

describe('Messages of an open inbox', () => {
  it.each([
    ['en', 'From: rook@enemy'],
    ['it', 'Da: rook@enemy'],
  ] as const)('shows in %s who sent a received message', async (locale, sender) => {
    await openInbox([supply, reply], { locale });

    expect(rows()).toEqual([expect.stringMatching(new RegExp(`^Supply run${sender}`))]);
  });

  it.each([
    ['en', 'To: rook@enemy, vex@enemy'],
    ['it', 'A: rook@enemy, vex@enemy'],
  ] as const)('shows in %s who a sent message went to', async (locale, recipients) => {
    await openInbox([supply, reply], { locale, path: sentAddress });

    expect(rows()).toEqual([expect.stringMatching(new RegExp(`^On my way${recipients}`))]);
  });

  it('changes to the sent messages', async () => {
    await openInbox([supply, reply]);

    await follow('Sent');

    expect(screen.queryByText('On my way')).not.toBeNull();
  });

  it.each([
    ['en', 'Locked', 'Hidden'],
    ['it', 'Bloccato', 'Nascosto'],
  ] as const)('marks in %s a hidden message, without its title', async (locale, locked, mark) => {
    await openInbox([hidden], { locale });

    expect(rows()).toEqual([expect.stringMatching(new RegExp(`^${locked}${mark}`))]);
  });

  it('shows the level of a lock when the game shows levels to hackers', async () => {
    await openInbox([{ ...encrypted, isHidden: true }], { breaches: { showsLevels: true } });

    expect(screen.queryByText('Encrypted, level 5')).not.toBeNull();
  });

  it.each([
    ['en', inboxAddress, 'No messages have arrived yet.'],
    ['it', inboxAddress, 'Non è ancora arrivato nessun messaggio.'],
    ['en', sentAddress, 'No messages have been sent from this inbox yet.'],
    ['it', sentAddress, 'Da questa casella non è ancora stato inviato nessun messaggio.'],
  ] as const)('says in %s that a view is empty: %s', async (locale, path, text) => {
    await openInbox([], { locale, path });

    expect(screen.queryByText(text)).not.toBeNull();
  });

  it('leads to older messages', async () => {
    const messages = Array.from({ length: 21 }, (_, index) => ({
      ...supply,
      placeId: `message-${index}`,
      title: `Report ${index}`,
    }));
    await openInbox(messages);

    await follow('Next page');

    expect(screen.queryByText('Report 20')).not.toBeNull();
  });

  it('starts a challenge on a locked message', async () => {
    const { requests } = await openInbox([encrypted]);

    await press(/rook@enemy/);
    await press('Start');

    expect(
      requests.find(({ method, path }) => method === 'POST' && path.endsWith('/hacking-challenges'))
        ?.body,
    ).toMatchObject({ target: 'message', targetId: 'supply' });
  });

  it('names only the first three recipients of a sent message in its challenge', async () => {
    const addresses = ['#ada@enemy', '#bo@enemy', '#cy@enemy', '#di@enemy', '#ed@enemy'];
    await openInbox([{ ...encrypted, view: 'sent', addresses }]);

    await follow('Sent');
    await press(/Locked/);

    expect(screen.queryByText(/^To: #ada@enemy, #bo@enemy, #cy@enemy \+2 · /)).not.toBeNull();
  });

  it('can go on with a challenge after a reload', async () => {
    await openInbox([encrypted], {
      challenges: { requiredHits: 3, running: { target: 'message', targetId: 'supply' } },
    });
    await press('Continue');
    await makeHits(3);
    await pass(1_000);

    await press('Close');

    expect(headings()[1]).toBe('Supply run');
  });

  it('leads back to the nodes', async () => {
    await openInbox([supply]);

    await press('Back to nodes');

    expect(headings()).toContain('Nodes');
  });

  it('says that the inbox has closed when its level was raised', async () => {
    await openInbox([supply], {
      prepare: (breaches) =>
        breaches.interrupt('GET /breach/nodes/inbox-1/messages/inbox', {
          status: 403,
          code: 'errors.nodeNotOpen',
        }),
    });

    expect(screen.getByRole('alert').textContent).toContain('Open this node first.');
  });
});

describe('Message of an open inbox', () => {
  it('shows its text', async () => {
    await openInbox([supply]);

    await follow(/Supply run/);

    expect(screen.getByRole('region', { name: 'Text' }).textContent).toBe('Meet at the dock.');
  });

  it('shows its attachments', async () => {
    await openSupply();

    expect(screen.getByRole('region', { name: 'Attachments' }).textContent).toContain('Gate 4.');
  });

  it('is shown once its challenge was won and closed', async () => {
    await openInbox([hidden]);
    await hack();

    await press('Close');

    expect(headings()[1]).toBe('Supply run');
  });

  it('is not read while the panel of its challenge is still in front', async () => {
    const { requests } = await openInbox([encrypted]);

    await hack();

    expect(requests.some(({ path }) => path.endsWith('/messages/supply/open'))).toBe(false);
  });

  it('is marked as decoded when it was hacked', async () => {
    const { requests } = await openInbox([encrypted]);
    await hack();

    await press('Close');

    expect(requests.some(({ path }) => path.endsWith('/messages/supply/decoding'))).toBe(true);
  });

  it('leads back to the page of the list it was on', async () => {
    await openInbox([supply, reply], { path: `${sentAddress}&message=reply` });

    await press('Back to messages');

    expect(screen.queryByText('On my way')).not.toBeNull();
  });

  it('offers the hacker nothing that changes the inbox', async () => {
    await openSupply();

    expect(
      screen
        .getAllByRole('button')
        .map(({ textContent }) => textContent)
        .filter((text) => /reply|hide|contacts/i.test(text ?? '')),
    ).toEqual([]);
  });

  it.each([
    ['en', 'gone', [], 'This message is no longer there.'],
    ['it', 'gone', [], "Questo messaggio non c'è più."],
    ['en', 'locked', [encrypted], 'This message is locked. Hack it to open it.'],
    ['it', 'locked', [encrypted], 'Questo messaggio è bloccato. Per aprirlo devi hackerarlo.'],
  ] as const)('says in %s that it is %s', async (locale, _state, messages, text) => {
    await openInbox(messages, { locale, path: supplyAddress });

    expect(screen.getByRole('alert').textContent).toContain(text);
  });
});

describe('Copy of a message', () => {
  it.each(['Copy to datapad', 'Copy to datapad: Dock map'])(
    'waits for a datapad: %s',
    async (name) => {
      await openInbox([supply], { path: supplyAddress });

      expect(screen.getByRole<HTMLButtonElement>('button', { name }).disabled).toBe(true);
    },
  );

  it.each([
    ['en', 'To copy this message or an attachment, first choose a datapad below.'],
    ['it', 'Per copiare questo messaggio o un allegato, scegli prima un datapad qui sotto.'],
  ] as const)('asks in %s for a datapad', async (locale, text) => {
    await openInbox([supply], { locale, path: supplyAddress });

    expect(screen.queryByText(text)).not.toBeNull();
  });

  it.each([
    ['Copy to datapad', undefined],
    ['Copy to datapad: Dock map', 'map'],
  ])('takes what was chosen: %s', async (name, attachmentId) => {
    const { requests } = await openSupply();

    await press(name);

    expect(copyBodies(requests).map((body) => body.attachmentId)).toEqual([attachmentId]);
  });

  it.each([
    ['en', 'Copy to datapad: Dock map', "Copied to Captain's log."],
    ['it', 'Copia su datapad: Dock map', "Copiato su Captain's log."],
  ] as const)('says in %s where an attachment went', async (locale, button, text) => {
    await openSupply({ locale });

    await press(button);

    expect(screen.queryByText(text)).not.toBeNull();
  });

  it('says why the datapad refused', async () => {
    await openSupply({
      prepare: (breaches) =>
        breaches.interrupt('POST /breach/copies', { status: 409, code: 'errors.datapadFull' }),
    });

    await press('Copy to datapad');

    expect(screen.getByRole('alert').textContent).toContain('full');
  });

  it('keeps its request id after a lost answer and a copy of an attachment', async () => {
    const { requests } = await openSupply({
      prepare: (breaches) => breaches.interrupt('POST /breach/copies', 'answerLost'),
    });
    await press('Copy to datapad');
    await press('Copy to datapad: Dock map');

    await press('Copy to datapad');

    const [first, attachment, last] = copyBodies(requests).map(({ requestId }) => requestId);
    expect([last === first, attachment === first]).toEqual([true, false]);
  });

  it('goes to another datapad once that is chosen', async () => {
    await openSupply();
    await chooseDatapad('PAD-8');

    await press('Copy to datapad');

    expect(screen.queryByText('Copied to Field notes.')).not.toBeNull();
  });

  it('closes the page when the connection was closed', async () => {
    const { breaches } = await openSupply();
    breaches.end();

    await press('Copy to datapad');

    expect(screen.queryByText('The connection was closed.')).not.toBeNull();
  });
});
