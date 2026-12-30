import { cleanup, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { FakeBreachNode } from '../../stories/fakeApi/fakeBreaches';
import type { FakeBreachFile, FakeBreachTree } from '../../stories/fakeApi/fakeBreachFiles';
import { click, makeHits, pass } from '../hacking/openHackingChallenge';
import { chooseDatapad, headings, openBreached } from './openHackingAccess';

const accessAddress = '/networks/enemy/hacking-access';
const treeAddress = `${accessAddress}?node=storage-1`;
const memoAddress = `${treeAddress}&file=memo`;
const copiesPath = '/api/v1/device/breach/copies';
const captainsLog = { 'PAD-7': "Captain's log", 'PAD-8': 'Field notes' };

const memo: FakeBreachFile = { fileId: 'memo', title: 'Memo', body: 'Hold the **dock**.' };
const lockedFile: FakeBreachFile = { ...memo, level: 4 };
const tree: FakeBreachTree = {
  folders: [
    { folderId: 'notes', name: 'Notes', level: 2 },
    { folderId: 'vault', name: 'Vault', level: 5 },
    { folderId: 'spare', name: 'Spare' },
  ],
  files: [
    memo,
    { fileId: 'codes', title: 'Codes', body: 'Seven.', level: 4 },
    { fileId: 'hidden', title: 'Hidden', body: 'Gold.', parentFolderId: 'vault' },
  ],
};

type Setting = NonNullable<Parameters<typeof openBreached>[0]>;

function openStorage(
  files: FakeBreachTree,
  { breaches, path = treeAddress, ...setting }: Setting = {},
) {
  const storage: FakeBreachNode = {
    nodeId: 'storage-1',
    kind: 'storage',
    label: 'rook@enemy',
    level: 3,
    isOpen: true,
    ...files,
  };
  return openBreached({
    ...setting,
    path,
    breaches: { datapads: captainsLog, ...breaches, nodes: [storage] },
  });
}

/** Opens the memo with a datapad chosen for the copies. */
function openMemo({ breaches, ...setting }: Setting = {}) {
  return openStorage(
    { files: [memo] },
    { path: memoAddress, breaches: { datapadName: captainsLog['PAD-7'], ...breaches }, ...setting },
  );
}

function copyRequestIds(requests: Awaited<ReturnType<typeof openBreached>>['requests']) {
  return requests
    .filter(({ path }) => path === copiesPath)
    .map(({ body }) => (body as { readonly requestId: string }).requestId);
}

async function press(name: string | RegExp) {
  click(name);
  await pass(1_000);
}

async function hack(name: string) {
  await press(`Hack ${name}`);
  click('Start');
  await pass(100);
  await makeHits(3);
  await pass(1_000);
}

function rows() {
  return screen.queryAllByRole('listitem').map(({ textContent }) => textContent);
}

function copyButton() {
  return screen.getByRole<HTMLButtonElement>('button', { name: 'Copy to datapad' });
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

describe('Tree of an open Storage', () => {
  it.each([
    ['en', 'Locked', 'Empty'],
    ['it', 'Bloccato', 'Vuota'],
  ] as const)('marks in %s what is locked and what is empty', async (locale, locked, empty) => {
    await openStorage(tree, { locale });

    expect(rows().map((row) => row?.match(new RegExp(`${locked}|${empty}`))?.[0] ?? '')).toEqual([
      empty,
      empty,
      locked,
      locked,
      '',
    ]);
  });

  it('shows the level of a lock when the game shows levels to hackers', async () => {
    await openStorage({ files: [lockedFile] }, { breaches: { showsLevels: true } });

    expect(screen.queryByText('Encrypted, level 4')).not.toBeNull();
  });

  it('starts a challenge on a locked folder', async () => {
    const { requests } = await openStorage(tree);

    await press('Hack Vault');
    await press('Start');

    expect(
      requests.find(({ method, path }) => method === 'POST' && path.endsWith('/hacking-challenges'))
        ?.body,
    ).toMatchObject({ target: 'personalFolder', targetId: 'vault' });
  });

  it('shows what a hacked folder holds', async () => {
    await openStorage(tree);
    await hack('Vault');

    await press('Close');

    expect(screen.queryByText('Hidden')).not.toBeNull();
  });

  it('keeps its open folders while a file is read', async () => {
    await openStorage({
      folders: [{ folderId: 'notes', name: 'Notes' }],
      files: [{ ...memo, parentFolderId: 'notes' }],
    });
    await press('Notes');
    await press('Memo');

    await press('Back to files');

    expect(screen.queryByRole('button', { name: 'Memo' })).not.toBeNull();
  });

  it('can go on with a challenge after a reload', async () => {
    await openStorage(tree, {
      challenges: { requiredHits: 3, running: { target: 'personalFolder', targetId: 'vault' } },
    });
    await press('Continue');
    await makeHits(3);
    await pass(1_000);

    await press('Close');

    expect(screen.queryByText('Hidden')).not.toBeNull();
  });

  it('leads back to the nodes', async () => {
    await openStorage(tree);

    await press('Back to nodes');

    expect(headings()).toContain('Nodes');
  });

  it('says that the Storage has closed when its level was raised', async () => {
    await openStorage(tree, {
      prepare: (breaches) =>
        breaches.interrupt('GET /breach/nodes/storage-1/files', {
          status: 403,
          code: 'errors.nodeNotOpen',
        }),
    });

    expect(screen.getByRole('alert').textContent).toContain('Open this node first.');
  });
});

describe('File of an open Storage', () => {
  it('shows its text', async () => {
    await openStorage(tree);

    await press('Memo');

    expect(screen.getByRole('region', { name: 'Text' }).textContent).toBe('Hold the dock.');
  });

  it('is shown again after a reload', async () => {
    await openMemo();

    expect(headings()[1]).toBe('Memo');
  });

  it('is shown once its challenge was won and closed', async () => {
    await openStorage({ files: [lockedFile] });
    await hack('Memo');

    await press('Close');

    expect(headings()[1]).toBe('Memo');
  });

  it('is not read while the panel of its challenge is still in front', async () => {
    const { requests } = await openStorage({ files: [lockedFile] });

    await hack('Memo');

    expect(requests.some(({ path }) => path.endsWith('/files/memo/open'))).toBe(false);
  });

  it('is marked as decoded when it was hacked', async () => {
    const { requests } = await openMemo();

    expect(requests.some(({ path }) => path.endsWith('/files/memo/decoding'))).toBe(true);
  });

  it.each([
    ['en', 'gone', [], 'This file is no longer there.'],
    ['it', 'gone', [], "Questo file non c'è più."],
    ['en', 'locked', [lockedFile], 'This file is locked. Hack it to open it.'],
    ['it', 'locked', [lockedFile], 'Questo file è bloccato. Per aprirlo devi hackerarlo.'],
  ] as const)('says in %s that it is %s', async (locale, _state, files, text) => {
    await openStorage({ files }, { locale, path: memoAddress });

    expect(screen.getByRole('alert').textContent).toContain(text);
  });
});

describe('Copy to datapad', () => {
  it('waits for a datapad', async () => {
    await openStorage({ files: [memo] }, { path: memoAddress });

    expect(copyButton().disabled).toBe(true);
  });

  it('is offered once a datapad is chosen', async () => {
    await openStorage({ files: [memo] }, { path: memoAddress });

    await chooseDatapad('PAD-7');

    expect(copyButton().disabled).toBe(false);
  });

  it.each([
    ['en', 'Copy to datapad', "Copied to Captain's log."],
    ['it', 'Copia su datapad', "Copiato su Captain's log."],
  ] as const)('says in %s where the copy went', async (locale, button, text) => {
    await openMemo({ locale });

    await press(button);

    expect(screen.queryByText(text)).not.toBeNull();
  });

  it.each([
    ['errors.datapadReadOnly', 'read-only'],
    ['errors.datapadEncrypted', 'encrypted'],
    ['errors.datapadFull', 'full'],
  ] as const)('says why the datapad refused: %s', async (code, text) => {
    await openMemo({
      prepare: (breaches) => breaches.interrupt('POST /breach/copies', { status: 409, code }),
    });

    await press('Copy to datapad');

    expect(screen.getByRole('alert').textContent).toContain(text);
  });

  it('works with another datapad after a refusal', async () => {
    await openMemo({
      prepare: (breaches) =>
        breaches.interrupt('POST /breach/copies', { status: 409, code: 'errors.datapadFull' }),
    });
    await press('Copy to datapad');
    await chooseDatapad('PAD-8');

    await press('Copy to datapad');

    expect(screen.queryByText('Copied to Field notes.')).not.toBeNull();
  });

  it('keeps its request id after a lost answer', async () => {
    const { requests } = await openMemo({
      prepare: (breaches) => breaches.interrupt('POST /breach/copies', 'answerLost'),
    });
    await press('Copy to datapad');

    await press('Copy to datapad');

    const ids = copyRequestIds(requests);
    expect([ids.length, new Set(ids).size]).toEqual([2, 1]);
  });

  it('keeps its request id after a lost answer and a copy to another datapad', async () => {
    const { requests } = await openMemo({
      prepare: (breaches) => breaches.interrupt('POST /breach/copies', 'answerLost'),
    });
    await press('Copy to datapad');
    await chooseDatapad('PAD-8');
    await press('Copy to datapad');
    await chooseDatapad('PAD-7');

    await press('Copy to datapad');

    const [first, other, last] = copyRequestIds(requests);
    expect([last === first, other === first]).toEqual([true, false]);
  });

  it('is a new copy for another datapad, also after a lost answer', async () => {
    await openMemo({
      prepare: (breaches) => breaches.interrupt('POST /breach/copies', 'answerLost'),
    });
    await press('Copy to datapad');
    await chooseDatapad('PAD-8');

    await press('Copy to datapad');

    expect(screen.queryByText('Copied to Field notes.')).not.toBeNull();
  });

  it('reads the Storage again when the file has gone', async () => {
    const files = [memo];
    await openStorage(
      { files },
      { path: memoAddress, breaches: { datapadName: captainsLog['PAD-7'] } },
    );
    files.pop();

    await press('Copy to datapad');

    expect(screen.getByRole('alert').textContent).toContain('This file is no longer there.');
  });

  it('closes the page when the connection was closed', async () => {
    const { breaches } = await openMemo();
    breaches.end();

    await press('Copy to datapad');

    expect(screen.queryByText('The connection was closed.')).not.toBeNull();
  });
});
