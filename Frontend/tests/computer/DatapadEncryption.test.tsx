import { cleanup, fireEvent, screen, waitFor, within } from '@testing-library/react';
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
import { FakeHackingChallenges } from '../../stories/fakeApi/fakeHackingChallenges';
import type { RecordedRequest } from '../device/deviceTestServer';
import { playMinigame } from '../encryption/playMinigame';
import { openPlayerPage, press, scanWith, type TestLocale } from '../identification/cardPage';
import { camera } from '../scanning/fakeCamera';
import { removeAnimations } from '../signedIn/openSignedIn';

vi.mock('../../src/scanning/qrScanner', () => import('../scanning/fakeCamera'));

/** The code of a plug that wins its challenge at once. */
const winningPlug = 'WIN2-WIN2';

const datapadName = "Captain's log";

const changedText =
  'The levels or their times have changed. Check them, then start the encryption.';

const words = {
  en: {
    section: 'Encrypt a datapad',
    type: 'Type access code',
    field: 'Access code',
    open: 'Open',
    encrypt: 'Encrypt ',
    level: 'New encryption level',
    start: 'Start encryption',
    terminal: 'Fictional terminal display',
    encrypted: 'ENCRYPTED',
    noHigherLevel: "You can't protect this any better.",
    changedMeanwhile: 'This was changed meanwhile. Close this and choose it again.',
  },
  it: {
    section: 'Cifra un datapad',
    type: 'Digita codice di accesso',
    field: 'Codice di accesso',
    open: 'Apri',
    encrypt: 'Cifra ',
    level: 'Nuovo livello di cifratura',
    start: 'Avvia la cifratura',
    terminal: 'Schermata del terminale fittizio',
    encrypted: 'CIFRATO',
    noHigherLevel: 'Non puoi proteggerlo meglio di così.',
    changedMeanwhile: 'Nel frattempo è stato modificato. Chiudi e sceglilo di nuovo.',
  },
} as const;

const vault = datapadFolder({ itemId: 'folder-vault', name: 'Vault', isLocked: true, level: 2 });

interface World {
  readonly datapads: FakeDatapads;
  readonly requests: readonly RecordedRequest[];
}

interface PageOptions {
  readonly datapad?: Partial<FakeDatapad>;
  readonly skills?: readonly ComputerSkill[];
  readonly level?: number;
  readonly locale?: TestLocale;
}

function openPage({
  datapad = {},
  skills = ['cybersecurity'],
  level = 3,
  locale = 'en',
}: PageOptions = {}): World {
  const options = { skills, level, maxKeystrokesPerSecond: 3, encryptionSecondsPerLevel: 2 };
  const datapads = new FakeDatapads(
    [
      sampleDatapad({
        isReadWrite: true,
        items: [datapadFolder(), datapadFile(), vault],
        ...datapad,
      }),
    ],
    undefined,
    options,
  );
  const hackingChallenges = new FakeHackingChallenges({ plugs: { [winningPlug]: 'guarantee' } });
  hackingChallenges.whenOpened((targetId) => datapads.hack(targetId));
  return {
    datapads,
    requests: openPlayerPage({
      locale,
      page: 'computer',
      features: [datapadsFeature, computerFeature],
      server: { datapads, hackingChallenges, encryption: new FakeEncryption(options) },
    }),
  };
}

function section(name: string) {
  return screen.findByRole('region', { name });
}

async function openDatapad(name: string = words.en.section, locale: TestLocale = 'en') {
  const inSection = within(await section(name));
  fireEvent.click(await inSection.findByRole('button', { name: words[locale].type }));
  fireEvent.change(await inSection.findByLabelText(words[locale].field), {
    target: { value: 'LOG123' },
  });
  fireEvent.click(await inSection.findByRole('button', { name: words[locale].open }));
  await inSection.findByRole('heading', { name: datapadName });
}

async function openedPage(options: PageOptions = {}): Promise<World> {
  const world = openPage(options);
  const { locale = 'en' } = options;
  await openDatapad(words[locale].section, locale);
  return world;
}

async function choose(name: string, locale: TestLocale = 'en') {
  await press(`${words[locale].encrypt}${name}`);
}

/** Chooses the item and plays the minigame for its lowest or a given level, until the level is sent. */
async function encrypt(name: string, level = 1, locale: TestLocale = 'en') {
  await choose(name, locale);
  fireEvent.change(await screen.findByLabelText(words[locale].level), {
    target: { value: String(level) },
  });
  await press(words[locale].start);
  await playMinigame(words[locale].terminal);
}

