import { act, cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { successNoticeDurationMs } from '../../src/hud/SuccessNotice';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AppRouter } from '../../src/app/AppRouter';
import { formatDateTime, LocaleProvider } from '../../src/i18n/LocaleProvider';
import {
  FakeStorage,
  sampleFile,
  sampleFolder,
  storageFeature,
} from '../../stories/fakeApi/fakeStorage';
import { DataMemoryRouter } from '../../stories/support/DataMemoryRouter';
import { QuietLiveUpdates } from '../signedIn/QuietLiveUpdates';
import { stubDeviceServer, type TestSession } from '../device/deviceTestServer';

const session: TestSession = {
  title: null,
  name: 'Kira',
  networkCode: 'public',
  inboxAddress: '#kira@public',
  features: [storageFeature],
};

const texts = {
  en: {
    staleEdit: 'This was changed on another device. Copy your text, then reload.',
    staleMove: 'This was changed on another device. Reload it and try again.',
    full: 'Your Storage is full. Remove something to make room.',
    reload: 'Reload',
  },
  it: {
    staleEdit: 'È stato modificato su un altro dispositivo. Copia il tuo testo, poi ricarica.',
    staleMove: 'È stato modificato su un altro dispositivo. Ricaricalo e riprova.',
    full: 'Il tuo Archivio è pieno. Elimina qualcosa per fare spazio.',
    reload: 'Ricarica',
  },
} as const;

function openPage(storage: FakeStorage, locale = 'en') {
  window.localStorage.setItem('scifi-larp-network.locale', locale);
  stubDeviceServer({
    registered: true,
    deviceNetworks: [{ networkId: 'n-public', code: 'public', name: 'Public Net', theme: 'blue' }],
    session,
    storage,
  });
  render(
    <LocaleProvider>
      <QuietLiveUpdates>
        <DataMemoryRouter initialEntries={['/networks/public/storage']}>
          <AppRouter />
        </DataMemoryRouter>
      </QuietLiveUpdates>
    </LocaleProvider>,
  );
}

async function press(name: string | RegExp) {
  fireEvent.click(await screen.findByRole('button', { name }));
}

function type(label: string, value: string) {
  fireEvent.change(screen.getByLabelText(label, { selector: 'input, textarea' }), {
    target: { value },
  });
}

async function rows() {
  const tree = await screen.findByRole('list', { name: 'Storage' });
  return within(tree)
    .getAllByRole('listitem')
    .map((row) => row.querySelector('.storage-item-name')?.textContent?.replace(/^[▸▾] /, ''));
}

async function removeOpenFolder() {
  await press('Remove folder');
  fireEvent.click(
    within(await screen.findByRole('alert')).getByRole('button', { name: 'Remove folder' }),
  );
}

async function openFile(storage: FakeStorage, title = 'Memo', locale = 'en') {
  openPage(storage, locale);
  await press(title);
}

