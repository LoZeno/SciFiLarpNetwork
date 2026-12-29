import { cleanup, fireEvent, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
  datapadFile,
  datapadFolder,
  datapadsFeature,
  FakeDatapads,
  sampleDatapad,
  sampleQrCode,
  type FakeDatapad,
} from '../../stories/fakeApi/fakeDatapads';
import {
  computerFeature,
  FakeEncryption,
  type ComputerSkill,
} from '../../stories/fakeApi/fakeEncryption';
import {
  FakeHackingChallenges,
  type FakeHackingChallengesOptions,
} from '../../stories/fakeApi/fakeHackingChallenges';
import { FakeStorage, storageFeature } from '../../stories/fakeApi/fakeStorage';
import type { RecordedRequest } from '../device/deviceTestServer';
import { openPlayerPage, press, scanWith, type TestLocale } from '../identification/cardPage';
import { camera } from '../scanning/fakeCamera';
import { removeAnimations } from '../signedIn/openSignedIn';

vi.mock('../../src/scanning/qrScanner', () => import('../scanning/fakeCamera'));

/** The code of a plug that wins its challenge at once. */
const winningPlug = 'WIN2-WIN2';

const words = {
  en: {
    section: 'Hack a datapad',
    type: 'Type access code',
    field: 'Access code',
    open: 'Open',
    hack: 'Hack ',
    plug: 'Plug code',
    start: 'Start',
    close: 'Close',
    read: 'Read in Datapads',
    readFile: 'Read Sealed orders in Datapads',
  },
  it: {
    section: 'Hackera un datapad',
    type: 'Digita codice di accesso',
    field: 'Codice di accesso',
    open: 'Apri',
    hack: 'Hackera ',
    plug: 'Codice della spina',
    start: 'Avvia',
    close: 'Chiudi',
    read: 'Leggi in Datapad',
    readFile: 'Leggi Sealed orders in Datapad',
  },
} as const;

const vault = datapadFolder({ itemId: 'folder-vault', name: 'Vault', isLocked: true });
const orders = datapadFile({
  itemId: 'file-orders',
  name: 'Sealed orders',
  body: 'Leave at dawn.',
  isLocked: true,
});
const secret = datapadFile({
  itemId: 'file-secret',
  name: 'Deep secret',
  parentFolderId: 'folder-vault',
});

interface World {
  readonly datapads: FakeDatapads;
  readonly storage: FakeStorage;
  readonly requests: readonly RecordedRequest[];
}

function openPage({
  datapad = {},
  challenges = {},
  skills = ['hacking'],
  locale = 'en',
}: {
  readonly datapad?: Partial<FakeDatapad>;
  readonly challenges?: FakeHackingChallengesOptions;
  readonly skills?: readonly ComputerSkill[];
  readonly locale?: TestLocale;
} = {}): World {
  const storage = new FakeStorage();
  const datapads = new FakeDatapads(
    [sampleDatapad({ items: [vault, orders, secret], ...datapad })],
    storage,
  );
  const hackingChallenges = new FakeHackingChallenges({
    plugs: { [winningPlug]: 'guarantee' },
    ...challenges,
  });
  hackingChallenges.whenOpened((targetId) => datapads.hack(targetId));
  return {
    datapads,
    storage,
    requests: openPlayerPage({
      locale,
      page: 'computer',
      features: [storageFeature, datapadsFeature, computerFeature],
      server: { datapads, storage, hackingChallenges, encryption: new FakeEncryption({ skills }) },
    }),
  };
}

async function openDatapad(locale: TestLocale = 'en', code = 'LOG123') {
  await press(words[locale].type);
  fireEvent.change(await screen.findByLabelText(words[locale].field), { target: { value: code } });
  await press(words[locale].open);
}

async function openedPage(options: Parameters<typeof openPage>[0] = {}): Promise<World> {
  const world = openPage(options);
  await openDatapad(options.locale);
  await screen.findByRole('heading', { name: "Captain's log" });
  return world;
}

/** Hacks with the plug that wins at once, and closes the panel of the challenge. */
async function hack(name: string, locale: TestLocale = 'en') {
  await press(`${words[locale].hack}${name}`);
  fireEvent.change(await screen.findByLabelText(words[locale].plug), {
    target: { value: winningPlug },
  });
  await press(words[locale].start);
  await screen.findByRole('button', { name: words[locale].close });
  await press(words[locale].close);
  await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull());
}

function buttons() {
  return screen.getAllByRole('button').map((button) => button.getAttribute('aria-label'));
}

