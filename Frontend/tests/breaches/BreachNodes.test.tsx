import { cleanup, fireEvent, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { FakeBreachNode } from '../../stories/fakeApi/fakeBreaches';
import { click, makeHits, pass } from '../hacking/openHackingChallenge';
import { holdBack, removeAnimations, stubAnimations } from '../signedIn/openSignedIn';
import { headings, openBreached } from './openHackingAccess';

const accessAddress = '/networks/enemy/hacking-access';
const nodesPath = '/api/v1/device/breach/nodes';
const inbox: FakeBreachNode = { nodeId: 'inbox-1', kind: 'inbox', label: 'kira@enemy' };
const storage: FakeBreachNode = { nodeId: 'storage-1', kind: 'storage', label: 'rook@enemy' };
const lockedStorage: FakeBreachNode = { ...storage, level: 3 };
const crew: readonly FakeBreachNode[] = Array.from({ length: 45 }, (_, index) => ({
  nodeId: `inbox-${index + 1}`,
  kind: 'inbox',
  label: `crew${String(index + 1).padStart(2, '0')}@enemy`,
}));

const listHeadings = ['Enemy Net', 'News', 'Nodes', 'Datapad for copies'];
const storageHeadings = ['Enemy Net', 'rook@enemy (Storage)', 'Datapad for copies'];

function openNodes(
  nodes: readonly FakeBreachNode[],
  { breaches, ...setting }: NonNullable<Parameters<typeof openBreached>[0]> = {},
) {
  return openBreached({ ...setting, breaches: { ...breaches, nodes } });
}

function rows() {
  return screen.queryAllByRole('listitem').map(({ textContent }) => textContent);
}

async function press(name: string | RegExp) {
  click(name);
  await pass(1_000);
}

async function follow(name: string) {
  fireEvent.click(screen.getByRole('link', { name }));
  await pass(1_000);
}

async function searchFor(text: string) {
  fireEvent.change(screen.getByLabelText('Search nodes by address'), { target: { value: text } });
  await pass(1_000);
}

/** Lets the page that leaves collapse, and the next one come in, after `ms` in which it was still there. */
async function leaveAfter(ms: number, { finishAll }: ReturnType<typeof stubAnimations>) {
  await pass(ms);
  for (let step = 0; step < 5; step += 1) {
    finishAll();
    await pass(200);
  }
}

/** The last page of three, with a node that is open, and a wait that is over after 5 seconds. */
function lastPage(): FakeBreachNode[] {
  return crew.map((node, index) => {
    switch (index) {
      case 40:
        return { ...node, isOpen: true };
      case 43:
        return { ...node, level: 1 };
      case 44:
        return { ...node, level: 1, cooldownSeconds: 5 };
      default:
        return node;
    }
  });
}

async function startChallenge(node: RegExp) {
  await press(node);
  click('Start');
  await pass(100);
}

beforeEach(() => {
  vi.useFakeTimers();
  window.localStorage.clear();
});

afterEach(() => {
  cleanup();
  removeAnimations();
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

describe('Nodes', () => {
  it.each([
    ['en', ['kira@enemyInbox', 'rook@enemyStorageLocked']],
    ['it', ['kira@enemyCasella', 'rook@enemyArchivioBloccato']],
  ] as const)('are listed with their address and kind in %s', async (locale, expected) => {
    await openNodes([inbox, lockedStorage], { locale });

    expect(rows()).toEqual(expected);
  });

  it('show their level when the game shows levels to hackers', async () => {
    await openNodes([lockedStorage], { breaches: { showsLevels: true } });

    expect(rows()).toEqual(['rook@enemyStorageEncrypted, level 3']);
  });

  it.each([
    ['en', 'Open'],
    ['it', 'Aperto'],
  ] as const)('are marked in %s once they are open', async (locale, mark) => {
    await openNodes([{ ...lockedStorage, isOpen: true }], { locale });

    expect(rows()[0]?.endsWith(mark)).toBe(true);
  });

  it.each([
    ['en', 'No node can be reached right now.'],
    ['it', 'Al momento non si può raggiungere nessun nodo.'],
  ] as const)('are said in %s to be missing when there are none', async (locale, text) => {
    await openNodes([], { locale });

    expect(screen.queryByText(text)).not.toBeNull();
  });

  it('are loaded again when that failed', async () => {
    await openNodes([inbox], {
      prepare: (breaches) => breaches.interrupt('GET /breach/nodes', 'answerLost'),
    });

    await press('Retry');

    expect(rows()).toEqual(['kira@enemyInbox']);
  });

  it('are gone once the connection was closed', async () => {
    const { breaches } = await openNodes([inbox]);
    breaches.end();

    await press(/^kira@enemy/);

    expect(screen.queryByText('The connection was closed.')).not.toBeNull();
  });
});

describe('Pages of nodes', () => {
  it('have 20 nodes', async () => {
    await openNodes(crew);

    expect(rows()).toHaveLength(20);
  });

  it('are turned', async () => {
    await openNodes(crew);

    await follow('Next page');

    expect(rows()[0]).toBe('crew21@enemyInbox');
  });

  it('are opened by their address', async () => {
    await openNodes(crew, { path: `${accessAddress}?page=3` });

    expect(rows()).toHaveLength(5);
  });

  it('end with the last one there is', async () => {
    await openNodes(crew, { path: `${accessAddress}?page=9` });

    expect(screen.queryByText('Page 3 of 3')).not.toBeNull();
  });
});

describe('Node that opens', () => {
  it('is not closed by a search typed just before', async () => {
    await openNodes([inbox, { ...storage, isOpen: true }]);
    const animations = stubAnimations();
    fireEvent.change(screen.getByLabelText('Search nodes by address'), { target: { value: 'r' } });
    await pass(200);

    click(/^rook@enemy/);
    await leaveAfter(1_000, animations);

    expect(headings()).toEqual(storageHeadings);
  });

  it('is not closed by a list that got shorter', async () => {
    const nodes = lastPage();
    await openNodes(nodes, { path: `${accessAddress}?page=3` });
    const animations = stubAnimations();
    nodes.splice(0, 20);
    const release = holdBack('GET', '/breach/nodes?');
    await pass(6_000);

    click(/^crew41/);
    release();
    await leaveAfter(1_000, animations);

    expect(headings()[1]).toBe('crew41@enemy (Inbox)');
  });
});

describe('Running game', () => {
  it('is not interrupted by a list that got shorter', async () => {
    const nodes = lastPage();
    await openNodes(nodes, { path: `${accessAddress}?page=3` });
    await startChallenge(/^crew44/);
    nodes.splice(0, 20);

    await pass(6_000);

    expect(screen.queryByText('Give up? It counts as a failure.')).toBeNull();
  });
});

describe('Search for nodes', () => {
  it('keeps its field while the list comes back after an empty result', async () => {
    await openNodes([inbox]);
    await searchFor('nobody');
    const field = screen.getByLabelText('Search nodes by address');
    holdBack('GET', '/breach/nodes?');

    await searchFor('');

    expect(field.isConnected).toBe(true);
  });

  it('does not say that there are no nodes while the list comes back', async () => {
    await openNodes([inbox]);
    await searchFor('nobody');
    holdBack('GET', '/breach/nodes?');

    await searchFor('');

    expect(screen.queryByText('No node can be reached right now.')).toBeNull();
  });

  it('finds a part of an address', async () => {
    await openNodes(crew);

    await searchFor('crew4');

    expect(rows()).toHaveLength(6);
  });

  it('starts on the first page', async () => {
    await openNodes(crew, { path: `${accessAddress}?page=2` });

    await searchFor('crew');

    expect(rows()[0]).toBe('crew01@enemyInbox');
  });

  it('asks once for a text typed without a stop', async () => {
    const { requests } = await openNodes(crew);
    const field = screen.getByLabelText('Search nodes by address');
    const readings = () => requests.filter(({ path }) => path === nodesPath).length;
    const before = readings();

    for (const text of ['c', 'cr', 'cre', 'crew']) {
      fireEvent.change(field, { target: { value: text } });
      await pass(100);
    }
    await pass(1_000);

    expect(readings() - before).toBe(1);
  });

  it.each([
    ['en', 'No results found.'],
    ['it', 'Nessun risultato trovato.'],
  ] as const)('says in %s that it found nothing', async (locale, text) => {
    await openNodes([inbox], { locale, path: `${accessAddress}?search=nobody` });

    expect(screen.getByRole('status').textContent).toBe(text);
  });

  it('is kept for the way back from a node', async () => {
    await openNodes(crew);
    await searchFor('crew4');
    await press(/^crew41/);

    await press('Back to nodes');

    expect(rows()).toHaveLength(6);
  });
});

describe('Node without protection', () => {
  it('opens at once', async () => {
    await openNodes([storage]);

    await press(/^rook@enemy/);

    expect(headings()).toEqual(storageHeadings);
  });

  it('is opened only once', async () => {
    const { requests } = await openNodes([storage]);
    await press(/^rook@enemy/);
    await press('Back to nodes');

    await press(/^rook@enemy/);

    expect(requests.filter(({ path }) => path.endsWith('/open'))).toHaveLength(1);
  });

  it('says why it stays closed', async () => {
    await openNodes([storage], {
      prepare: (breaches) =>
        breaches.interrupt('POST /breach/nodes/storage-1/open', {
          status: 403,
          code: 'errors.nodeProtected',
        }),
    });

    await press(/^rook@enemy/);

    expect(screen.getByRole('alert').textContent).toContain('protected');
  });
});

describe('Protected node', () => {
  it('is hacked as a target of its own, with a plug if the hacker has one', async () => {
    const { requests } = await openNodes([lockedStorage], {
      challenges: { requiredHits: 3, plugs: { 'PLUG-1': 'works' } },
    });
    await press(/^rook@enemy/);
    fireEvent.change(screen.getByLabelText('Plug code'), { target: { value: 'PLUG-1' } });

    await press('Start');

    expect(
      requests.find(({ method, path }) => method === 'POST' && path.endsWith('/hacking-challenges'))
        ?.body,
    ).toMatchObject({ target: 'storage', targetId: 'storage-1', plugCode: 'PLUG-1' });
  });

  it('says that the hacker won before it shows what is inside', async () => {
    await openNodes([lockedStorage]);
    await startChallenge(/^rook@enemy/);

    await makeHits(3);
    await pass(1_000);

    expect(screen.queryByRole('heading', { name: 'ACCESS GRANTED' })).not.toBeNull();
  });

  it('is open when it was hacked', async () => {
    await openNodes([lockedStorage]);
    await startChallenge(/^rook@enemy/);
    await makeHits(3);
    await pass(1_000);

    await press('Close');

    expect(headings()).toEqual(storageHeadings);
  });

  it('shows the wait in the list after a failure', async () => {
    await openNodes([inbox, lockedStorage], {
      challenges: { secondsLeft: 5, cooldownSeconds: 120 },
    });
    await startChallenge(/^rook@enemy/);
    await pass(8_000);

    await press('Close');

    expect(rows()[1]).toMatch(/^rook@enemyStorageLockedYou can try again in/);
  });

  it('no longer shows the wait once it is over', async () => {
    await openNodes([{ ...lockedStorage, cooldownSeconds: 5 }]);

    await pass(7_000);

    expect(screen.queryByRole('timer')).toBeNull();
  });

  it('can be gone on with after a reload', async () => {
    await openNodes([lockedStorage], {
      challenges: { requiredHits: 3, running: { target: 'storage', targetId: 'storage-1' } },
    });

    await press('Continue');
    await makeHits(3);
    await pass(1_000);
    await press('Close');

    expect(headings()).toEqual(storageHeadings);
  });
});

describe('Open node', () => {
  const openInbox = { ...inbox, isOpen: true };
  const inboxAddress = `${accessAddress}?node=inbox-1`;

  it.each([
    ['en', 'kira@enemy (Inbox)', 'No messages have arrived yet.'],
    ['it', 'kira@enemy (Casella)', 'Non è ancora arrivato nessun messaggio.'],
  ] as const)('is shown again after a reload in %s', async (locale, title, text) => {
    await openNodes([openInbox], { locale, path: inboxAddress });

    expect([headings()[1], screen.getByRole('status').textContent]).toEqual([title, text]);
  });

  it('switches an inbox to the sent messages', async () => {
    await openNodes([openInbox], { path: inboxAddress });

    await follow('Sent');

    expect(screen.getByRole('link', { name: 'Sent' }).getAttribute('aria-current')).toBe('page');
  });

  it('offers no messages in a Storage', async () => {
    await openNodes([{ ...storage, isOpen: true }], { path: `${accessAddress}?node=storage-1` });

    expect(screen.queryByRole('link', { name: 'Sent' })).toBeNull();
  });

  it('leads back to the nodes, where it is marked', async () => {
    await openNodes([storage]);
    await press(/^rook@enemy/);

    await press('Back to nodes');

    expect([headings(), rows()]).toEqual([listHeadings, ['rook@enemyStorageOpen']]);
  });

  it('leads back also when the node is not open', async () => {
    await openNodes([lockedStorage], { path: `${accessAddress}?node=storage-1` });

    await press('Back to nodes');

    expect(headings()).toEqual(listHeadings);
  });

  it('is not asked for by a hacker who connects again', async () => {
    await openBreached({
      breaches: { nodes: [lockedStorage], level: 0 },
      path: `${accessAddress}?node=storage-1`,
      prepare: (breaches) => breaches.end(),
    });
    click('Type access code');
    fireEvent.change(screen.getByLabelText('Access code'), { target: { value: 'k7qm 3xrp' } });

    await press('Connect');

    expect(headings()).toEqual(listHeadings);
  });
});
