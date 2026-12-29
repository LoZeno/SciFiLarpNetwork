import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AppRouter } from '../../src/app/AppRouter';
import { LocaleProvider } from '../../src/i18n/LocaleProvider';
import {
  datapadFile,
  datapadFolder,
  datapadsFeature,
  datapadsPath,
  FakeDatapads,
  itemQrCode,
  sampleDatapad,
  sampleQrCode,
  type FakeDatapad,
} from '../../stories/fakeApi/fakeDatapads';
import { FakeStorage, storageFeature } from '../../stories/fakeApi/fakeStorage';
import { DataMemoryRouter } from '../../stories/support/DataMemoryRouter';
import { stubDeviceServer, type RecordedRequest } from '../device/deviceTestServer';
import { camera } from '../scanning/fakeCamera';
import { QuietLiveUpdates } from '../signedIn/QuietLiveUpdates';

vi.mock('../../src/scanning/qrScanner', () => import('../scanning/fakeCamera'));

const saveRoute = 'POST /openings/:id/files/:id/saved-copies';
const deleteFileRoute = 'DELETE /openings/:id/files/:id';
const deleteFolderRoute = 'DELETE /openings/:id/folders/:id';
const unknownQrCode = '11112222333344445555666677778888';

interface World {
  readonly datapads: FakeDatapads;
  readonly storage: FakeStorage;
  readonly requests: readonly RecordedRequest[];
}

function openPage(datapad: Partial<FakeDatapad> = {}, locale = 'en'): World {
  window.localStorage.setItem('scifi-larp-network.locale', locale);
  const storage = new FakeStorage();
  const datapads = new FakeDatapads([sampleDatapad(datapad)], storage);
  const requests = stubDeviceServer({
    registered: true,
    deviceNetworks: [{ networkId: 'n-public', code: 'public', name: 'Public Net', theme: 'blue' }],
    session: {
      title: null,
      name: 'Kira',
      networkCode: 'public',
      features: [storageFeature, datapadsFeature],
    },
    datapads,
    storage,
  });
  render(
    <LocaleProvider>
      <QuietLiveUpdates>
        <DataMemoryRouter initialEntries={['/networks/public/datapads']}>
          <AppRouter />
        </DataMemoryRouter>
      </QuietLiveUpdates>
    </LocaleProvider>,
  );
  return { datapads, storage, requests };
}

async function press(name: string | RegExp) {
  const button = await screen.findByRole('button', { name });
  await waitFor(() => expect(button).toHaveProperty('disabled', false));
  fireEvent.click(button);
}

const words = {
  en: {
    scan: 'Scan datapad card',
    type: 'Type access code',
    field: 'Access code',
    open: 'Open',
  },
  it: {
    scan: 'Scansiona cartellino del datapad',
    type: 'Digita codice di accesso',
    field: 'Codice di accesso',
    open: 'Apri',
  },
} as const;

async function scan(code: string, locale: 'en' | 'it' = 'en') {
  camera.reads = code;
  await press(words[locale].scan);
}

async function submitCode(code: string, locale: 'en' | 'it' = 'en') {
  fireEvent.change(await screen.findByLabelText(words[locale].field), { target: { value: code } });
  await press(words[locale].open);
}

async function typeCode(code = 'LOG123', locale: 'en' | 'it' = 'en') {
  await press(words[locale].type);
  await submitCode(code, locale);
}

async function openedPage(datapad: Partial<FakeDatapad> = {}): Promise<World> {
  const world = openPage(datapad);
  await typeCode();
  await screen.findByRole('heading', { name: "Captain's log" });
  return world;
}

async function goTo(name: string) {
  await press('Navigation');
  fireEvent.click(await screen.findByRole('link', { name }));
}