function sentEncryptions(requests: readonly RecordedRequest[]) {
  return requests
    .filter(({ method, path }) => method === 'POST' && path.endsWith('/encryption'))
    .map(({ path, body }) => ({
      itemId: path.split('/').at(-2),
      ...(body as { readonly requestId: string; readonly level: number; readonly version: number }),
    }));
}

function encryptButtons() {
  return screen
    .getAllByRole('button')
    .map((button) => button.getAttribute('aria-label') ?? button.textContent)
    .filter((name) => name.startsWith(words.en.encrypt));
}

/** What a screen reader says after the name of the element. */
function describedBy(element: HTMLElement) {
  return (element.getAttribute('aria-describedby') ?? '')
    .split(' ')
    .map((id) => document.getElementById(id)?.textContent)
    .join(' ');
}

async function offeredLevels() {
  const field = await screen.findByLabelText<HTMLSelectElement>(words.en.level);
  return [...field.options].map(({ value }) => Number(value));
}

describe('Encrypt a datapad (SPEC-67)', () => {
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
    it.each(['en', 'it'] as const)(
      'is there in %s for a character with cybersecurity',
      async (locale) => {
        openPage({ locale });

        expect(await section(words[locale].section)).toBeTruthy();
      },
    );

    it('is not there for a hacker', async () => {
      openPage({ skills: ['hacking'] });
      await section('Hack a datapad');

      expect(screen.queryByRole('region', { name: words.en.section })).toBeNull();
    });

    it('opens a datapad by its scanned card', async () => {
      openPage();
      await scanWith('Scan datapad card', sampleQrCode);

      expect(await screen.findByRole('heading', { name: datapadName })).toBeTruthy();
    });

    it('never asks the server for the text of a file', async () => {
      const { requests } = await openedPage();
      await encrypt('Day one');
      await screen.findByText(words.en.encrypted);

      expect(requests.filter(({ path }) => path.includes('/files/'))).toEqual([]);
    });
  });

  describe('tree', () => {
    it('offers the datapad and each open folder and file', async () => {
      await openedPage();

      expect(encryptButtons()).toEqual([
        'Encrypt Reports',
        'Encrypt Day one',
        `Encrypt ${datapadName}`,
      ]);
    });

    it('says that what is locked must be hacked first', async () => {
      await openedPage();

      expect(screen.getByText('What shows a padlock must be hacked first, by you.')).toBeTruthy();
    });

    it('offers nothing on a protected datapad', async () => {
      await openedPage({ datapad: { isProtected: true } });

      expect(encryptButtons()).toEqual([]);
    });

    it('offers nothing on a read-only datapad', async () => {
      await openedPage({ datapad: { isReadWrite: false } });

      expect(encryptButtons()).toEqual([]);
    });

    it('still lists the files of a read-only datapad', async () => {
      await openedPage({ datapad: { isReadWrite: false } });

      expect(screen.getByText('Day one')).toBeTruthy();
    });
  });

  describe('level', () => {
    it('goes from one to the level of the character', async () => {
      await openedPage();
      await choose('Day one');

      expect(await offeredLevels()).toEqual([1, 2, 3]);
    });

    it('starts above the level that already protects the item', async () => {
      await openedPage({ datapad: { level: 1 } });
      await choose('Day one');

      expect(await offeredLevels()).toEqual([2, 3]);
    });

    it.each(['en', 'it'] as const)('says in %s that no higher one is left', async (locale) => {
      await openedPage({ locale, datapad: { level: 3 } });
      await choose('Day one', locale);

      expect(await screen.findByText(words[locale].noHigherLevel)).toBeTruthy();
    });

    it('cannot be chosen once the datapad no longer works', async () => {
      const { datapads } = await openedPage();
      datapads.change(datapadName, { accessCode: 'NEW123' });
      await choose('Day one');

      expect((await screen.findAllByRole('alert')).length).toBeGreaterThan(0);
    });
  });

  describe('minigame', () => {
    it.each(['en', 'it'] as const)('ends in %s with the item encrypted', async (locale) => {
      await openedPage({ locale });
      await encrypt('Day one', 1, locale);

      expect(await screen.findByText(words[locale].encrypted)).toBeTruthy();
    });

    it.each([
      ['datapad', datapadName, 'datapad-log'],
      ['folder', 'Reports', 'folder-reports'],
      ['file', 'Day one', 'file-log'],
    ] as const)('sends the level of a %s', async (_, name, itemId) => {
      const { requests } = await openedPage();
      await encrypt(name, 2);
      await screen.findByText(words.en.encrypted);

      expect(sentEncryptions(requests)).toMatchObject([{ itemId, level: 2, version: 1 }]);
    });

    it('sends nothing when it is left', async () => {
      const { requests } = await openedPage();
      await choose('Day one');
      await press(words.en.start);
      await press('Close');

      expect(sentEncryptions(requests)).toEqual([]);
    });

    it('sends the same request again after a lost answer', async () => {
      const { datapads, requests } = await openedPage();
      datapads.interrupt('POST /to-encrypt/:id/items/:id/encryption', 'answerLost');
      await encrypt('Day one');
      await press('Try again');
      await screen.findByText(words.en.encrypted);
      const [first, second] = sentEncryptions(requests);

      expect(second).toEqual(first);
    });

    describe.each([
      'errors.encryptionTooEarly',
      'errors.encryptionContentGrew',
      'errors.concurrentChange',
    ])('refused with %s', (code) => {
      async function refusedOnce() {
        const world = await openedPage();
        world.datapads.interrupt('POST /to-encrypt/:id/items/:id/encryption', {
          status: 409,
          code,
        });
        await encrypt('Day one');
        await screen.findByRole('button', { name: 'Try again' });
        return world;
      }

      it('sends the same request again', async () => {
        const { requests } = await refusedOnce();
        await press('Try again');
        await screen.findByText(words.en.encrypted);
        const [first, second] = sentEncryptions(requests);

        expect(second).toEqual(first);
      });

      it('needs no new minigame after the panel was closed', async () => {
        await refusedOnce();
        await press('Close');
        await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull());
        await choose('Day one');
        await press(words.en.start);

        expect(await screen.findByText(words.en.encrypted)).toBeTruthy();
      });
    });

    it.each(['en', 'it'] as const)('says in %s when the item changed meanwhile', async (locale) => {
      const { datapads } = await openedPage({ locale });
      await choose('Day one', locale);
      await press(words[locale].start);
      await screen.findByRole('group', { name: words[locale].terminal });
      datapads.change(datapadName, { items: [datapadFile({ version: 2 })] });
      await playMinigame(words[locale].terminal);

      expect(await screen.findByText(words[locale].changedMeanwhile)).toBeTruthy();
    });

    it('starts no game for an item that changed after it was chosen', async () => {
      const { datapads } = await openedPage();
      await choose('Day one');
      await screen.findByLabelText(words.en.level);
      datapads.change(datapadName, { items: [datapadFile({ version: 2 })] });
      await press(words.en.start);

      expect(await screen.findByText(words.en.changedMeanwhile)).toBeTruthy();
    });

    it('goes on from the same key after the panel was closed', async () => {
      await openedPage();
      await choose('Day one');
      await press(words.en.start);
      fireEvent.keyDown(await screen.findByRole('group', { name: words.en.terminal }), {
        key: 'a',
      });
      await press('Close');
      await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull());
      await choose('Day one');
      await press(words.en.start);

      expect((await screen.findByRole<HTMLProgressElement>('progressbar')).value).toBe(1);
    });

    it('tells the server how much was played when it goes on', async () => {
      const { requests } = await openedPage();
      await choose('Day one');
      await press(words.en.start);
      const terminal = await screen.findByRole('group', { name: words.en.terminal });
      ['a', 'b', 'c'].forEach((key) => fireEvent.keyDown(terminal, { key }));
      await press('Close');
      await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull());
      await choose('Day one');
      await press(words.en.start);
      await screen.findByRole('progressbar');

      expect(
        requests
          .filter(({ path }) => path.endsWith('/encryption-start'))
          .map(({ body }) => (body as { readonly playedSeconds: number }).playedSeconds),
      ).toEqual([0, 1]);
    });

    it.each([
      [
        'en',
        'This now needs a longer encryption than when you started. Close this and encrypt it again.',
      ],
      [
        'it',
        'Ora serve una cifratura più lunga di quando hai iniziato. Chiudi e cifralo di nuovo.',
      ],
    ] as const)('says in %s that it now takes longer', async (locale, text) => {
      const { datapads } = await openedPage({ locale });
      datapads.interrupt('POST /to-encrypt/:id/items/:id/encryption', {
        status: 409,
        code: 'errors.encryptionContentGrew',
      });
      await encrypt('Reports', 1, locale);

      expect(await screen.findByText(text)).toBeTruthy();
    });

    describe('whose times changed since they were shown', () => {
      async function startLate(locale: TestLocale = 'en') {
        const { datapads } = await openedPage({ locale });
        await choose('Day one', locale);
        fireEvent.change(await screen.findByLabelText(words[locale].level), {
          target: { value: '2' },
        });
        datapads.changeEncryption({ encryptionSecondsPerLevel: 5 });
        await press(words[locale].start);
      }

      it.each([
        ['en', changedText],
        ['it', 'I livelli o i loro tempi sono cambiati. Controllali, poi avvia la cifratura.'],
      ] as const)('says so in %s', async (locale, text) => {
        await startLate(locale);

        expect(await screen.findByText(text)).toBeTruthy();
      });

      it('shows the new times before it begins', async () => {
        await startLate();
        await screen.findByText(changedText);
        const field = screen.getByLabelText<HTMLSelectElement>(words.en.level);

        expect([...field.options].map(({ textContent }) => textContent)).toEqual([
          'Level 1, at least 5 s',
          'Level 2, at least 10 s',
          'Level 3, at least 15 s',
        ]);
      });

      it('keeps the chosen level', async () => {
        await startLate();
        await screen.findByText(changedText);

        expect(screen.getByLabelText<HTMLSelectElement>(words.en.level).value).toBe('2');
      });

      it('begins once it is started again', async () => {
        await startLate();
        await screen.findByText(changedText);
        await press(words.en.start);

        expect(await screen.findByRole('group', { name: words.en.terminal })).toBeTruthy();
      });
    });

    describe('at a level that is no longer offered', () => {
      async function startAtLevelOne(protectedAt: number) {
        const { datapads } = await openedPage();
        await choose('Day one');
        fireEvent.change(await screen.findByLabelText(words.en.level), { target: { value: '1' } });
        datapads.change(datapadName, { level: protectedAt });
        await press(words.en.start);
      }

      it('says that the levels changed', async () => {
        await startAtLevelOne(1);

        expect(await screen.findByText(changedText)).toBeTruthy();
      });

      it('offers the levels that are left', async () => {
        await startAtLevelOne(1);
        await screen.findByText(changedText);

        expect(await offeredLevels()).toEqual([2, 3]);
      });

      it('begins at one that is left', async () => {
        await startAtLevelOne(1);
        await screen.findByText(changedText);
        await press(words.en.start);

        expect(await screen.findByRole('group', { name: words.en.terminal })).toBeTruthy();
      });

      it('says when none is left', async () => {
        await startAtLevelOne(3);

        expect(await screen.findByText(words.en.noHigherLevel)).toBeTruthy();
      });

      it('asks to check no levels when none is left', async () => {
        await startAtLevelOne(3);
        await screen.findByText(words.en.noHigherLevel);

        expect(screen.queryByText(changedText)).toBeNull();
      });
    });

    it('offers only higher levels the next time', async () => {
      await openedPage();
      await encrypt('Day one', 2);
      await screen.findByText(words.en.encrypted);
      await press('Close');
      await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull());
      await choose('Day one');

      expect(await offeredLevels()).toEqual([3]);
    });
  });

  it('leaves the level on the lock to hack while both sections show the same datapad', async () => {
    openPage({ skills: ['cybersecurity', 'hacking'] });
    await openDatapad();
    await openDatapad('Hack a datapad');

    expect(describedBy(screen.getByRole('button', { name: 'Hack Vault' }))).toContain(
      'Encrypted, level 2',
    );
  });

  it('offers what the character has just hacked in the other section', async () => {
    openPage({ skills: ['cybersecurity', 'hacking'] });
    await openDatapad();
    await openDatapad('Hack a datapad');
    await press('Hack Vault');
    fireEvent.change(await screen.findByLabelText('Plug code'), { target: { value: winningPlug } });
    await press('Start');
    await press('Close');

    expect(await screen.findByRole('button', { name: 'Encrypt Vault' })).toBeTruthy();
  });
});