describe('Storage page (WEBFORM-08)', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  describe('tree', () => {
    it('lists folders before files, each by name', async () => {
      openPage(
        new FakeStorage([
          sampleFile({ itemId: 'f-zed', name: 'zed' }),
          sampleFolder({ itemId: 'd-b', name: 'beta' }),
          sampleFile({ itemId: 'f-ada', name: 'Ada' }),
          sampleFolder({ itemId: 'd-a', name: 'Alpha' }),
        ]),
      );

      expect(await rows()).toEqual(['Alpha', 'beta', 'Ada', 'zed']);
    });

    it('sorts by creation date, oldest first, folders still first', async () => {
      openPage(
        new FakeStorage([
          sampleFile({ itemId: 'f-a', name: 'Ada', createdAtUtc: '2026-05-03T00:00:00Z' }),
          sampleFile({ itemId: 'f-z', name: 'Zed', createdAtUtc: '2026-05-01T00:00:00Z' }),
          sampleFolder({ itemId: 'd-y', name: 'Young', createdAtUtc: '2026-05-04T00:00:00Z' }),
        ]),
      );
      await press('By creation');

      expect(await rows()).toEqual(['Young', 'Zed', 'Ada']);
    });

    it('sorts by last change, newest first, folders still first', async () => {
      openPage(
        new FakeStorage([
          sampleFile({ itemId: 'f-a', name: 'Ada', changedAtUtc: '2026-05-01T00:00:00Z' }),
          sampleFile({ itemId: 'f-z', name: 'Zed', changedAtUtc: '2026-05-03T00:00:00Z' }),
          sampleFolder({ itemId: 'd-y', name: 'Young', changedAtUtc: '2026-04-01T00:00:00Z' }),
        ]),
      );
      await press('By last change');

      expect(await rows()).toEqual(['Young', 'Zed', 'Ada']);
    });

    it.each([
      ['By name', 'Changed: ', '2026-05-02T09:30:00Z'],
      ['By last change', 'Changed: ', '2026-05-02T09:30:00Z'],
      ['By creation', 'Created: ', '2026-05-01T11:00:00Z'],
    ])('shows the date its sort is about (%s)', async (sort, label, date) => {
      openPage(new FakeStorage([sampleFile({ changedAtUtc: '2026-05-02T09:30:00Z' })]));
      await press(sort);

      expect(
        await screen.findByRole('button', {
          name: 'Memo',
          description: `${label}${formatDateTime(new Date(date), 'en')}`,
        }),
      ).toBeDefined();
    });

    it('shows what a folder holds once it is opened', async () => {
      openPage(new FakeStorage([sampleFolder(), sampleFile({ parentFolderId: 'folder-notes' })]));
      await press('Notes');

      expect(await rows()).toEqual(['Notes', 'Memo']);
    });

    it('hides what a folder holds again when it is closed', async () => {
      openPage(new FakeStorage([sampleFolder(), sampleFile({ parentFolderId: 'folder-notes' })]));
      await press('Notes');
      await screen.findByRole('button', { name: 'Memo' });
      await press('Notes');

      expect(await rows()).toEqual(['Notes']);
    });

    it.each([
      ['en', 'Your Storage is empty.'],
      ['it', 'Il tuo Archivio è vuoto.'],
    ])('says when it is empty (%s)', async (locale, text) => {
      openPage(new FakeStorage(), locale);

      expect(await screen.findByText(text)).toBeDefined();
    });
  });

  describe('files', () => {
    it('shows a file with its text', async () => {
      await openFile(new FakeStorage([sampleFile()]));

      expect((await screen.findByText('dock')).tagName).toBe('STRONG');
    });

    it('adds a file into the chosen folder', async () => {
      const storage = new FakeStorage([sampleFolder()]);
      openPage(storage);
      await press('New file');
      fireEvent.change(await screen.findByLabelText('Folder'), {
        target: { value: 'folder-notes' },
      });
      type('Title', 'Orders');
      type('Text', 'Hold the line.');
      await press('Save');
      await screen.findByRole('heading', { name: 'Orders' });

      expect(storage.items.find((item) => item.kind === 'file')).toMatchObject({
        name: 'Orders',
        parentFolderId: 'folder-notes',
      });
    });

    it('says a new file needs text', async () => {
      openPage(new FakeStorage());
      await press('New file');
      type('Title', 'Orders');
      await press('Save');

      expect((await screen.findByRole('alert')).textContent).toContain(
        'Enter the file text, up to 20,000 characters.',
      );
    });

    it('edits a file', async () => {
      const storage = new FakeStorage([sampleFile()]);
      await openFile(storage);
      await press('Edit file');
      type('Title', 'Orders');
      type('Text', 'Hold the line.');
      await press('Save');
      await screen.findByRole('heading', { name: 'Orders' });

      expect(storage.items).toMatchObject([{ name: 'Orders', body: 'Hold the line.' }]);
    });

    it('moves a file into a folder', async () => {
      const storage = new FakeStorage([sampleFolder(), sampleFile()]);
      await openFile(storage);
      await press('Move file');
      fireEvent.change(await screen.findByLabelText('Folder'), {
        target: { value: 'folder-notes' },
      });
      await press('Move');
      await screen.findByRole('button', { name: 'Edit file' });

      expect(storage.items.find((item) => item.kind === 'file')?.parentFolderId).toBe(
        'folder-notes',
      );
    });

    it('removes a file after asking', async () => {
      const storage = new FakeStorage([sampleFile()]);
      await openFile(storage);
      await press('Remove file');
      const question = await screen.findByRole('alert');
      fireEvent.click(within(question).getByRole('button', { name: 'Remove file' }));

      expect(await screen.findByText('Removed.')).toBeDefined();
    });

    it('closes the removed notice by itself after a while', async () => {
      vi.useFakeTimers({ shouldAdvanceTime: true });
      try {
        await openFile(new FakeStorage([sampleFile()]));
        await press('Remove file');
        const question = await screen.findByRole('alert');
        fireEvent.click(within(question).getByRole('button', { name: 'Remove file' }));
        await screen.findByText('Removed.');
        await act(async () => {
          await vi.advanceTimersByTimeAsync(successNoticeDurationMs);
        });

        expect(screen.queryByText('Removed.')).toBeNull();
      } finally {
        vi.useRealTimers();
      }
    });

    it('shows a picture as a picture and a video as a video', async () => {
      await openFile(
        new FakeStorage([
          sampleFile({ body: '![Dock map](media:m-1)\n\n![Video launch](media:m-2)' }),
        ]),
      );
      const picture = await screen.findByRole('img', { name: 'Dock map' });
      const video = screen.getByLabelText('Video launch');

      expect([picture.tagName, video.tagName, video.getAttribute('src')]).toEqual([
        'IMG',
        'VIDEO',
        '/api/v1/device/media/m-2/content',
      ]);
    });

    it('shows the pictures of a file being edited in its preview', async () => {
      await openFile(new FakeStorage([sampleFile({ body: '![Dock map](media:m-1)' })]));
      await press('Edit file');

      const picture = await screen.findByRole('img', { name: 'Dock map' });

      expect(picture.getAttribute('src')).toBe('/api/v1/device/media/m-1/content');
    });

    it('says a new file cannot have pictures in its preview', async () => {
      openPage(new FakeStorage());
      await press('New file');
      type('Text', '![Dock map](media:m-1)');

      expect(await screen.findByText("Pictures and videos can't be added here.")).toBeDefined();
    });

    it('keeps the typed text when a picture in a new file is refused', async () => {
      const storage = new FakeStorage();
      openPage(storage);
      await press('New file');
      type('Title', 'Memo');
      type('Text', '![Dock map](media:m-1)');
      await press('Save');
      await screen.findByRole('alert');

      expect([
        (screen.getByLabelText('Text', { selector: 'textarea' }) as HTMLTextAreaElement).value,
        storage.items.length,
      ]).toEqual(['![Dock map](media:m-1)', 0]);
    });
  });

  describe('folders', () => {
    it('adds a folder', async () => {
      const storage = new FakeStorage();
      openPage(storage);
      await press('New folder');
      type('Folder name', 'Plans');
      await press('Save');

      await waitFor(() => expect(storage.items.map((item) => item.name)).toEqual(['Plans']));
    });

    it('renames a folder', async () => {
      const storage = new FakeStorage([sampleFolder()]);
      openPage(storage);
      await press('Folder actions: Notes');
      await press('Rename folder');
      type('Folder name', 'Plans');
      await press('Save');

      await waitFor(() => expect(storage.items[0]?.name).toBe('Plans'));
    });

    it('renames a folder again before the tree has caught up with the first rename', async () => {
      const storage = new FakeStorage([sampleFolder()]);
      openPage(storage);
      await press('Folder actions: Notes');
      await press('Rename folder');
      type('Folder name', 'Plans');
      storage.answerNextTreeFromNow();
      await press('Save');
      await press('Rename folder');
      type('Folder name', 'Orders');
      await press('Save');

      await waitFor(() => expect(storage.items[0]?.name).toBe('Orders'));
    });

    it('moves a folder before the tree has caught up with its rename', async () => {
      const storage = new FakeStorage([
        sampleFolder(),
        sampleFolder({ itemId: 'd-2', name: 'Other' }),
      ]);
      openPage(storage);
      await press('Folder actions: Notes');
      await press('Rename folder');
      type('Folder name', 'Plans');
      storage.answerNextTreeFromNow();
      await press('Save');
      await press('Move folder');
      fireEvent.change(await screen.findByLabelText('Folder'), { target: { value: 'd-2' } });
      await press('Move');

      await waitFor(() => expect(storage.items[0]?.parentFolderId).toBe('d-2'));
    });

    it('removes a folder just renamed', async () => {
      const storage = new FakeStorage([sampleFolder()]);
      openPage(storage);
      await press('Folder actions: Notes');
      await press('Rename folder');
      type('Folder name', 'Plans');
      await press('Save');
      await removeOpenFolder();

      expect(await screen.findByText('Removed.')).toBeDefined();
    });

    it('removes a folder just moved', async () => {
      const storage = new FakeStorage([
        sampleFolder(),
        sampleFolder({ itemId: 'd-2', name: 'Other' }),
      ]);
      openPage(storage);
      await press('Folder actions: Notes');
      await press('Move folder');
      fireEvent.change(await screen.findByLabelText('Folder'), { target: { value: 'd-2' } });
      await press('Move');
      await removeOpenFolder();

      expect(await screen.findByText('Removed.')).toBeDefined();
    });

    it('removes a folder after reloading a stale removal', async () => {
      const storage = new FakeStorage([sampleFolder()]);
      openPage(storage);
      await press('Folder actions: Notes');
      storage.changeElsewhere((items) => items.map((item) => ({ ...item, version: 99 })));
      await removeOpenFolder();
      await press('Reload');
      await removeOpenFolder();

      expect(await screen.findByText('Removed.')).toBeDefined();
    });

    it('says a folder removed on another device is gone after reloading', async () => {
      const storage = new FakeStorage([sampleFolder()]);
      openPage(storage);
      await press('Folder actions: Notes');
      storage.changeElsewhere(() => []);
      await removeOpenFolder();
      await press('Reload');

      expect(await screen.findByText('Removed.')).toBeDefined();
    });

    it('shows a folder added into a closed folder', async () => {
      openPage(new FakeStorage([sampleFolder()]));
      await press('New folder');
      fireEvent.change(await screen.findByLabelText('Folder'), {
        target: { value: 'folder-notes' },
      });
      type('Folder name', 'Clues');
      await press('Save');

      await waitFor(async () => expect(await rows()).toEqual(['Notes', 'Clues']));
    });

    it('shows a file added into a closed folder', async () => {
      openPage(new FakeStorage([sampleFolder()]));
      await press('New file');
      fireEvent.change(await screen.findByLabelText('Folder'), {
        target: { value: 'folder-notes' },
      });
      type('Title', 'Orders');
      type('Text', 'Hold the line.');
      await press('Save');
      await press('Close');

      await waitFor(async () => expect(await rows()).toEqual(['Notes', 'Orders']));
    });

    it('cannot move a folder into itself', async () => {
      openPage(new FakeStorage([sampleFolder(), sampleFolder({ itemId: 'd-2', name: 'Other' })]));
      await press('Folder actions: Notes');
      await press('Move folder');
      const choices = within(await screen.findByLabelText('Folder')).getAllByRole('option');

      expect(choices.map((choice) => choice.textContent?.trim())).toEqual([
        'Storage (top)',
        'Other',
      ]);
    });
  });

  describe('changed on another device', () => {
    it.each(['en', 'it'] as const)('keeps the typed text of a stale edit (%s)', async (locale) => {
      const storage = new FakeStorage([sampleFile()]);
      await openFile(storage, 'Memo', locale);
      await press(locale === 'en' ? 'Edit file' : 'Modifica file');
      storage.changeElsewhere((items) => items.map((item) => ({ ...item, version: 99 })));
      type(locale === 'en' ? 'Title' : 'Titolo', 'Mine');
      await press(locale === 'en' ? 'Save' : 'Salva');

      expect([
        await screen.findByText(texts[locale].staleEdit),
        screen.getByRole('button', { name: texts[locale].reload }),
        screen.getByDisplayValue('Mine'),
      ]).toHaveLength(3);
    });

    it.each(['en', 'it'] as const)('says a stale move needs a reload (%s)', async (locale) => {
      const storage = new FakeStorage([sampleFolder(), sampleFile()]);
      await openFile(storage, 'Memo', locale);
      await press(locale === 'en' ? 'Move file' : 'Sposta file');
      storage.changeElsewhere((items) => items.map((item) => ({ ...item, version: 99 })));
      fireEvent.change(await screen.findByLabelText(locale === 'en' ? 'Folder' : 'Cartella'), {
        target: { value: 'folder-notes' },
      });
      await press(locale === 'en' ? 'Move' : 'Sposta');

      expect(await screen.findByText(texts[locale].staleMove)).toBeDefined();
    });

    it('says a stale removal needs a reload', async () => {
      const storage = new FakeStorage([sampleFile()]);
      await openFile(storage);
      storage.changeElsewhere((items) => items.map((item) => ({ ...item, version: 99 })));
      await press('Remove file');
      fireEvent.click(
        within(await screen.findByRole('alert')).getByRole('button', { name: 'Remove file' }),
      );

      expect(await screen.findByText(texts.en.staleMove)).toBeDefined();
    });
  });

  it.each(['en', 'it'] as const)('says when the Storage is full (%s)', async (locale) => {
    const storage = new FakeStorage().interrupt('POST /folders', {
      status: 409,
      code: 'errors.storageFull',
    });
    openPage(storage, locale);
    await press(locale === 'en' ? 'New folder' : 'Nuova cartella');
    type(locale === 'en' ? 'Folder name' : 'Nome della cartella', 'Plans');
    await press(locale === 'en' ? 'Save' : 'Salva');

    expect(await screen.findByText(texts[locale].full)).toBeDefined();
  });

  describe('after a lost reply', () => {
    it('saves a new file whose answer was lost, then changed, as one file', async () => {
      const storage = new FakeStorage().interrupt('POST /files', 'answerLost');
      openPage(storage);
      await press('New file');
      type('Title', 'Orders');
      type('Text', 'Hold.');
      await press('Save');
      await screen.findByRole('alert');
      type('Title', 'New orders');
      type('Text', 'Advance.');
      await press('Save');
      await screen.findByRole('heading', { name: 'New orders' });

      expect(storage.items).toMatchObject([{ name: 'New orders', body: 'Advance.' }]);
    });

    it('keeps a file whose removal never arrived, with the edit saved', async () => {
      const storage = new FakeStorage([sampleFile()]).interrupt('DELETE /files/:id', 'requestLost');
      await openFile(storage);
      await press('Remove file');
      fireEvent.click(
        within(await screen.findByRole('alert')).getByRole('button', { name: 'Remove file' }),
      );
      await waitFor(() => expect(screen.getAllByRole('alert')).toHaveLength(2));
      await press('Cancel');
      await press('Edit file');
      type('Text', 'Edited.');
      await press('Save');
      await screen.findByRole('button', { name: 'Edit file' });

      expect(storage.items).toMatchObject([{ name: 'Memo', body: 'Edited.' }]);
    });
  });
});