/** Answers the question that deletes the open file or the folder. */
async function confirmDelete(name = 'Delete') {
  const question = (await screen.findByText(/You can't bring it back|Non potrai recuperarlo/))
    .parentElement!;
  fireEvent.click(within(question).getByRole('button', { name }));
}

async function deleteOpenFile() {
  await press('Day one');
  await press('Delete');
  await confirmDelete();
}

async function deleteFolder() {
  await press('Delete Reports');
  await confirmDelete();
}

/** The names in the tree, in the order shown, also while a file is open in front of it. */
async function rows() {
  const tree = await screen.findByRole('list', { name: "Captain's log", hidden: true });
  return [...tree.querySelectorAll('.tree-item-name')].map((name) =>
    name.textContent?.replace(/^[▸▾] /, ''),
  );
}

describe('Datapads page (WEBFORM-17, WEBFORM-18)', () => {
  beforeEach(() => {
    window.localStorage.clear();
    camera.reads = null;
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  describe('QR code', () => {
    it('opens the datapad when its card is scanned', async () => {
      openPage();
      await scan(sampleQrCode);

      expect(await rows()).toEqual(['Reports', 'Day one']);
    });

    it('offers scanning first, then typing the code', async () => {
      openPage();
      await screen.findByRole('button', { name: words.en.scan });
      const names = screen.getAllByRole('button').map(({ textContent }) => textContent);

      expect(names.filter((name) => name === words.en.scan || name === words.en.type)).toEqual([
        words.en.scan,
        words.en.type,
      ]);
    });

    it('opens the datapad when a scanner types it into the access code field', async () => {
      openPage();
      await typeCode(sampleQrCode);

      expect(await rows()).toEqual(['Reports', 'Day one']);
    });

    it('fits in the access code field', async () => {
      openPage();
      await press(words.en.type);

      expect(await screen.findByLabelText(words.en.field)).toHaveProperty(
        'maxLength',
        sampleQrCode.length,
      );
    });

    it.each([
      ['en', 'item', itemQrCode, 'This is not a datapad.'],
      ['it', 'item', itemQrCode, 'Questo non è un datapad.'],
      ['en', 'unknown', unknownQrCode, 'This code is not recognized.'],
      ['it', 'unknown', unknownQrCode, 'Questo codice non è riconosciuto.'],
    ] as const)('says in %s what is wrong with an %s card', async (locale, _, code, message) => {
      openPage({}, locale);
      await scan(code, locale);

      expect(await screen.findByText(message)).toBeTruthy();
    });

    it.each([
      ['en', 'This datapad no longer works.'],
      ['it', 'Questo datapad non funziona più.'],
    ] as const)('says in %s that a card is deactivated', async (locale, message) => {
      openPage({ isCardActive: false }, locale);
      await scan(sampleQrCode, locale);

      expect(await screen.findByText(message)).toBeTruthy();
    });

    it('can be scanned again after a wrong card', async () => {
      openPage();
      await scan(itemQrCode);
      await screen.findByText('This is not a datapad.');
      await scan(sampleQrCode);

      expect(await rows()).toEqual(['Reports', 'Day one']);
    });

    it('leaves typing the access code when the camera is refused', async () => {
      openPage();
      await press(words.en.scan);
      await screen.findByText(/^Camera permission was denied/);
      await typeCode();

      expect(await rows()).toEqual(['Reports', 'Day one']);
    });

    it('closes the scanner when the player chooses to type', async () => {
      openPage();
      await press(words.en.scan);
      await press(words.en.type);

      expect(screen.queryByRole('heading', { name: 'Scan a QR code' })).toBeNull();
    });

    it('closes the datapad when its card is deactivated', async () => {
      const { datapads } = openPage();
      await scan(sampleQrCode);
      await rows();
      datapads.change("Captain's log", { isCardActive: false });
      await press('Day one');

      expect(await screen.findByText('This datapad no longer works.')).toBeTruthy();
    });
  });

  describe('access code', () => {
    it('opens the datapad', async () => {
      await openedPage();

      expect(await rows()).toEqual(['Reports', 'Day one']);
    });

    it('sends nothing while the field is empty', async () => {
      openPage();
      await press('Type access code');

      expect(await screen.findByRole('button', { name: 'Open' })).toHaveProperty('disabled', true);
    });

    it.each([
      ['en', 'This code is not recognized.'],
      ['it', 'Questo codice non è riconosciuto.'],
    ] as const)('says in %s that a code is unknown', async (locale, message) => {
      openPage({}, locale);
      await typeCode('NOTHERE', locale);

      expect(await screen.findByText(message)).toBeTruthy();
    });

    it.each([
      ['en', 'Too many wrong codes. Wait a minute and try again.'],
      ['it', 'Troppi codici errati. Attendi un minuto e riprova.'],
    ] as const)('says in %s that there were too many wrong codes', async (locale, message) => {
      const { datapads } = openPage({}, locale);
      datapads.interrupt('POST /openings', {
        status: 429,
        code: 'errors.tooManyAccessCodeAttempts',
      });
      await typeCode('LOG123', locale);

      expect(await screen.findByText(message)).toBeTruthy();
    });

    it('keeps the wrong code in the field, to correct it', async () => {
      openPage();
      await typeCode('LOG124');
      await screen.findByText('This code is not recognized.');

      expect(screen.getByLabelText('Access code')).toHaveProperty('value', 'LOG124');
    });

    it('selects the wrong code, so the next one a scanner types replaces it', async () => {
      openPage();
      await typeCode('LOG124');
      await screen.findByText('This code is not recognized.');
      const field = screen.getByLabelText<HTMLInputElement>('Access code');

      await waitFor(() =>
        expect([field.selectionStart, field.selectionEnd]).toEqual([0, 'LOG124'.length]),
      );
    });

    it('opens another datapad', async () => {
      await openedPage();
      await press('Open another datapad');

      expect(await screen.findByRole('button', { name: 'Type access code' })).toBeTruthy();
    });

    it('sends the player to sign in once the session has ended', async () => {
      const { datapads } = openPage();
      datapads.interrupt('POST /openings', { status: 401, code: 'errors.characterSessionEnded' });
      await typeCode();

      expect(await screen.findByText('Your session has ended. Sign in again.')).toBeTruthy();
    });
  });

  describe('tree', () => {
    it('shows what a folder holds once it is opened', async () => {
      await openedPage({
        items: [datapadFolder(), datapadFile({ parentFolderId: 'folder-reports' })],
      });
      await press('Reports');

      expect(await rows()).toEqual(['Reports', 'Day one']);
    });

    it('sorts by creation date, oldest first', async () => {
      await openedPage({
        items: [
          datapadFile({ itemId: 'a', name: 'Ada', createdAtUtc: '2026-05-03T00:00:00Z' }),
          datapadFile({ itemId: 'z', name: 'Zed', createdAtUtc: '2026-05-01T00:00:00Z' }),
        ],
      });
      await press('By creation');

      expect(await rows()).toEqual(['Zed', 'Ada']);
    });

    it('keeps the open folders and the sort after a file is closed', async () => {
      await openedPage({
        items: [
          datapadFolder(),
          datapadFile({
            itemId: 'a',
            name: 'Ada',
            parentFolderId: 'folder-reports',
            createdAtUtc: '2026-05-03T00:00:00Z',
          }),
          datapadFile({
            itemId: 'z',
            name: 'Zed',
            parentFolderId: 'folder-reports',
            createdAtUtc: '2026-05-01T00:00:00Z',
          }),
        ],
      });
      await press('Reports');
      await press('By creation');
      await press('Ada');
      await press('Close');

      expect(await rows()).toEqual(['Reports', 'Zed', 'Ada']);
    });

    it('says that a datapad is empty', async () => {
      await openedPage({ items: [] });

      expect(screen.getByText('This datapad is empty.')).toBeTruthy();
    });

    it('shows only the name of a protected datapad', async () => {
      await openedPage({ isProtected: true });

      expect([
        screen.queryByText('Protected') !== null,
        screen.queryByRole('list', { name: "Captain's log" }),
      ]).toEqual([true, null]);
    });

    it.each([
      ['folder', datapadFolder({ name: 'Vault', isLocked: true })],
      ['file', datapadFile({ name: 'Vault', isLocked: true })],
    ])('shows a locked %s with its lock and no button', async (_, item) => {
      await openedPage({ items: [item] });
      const row = within(screen.getByRole('list', { name: "Captain's log" })).getByRole('listitem');

      expect([
        within(row).queryByText('Vault') !== null,
        within(row).queryByText('Locked') !== null,
        within(row).queryByRole('button'),
      ]).toEqual([true, true, null]);
    });
  });

  describe('datapad that no longer works', () => {
    it.each([
      ['a file is opened', async () => press('Day one')],
      [
        'a file is saved',
        async () => {
          await press('Day one');
          await press('Save to Storage');
        },
      ],
      [
        'the tree is read again',
        async () => {
          await press('Day one');
          await press('Close');
        },
      ],
    ])('is taken away when %s', async (when, act) => {
      const { datapads } = await openedPage();
      const route = {
        'a file is opened': 'GET /openings/:id/files/:id',
        'a file is saved': saveRoute,
        'the tree is read again': 'GET /openings/:id',
      }[when]!;
      datapads.interrupt(route, { status: 410, code: 'errors.datapadNoLongerWorks' });
      await act();
      await screen.findByText('This datapad no longer works.');

      expect(screen.queryByRole('heading', { name: "Captain's log", hidden: true })).toBeNull();
    });

    it('is told in Italian', async () => {
      const { datapads } = openPage({}, 'it');
      await typeCode('LOG123', 'it');
      await screen.findByRole('heading', { name: "Captain's log" });
      datapads.change("Captain's log", { accessCode: 'NEW456' });
      await press('Day one');

      expect(await screen.findByText('Questo datapad non funziona più.')).toBeTruthy();
    });
  });

  describe('file', () => {
    it('shows its text', async () => {
      await openedPage();
      await press('Day one');

      expect(await screen.findByText('cold')).toBeTruthy();
    });

    it('says that a copy was saved', async () => {
      await openedPage();
      await press('Day one');
      await press('Save to Storage');

      expect(await screen.findByText('A copy was saved at the top of your Storage.')).toBeTruthy();
    });

    it('makes a second copy when it is saved again after an answer', async () => {
      const { storage } = await openedPage();
      await press('Day one');
      await press('Save to Storage');
      await screen.findByText('A copy was saved at the top of your Storage.');
      await press('Save to Storage');

      await waitFor(() =>
        expect(storage.items.map(({ name }) => name)).toEqual(['Day one', 'Day one (2)']),
      );
    });

    it('makes one copy when it is saved again after a lost answer', async () => {
      const { datapads, storage } = await openedPage();
      datapads.interrupt(saveRoute, 'answerLost');
      await press('Day one');
      await press('Save to Storage');
      await screen.findByRole('alert');
      await press('Save to Storage');
      await screen.findByText('A copy was saved at the top of your Storage.');

      expect(storage.items.map(({ name }) => name)).toEqual(['Day one']);
    });

    it('makes one copy when the datapad was opened again after a lost answer', async () => {
      const { datapads, storage } = await openedPage();
      datapads.interrupt(saveRoute, 'answerLost');
      await press('Day one');
      await press('Save to Storage');
      await screen.findByRole('alert');
      await press('Close');
      await press('Open another datapad');
      await typeCode();
      await press('Day one');
      await press('Save to Storage');
      await screen.findByText('A copy was saved at the top of your Storage.');

      expect(storage.items.map(({ name }) => name)).toEqual(['Day one']);
    });

    it('makes one copy when the player visited another page after a lost answer', async () => {
      const { datapads, storage } = await openedPage();
      datapads.interrupt(saveRoute, 'answerLost');
      await press('Day one');
      await press('Save to Storage');
      await screen.findByRole('alert');
      await press('Close');
      await goTo('Storage');
      await screen.findByRole('button', { name: 'New file' });
      await goTo('Datapads');
      await press('Day one');
      await press('Save to Storage');
      await screen.findByText('A copy was saved at the top of your Storage.');

      expect(storage.items.map(({ name }) => name)).toEqual(['Day one']);
    });

    it('settles a lost answer before another file is saved', async () => {
      const { datapads, requests } = await openedPage({
        items: [datapadFile(), datapadFile({ itemId: 'file-two', name: 'Day two' })],
      });
      datapads.interrupt(saveRoute, 'answerLost');
      await press('Day one');
      await press('Save to Storage');
      await screen.findByRole('alert');
      await press('Close');
      await press('Day two');
      await press('Save to Storage');
      await screen.findByText('A copy was saved at the top of your Storage.');

      expect(requests.filter(({ path }) => path.endsWith('/closed-requests'))).toHaveLength(1);
    });

    it.each([
      ['en', 'Your Storage is full. Remove something to make room.', 'Save to Storage'],
      ['it', 'Il tuo Archivio è pieno. Elimina qualcosa per fare spazio.', 'Salva in Archivio'],
    ] as const)('says in %s that the Storage is full', async (locale, message, save) => {
      const { datapads } = openPage({}, locale);
      datapads.interrupt(saveRoute, { status: 409, code: 'errors.storageFull' });
      await typeCode('LOG123', locale);
      await press('Day one');
      await press(save);

      expect(await screen.findByText(message)).toBeTruthy();
    });
  });

  describe('read-only and read-write (SPEC-66)', () => {
    it.each([
      ['en', 'Read-only'],
      ['it', 'Sola lettura'],
    ] as const)('marks a read-only datapad in %s', async (locale, mark) => {
      openPage({}, locale);
      await typeCode('LOG123', locale);

      expect(await screen.findByText(mark)).toBeTruthy();
    });

    it('marks a protected read-only datapad', async () => {
      await openedPage({ isProtected: true });

      expect(screen.getByText('Read-only')).toBeTruthy();
    });

    it('has no mark on a read-write datapad', async () => {
      await openedPage({ isReadWrite: true });

      expect(screen.queryByText('Read-only')).toBeNull();
    });

    it('offers no Delete for a folder of a read-only datapad', async () => {
      await openedPage();

      expect(screen.queryByRole('button', { name: /^Delete/ })).toBeNull();
    });

    it('offers no Delete in a file of a read-only datapad', async () => {
      await openedPage();
      await press('Day one');
      await screen.findByText('cold');

      expect(screen.queryByRole('button', { name: /^Delete/ })).toBeNull();
    });

    it('lists a locked folder', async () => {
      await openedPage({ isReadWrite: true, items: [datapadFolder({ isLocked: true })] });

      expect(await rows()).toEqual(['Reports']);
    });

    it('offers no Delete for a locked folder', async () => {
      await openedPage({ isReadWrite: true, items: [datapadFolder({ isLocked: true })] });

      expect(screen.queryByRole('button', { name: /^Delete/ })).toBeNull();
    });

    it.each([
      ['en', 'Delete', "Delete Day one? You can't bring it back."],
      ['it', 'Elimina', 'Eliminare Day one? Non potrai recuperarlo.'],
    ] as const)('asks in %s before it deletes', async (locale, remove, question) => {
      openPage({ isReadWrite: true }, locale);
      await typeCode('LOG123', locale);
      await press('Day one');
      await press(remove);

      expect(await screen.findByText(question)).toBeTruthy();
    });

    it('deletes nothing when the player cancels', async () => {
      const { requests } = await openedPage({ isReadWrite: true });
      await press('Delete Reports');
      await press('Cancel');

      expect(requests.filter(({ method }) => method === 'DELETE')).toEqual([]);
    });

    it('takes a deleted file out of the tree', async () => {
      await openedPage({ isReadWrite: true });
      await deleteOpenFile();
      await screen.findByText('Deleted.');

      await waitFor(async () => expect(await rows()).toEqual(['Reports']));
    });

    it('takes a deleted folder out of the tree', async () => {
      await openedPage({ isReadWrite: true });
      await deleteFolder();
      await screen.findByText('Deleted.');

      await waitFor(async () => expect(await rows()).toEqual(['Day one']));
    });

    it('says that a folder is not empty', async () => {
      await openedPage({
        isReadWrite: true,
        items: [datapadFolder(), datapadFile({ parentFolderId: 'folder-reports' })],
      });
      await deleteFolder();

      expect(await screen.findByText('Empty the folder before removing it.')).toBeTruthy();
    });

    it('shows what was put in the folder meanwhile after the refusal is closed', async () => {
      const { datapads } = await openedPage({ isReadWrite: true, items: [datapadFolder()] });
      await press('Reports');
      datapads.change("Captain's log", {
        items: [datapadFolder(), datapadFile({ parentFolderId: 'folder-reports' })],
      });
      await deleteFolder();
      await screen.findByText('Empty the folder before removing it.');
      await press('Cancel');

      await waitFor(async () => expect(await rows()).toEqual(['Reports', 'Day one']));
    });

    it.each([
      ['a file', deleteFileRoute, deleteOpenFile, ['Reports']],
      ['a folder', deleteFolderRoute, deleteFolder, ['Day one']],
    ])('deletes %s once when the answer was lost', async (_, route, act, left) => {
      const { datapads, requests } = await openedPage({ isReadWrite: true });
      datapads.interrupt(route, 'answerLost');
      await act();
      await waitFor(() =>
        expect(requests.filter(({ method }) => method === 'DELETE')).toHaveLength(1),
      );
      await waitFor(() =>
        expect(
          screen.getByText(/You can't bring it back/).parentElement!.querySelector('button'),
        ).toHaveProperty('disabled', false),
      );
      await confirmDelete();
      await screen.findByText('Deleted.');

      await waitFor(async () => expect(await rows()).toEqual(left));
    });

    it('deletes a folder again when it was restored after a lost answer', async () => {
      const { datapads } = await openedPage({ isReadWrite: true });
      datapads.interrupt(deleteFolderRoute, 'answerLost');
      await deleteFolder();
      await press('Cancel');
      datapads.change("Captain's log", { items: [datapadFolder({ version: 3 }), datapadFile()] });
      await press('Open another datapad');
      await typeCode();
      await deleteFolder();
      await screen.findByText('Deleted.');

      await waitFor(async () => expect(await rows()).toEqual(['Day one']));
    });

    it.each([
      [
        'en',
        409,
        'errors.changedOnAnotherDevice',
        'This was changed on another device. Reload it and try again.',
      ],
      [
        'it',
        409,
        'errors.changedOnAnotherDevice',
        'È stato modificato su un altro dispositivo. Ricaricalo e riprova.',
      ],
      ['en', 409, 'errors.datapadReadOnly', 'This datapad is read-only.'],
      ['it', 409, 'errors.datapadReadOnly', 'Questo datapad è in sola lettura.'],
    ] as const)('says in %s why it refuses (%i %s)', async (locale, status, code, message) => {
      const { datapads } = openPage({ isReadWrite: true }, locale);
      datapads.interrupt(deleteFolderRoute, { status, code });
      const remove = locale === 'en' ? 'Delete' : 'Elimina';
      await typeCode('LOG123', locale);
      await press(`${remove} Reports`);
      await confirmDelete(remove);

      expect(await screen.findByText(message)).toBeTruthy();
    });

    it('shows the datapad as it is now after a refusal', async () => {
      const { datapads } = await openedPage({ isReadWrite: true });
      datapads.change("Captain's log", { isReadWrite: false });
      await deleteFolder();
      await press('Reload');

      expect(await screen.findByText('Read-only')).toBeTruthy();
    });

    it('takes the datapad away when it no longer works', async () => {
      const { datapads } = await openedPage({ isReadWrite: true });
      datapads.interrupt(deleteFolderRoute, { status: 410, code: 'errors.datapadNoLongerWorks' });
      await deleteFolder();

      expect(await screen.findByText('This datapad no longer works.')).toBeTruthy();
    });
  });

  it('keeps the datapad open while the player visits another page', async () => {
    const { requests } = await openedPage();
    await goTo('Storage');
    await screen.findByText('Your Storage is empty.');
    await goTo('Datapads');
    await screen.findByRole('heading', { name: "Captain's log" });

    expect(
      requests.filter(
        ({ method, path }) => method === 'POST' && path === `${datapadsPath}/openings`,
      ),
    ).toHaveLength(1);
  });
});