function startedChallenge(requests: readonly RecordedRequest[]) {
  const start = requests.find(
    ({ method, path }) => method === 'POST' && path.endsWith('/hacking-challenges'),
  );
  const body = start?.body as { target: string; targetId: string } | undefined;
  return [body?.target, body?.targetId];
}

describe('Hack a datapad (SPEC-37)', () => {
  beforeEach(() => {
    window.localStorage.clear();
    camera.reads = null;
  });

  afterEach(() => {
    cleanup();
    removeAnimations();
    vi.unstubAllGlobals();
  });

  describe('section', () => {
    it.each(['en', 'it'] as const)('is there in %s for a hacker', async (locale) => {
      openPage({ locale });

      expect(await screen.findByRole('heading', { name: words[locale].section })).toBeTruthy();
    });

    it.each([
      ['a hacker', ['hacking'], ['Hack a datapad']],
      ['a helper with encryption', ['cybersecurity'], ['Encryption requests', 'Encrypt a datapad']],
      [
        'a character with both skills',
        ['cybersecurity', 'hacking'],
        ['Encryption requests', 'Encrypt a datapad', 'Hack a datapad'],
      ],
    ] as const)('stands beside the others for %s', async (_, skills, sections) => {
      openPage({ skills });
      await screen.findByRole('heading', { name: sections[0] });

      expect(
        screen.getAllByRole('heading', { level: 3 }).map(({ textContent }) => textContent),
      ).toEqual(sections);
    });

    it('opens a datapad by its scanned card', async () => {
      openPage();
      await scanWith('Scan datapad card', sampleQrCode);

      expect(await screen.findByRole('heading', { name: "Captain's log" })).toBeTruthy();
    });

    it.each([
      ['en', 'This code is not recognized.'],
      ['it', 'Questo codice non è riconosciuto.'],
    ] as const)('says in %s that a code is unknown', async (locale, text) => {
      openPage({ locale });
      await openDatapad(locale, 'NOTHERE');

      expect(await screen.findByText(text)).toBeTruthy();
    });

    it('moves the focus to the datapad it opened', async () => {
      await openedPage();

      await waitFor(() => expect(document.activeElement?.textContent).toBe("Captain's log"));
    });

    it('opens another datapad', async () => {
      await openedPage();
      await press('Open another datapad');

      expect(await screen.findByRole('button', { name: 'Scan datapad card' })).toBeTruthy();
    });

    it('says that the datapad no longer works when its code changed', async () => {
      const { datapads } = await openedPage();
      datapads.change("Captain's log", { accessCode: 'NEW123' });
      await hack('Vault');

      expect(await screen.findByRole('alert')).toBeTruthy();
    });

    it('can read the datapad again after a failure', async () => {
      const { datapads } = await openedPage();
      datapads.interrupt('GET /computer/openings/:id', {
        status: 500,
        code: 'errors.requestFailed',
      });
      await hack('Vault');
      await press('Retry');

      expect(await screen.findByRole('button', { name: 'Vault' })).toBeTruthy();
    });
  });

  describe('padlocks', () => {
    it.each([
      ['en', 'Read-only'],
      ['it', 'Sola lettura'],
    ] as const)('marks a read-only datapad in %s (SPEC-66)', async (locale, mark) => {
      await openedPage({ locale });

      expect(screen.getByText(mark)).toBeTruthy();
    });

    it('has no mark on a read-write datapad', async () => {
      await openedPage({ datapad: { isReadWrite: true } });

      expect(screen.queryByText('Read-only')).toBeNull();
    });

    it('shows a protected datapad with a padlock and no tree', async () => {
      await openedPage({ datapad: { isProtected: true } });

      expect([
        screen.queryByRole('button', { name: "Hack Captain's log" }) !== null,
        screen.queryByRole('list', { name: "Captain's log" }),
      ]).toEqual([true, null]);
    });

    it.each(['en', 'it'] as const)('puts in %s a padlock on each locked item', async (locale) => {
      await openedPage({ locale });

      expect(buttons().filter((name) => name?.startsWith(words[locale].hack))).toEqual([
        `${words[locale].hack}Vault`,
        `${words[locale].hack}Sealed orders`,
      ]);
    });

    it('shows no level unless the server tells it', async () => {
      await openedPage();

      expect(screen.queryByText(/level/i)).toBeNull();
    });

    it('shows the level of a lock when the server tells it', async () => {
      await openedPage({ datapad: { items: [{ ...vault, level: 5 }] } });

      expect(screen.queryByText('Encrypted, level 5')).not.toBeNull();
    });
  });

  describe('challenge', () => {
    it.each([
      ['datapad', "Captain's log", 'datapad-log', true],
      ['datapadFolder', 'Vault', 'folder-vault', false],
      ['datapadFile', 'Sealed orders', 'file-orders', false],
    ] as const)('is played against a %s', async (kind, name, id, isProtected) => {
      const { requests } = await openedPage({ datapad: { isProtected } });
      await hack(name);

      expect(startedChallenge(requests)).toEqual([kind, id]);
    });

    it('shows the tree of a datapad it opened', async () => {
      await openedPage({ datapad: { isProtected: true } });
      await hack("Captain's log");

      expect(await screen.findByRole('list', { name: "Captain's log" })).toBeTruthy();
    });

    it('unfolds the folder it opened', async () => {
      await openedPage();
      await hack('Vault');

      expect(
        await screen.findByRole('button', { name: 'Read Deep secret in Datapads' }),
      ).toBeTruthy();
    });

    it('leaves the padlock after a game that was given up', async () => {
      await openedPage();
      await press('Hack Vault');
      await press('Start');
      await press('Give up');
      await screen.findByText('Give up? It counts as a failure.');
      await press('Give up');
      await press('Close');

      expect(await screen.findByRole('button', { name: 'Hack Vault' })).toBeTruthy();
    });

    it.each([
      ['by its name once its datapad is open', true, 'A challenge is still running: Vault.'],
      ['by its kind before', false, 'A challenge is still running: Datapad folder.'],
    ] as const)('that still runs is offered %s', async (_, isOpen, text) => {
      openPage({ challenges: { running: { target: 'datapadFolder', targetId: 'folder-vault' } } });
      if (isOpen) {
        await openDatapad();
      }

      expect(await screen.findByText(text)).toBeTruthy();
    });

    it('that runs against something else is not offered', async () => {
      await openedPage({ challenges: { running: { target: 'inbox', targetId: 'inbox-1' } } });

      expect(screen.queryByText(/still running/)).toBeNull();
    });
  });

  describe('Read in Datapads', () => {
    it.each(['en', 'it'] as const)('opens in %s the hacked file there', async (locale) => {
      await openedPage({ locale });
      await hack('Sealed orders', locale);
      await press(words[locale].readFile);

      expect(await screen.findByText('Leave at dawn.')).toBeTruthy();
    });

    it('opens the datapad there with the same folders unfolded', async () => {
      await openedPage();
      await hack('Vault');
      await press('Read in Datapads');

      expect(await screen.findByRole('button', { name: 'Deep secret' })).toBeTruthy();
    });

    it('opens the file only once', async () => {
      await openedPage();
      await hack('Sealed orders');
      await press(words.en.readFile);
      await screen.findByText('Leave at dawn.');
      await press('Close');
      await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull());

      expect(screen.queryByText('Leave at dawn.')).toBeNull();
    });

    it('leaves the datapad open on the Computer', async () => {
      await openedPage();
      await press('Read in Datapads');
      await screen.findByRole('heading', { name: "Captain's log", level: 2 });
      await press('Navigation');
      fireEvent.click(await screen.findByRole('link', { name: 'Computer' }));

      expect(await screen.findByRole('button', { name: 'Hack Vault' })).toBeTruthy();
    });

    it('never asks the server for the text of a file on the Computer', async () => {
      const { requests } = await openedPage();
      await hack('Sealed orders');

      expect(requests.filter(({ path }) => path.includes('/files/'))).toEqual([]);
    });
  });

  describe('hacked file', () => {
    async function openHackedFile(): Promise<World> {
      const world = await openedPage();
      await hack('Sealed orders');
      await press(words.en.readFile);
      await screen.findByText('Leave at dawn.');
      return world;
    }

    it('warns that a copy is less protected', async () => {
      await openHackedFile();
      await press('Save to Storage');

      expect(await screen.findByRole('button', { name: 'Save anyway' })).toBeTruthy();
    });

    it('is copied once the player agrees', async () => {
      await openHackedFile();
      await press('Save to Storage');
      await press('Save anyway');

      expect(await screen.findByText('A copy was saved at the top of your Storage.')).toBeTruthy();
    });

    it('is not copied when the player says no', async () => {
      const { requests } = await openHackedFile();
      await press('Save to Storage');
      await press('Cancel');

      expect(requests.filter(({ path }) => path.endsWith('/saved-copies'))).toEqual([]);
    });

    it('is marked as decoded when it is read, once', async () => {
      const { requests } = await openHackedFile();
      await press('Close');
      await press('Sealed orders');
      await screen.findByText('Leave at dawn.');

      expect(requests.filter(({ path }) => path.endsWith('/decoding'))).toHaveLength(1);
    });
  });
});
