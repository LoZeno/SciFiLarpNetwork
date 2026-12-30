import { act, cleanup, fireEvent, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { encryptionCheckIntervalMs } from '../../src/encryption/useEncryptionRequest';
import { FakeEncryption, type FakeEncryptionOptions } from '../../stories/fakeApi/fakeEncryption';
import {
  FakeStorage,
  sampleFile,
  sampleFolder,
  storageFeature,
  type FakeStorageItem,
} from '../../stories/fakeApi/fakeStorage';
import type { RecordedRequest } from '../device/deviceTestServer';
import { playMinigame } from '../encryption/playMinigame';
import { openPlayerPage, press, type TestLocale } from '../identification/cardPage';

const lockedFolder = sampleFolder({ encryptionLevel: 2 });
const fileInside = sampleFile({ parentFolderId: 'folder-notes' });
const proofInvalid = 'This check is no longer valid. Ask your helper to check again.';

interface World {
  readonly storage: FakeStorage;
  readonly encryption: FakeEncryption;
  readonly requests: readonly RecordedRequest[];
}

function openPage(
  items: readonly FakeStorageItem[],
  options: FakeEncryptionOptions = {},
  locale: TestLocale = 'en',
): World {
  const encryption = new FakeEncryption(options);
  const storage = new FakeStorage(items, encryption);
  return { storage, encryption, requests: showPage(storage, encryption, locale) };
}

function showPage(storage: FakeStorage, encryption: FakeEncryption, locale: TestLocale = 'en') {
  return openPlayerPage({
    locale,
    page: 'storage',
    features: [storageFeature],
    server: { storage, encryption },
  });
}

function itemNamed(storage: FakeStorage, name: string) {
  return storage.items.find((item) => item.name === name);
}

async function pass(ms: number) {
  await act(() => vi.advanceTimersByTimeAsync(ms));
}

function sent(requests: readonly RecordedRequest[], method: string, path: RegExp) {
  return requests.filter((request) => request.method === method && path.test(request.path));
}

describe('Encrypting personal files (WEBFORM-08, WEBFORM-22)', () => {
  beforeEach(() => {
    window.localStorage.clear();
    vi.useFakeTimers({ shouldAdvanceTime: true });
  });

  afterEach(() => {
    cleanup();
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  describe('request', () => {
    async function encryptMemo(options: FakeEncryptionOptions = {}, locale: TestLocale = 'en') {
      const world = openPage([sampleFile()], options, locale);
      await press('Memo');
      await press(locale === 'en' ? 'Encrypt' : 'Cifra');
      return world;
    }

    it('shows the code to give to a helper', async () => {
      await encryptMemo();

      expect(await screen.findByText('K7M2Q1')).toBeTruthy();
    });

    it('shows the code as a QR code too', async () => {
      await encryptMemo();

      expect(await screen.findByRole('img', { name: 'QR code of the request code' })).toBeTruthy();
    });

    it('offers no own approval without the skill', async () => {
      await encryptMemo();
      await screen.findByText('K7M2Q1');

      expect(screen.queryByRole('button', { name: 'Approve it myself' })).toBeNull();
    });

    it('notices by itself that a helper has approved', async () => {
      const { encryption } = await encryptMemo();
      await screen.findByText('K7M2Q1');
      encryption.approveLast(2);
      await pass(encryptionCheckIntervalMs);

      expect(await screen.findByRole('button', { name: 'Confirm encryption' })).toBeTruthy();
    });

    it('goes on checking after a check without an answer', async () => {
      const { encryption } = await encryptMemo();
      await screen.findByText('K7M2Q1');
      encryption.interrupt('GET /encryption-requests/:id', 'requestLost').approveLast(2);
      await pass(encryptionCheckIntervalMs);
      await pass(encryptionCheckIntervalMs);

      expect(await screen.findByRole('button', { name: 'Confirm encryption' })).toBeTruthy();
    });

    it.each([
      ['en', 'This code has expired.'],
      ['it', 'Questo codice è scaduto.'],
    ] as const)('says in %s that the code has expired', async (locale, text) => {
      const { encryption } = await encryptMemo({}, locale);
      await screen.findByText('K7M2Q1');
      encryption.endLast('expired');
      await pass(encryptionCheckIntervalMs);

      expect(await screen.findByText(text)).toBeTruthy();
    });

    it('removes an expired code', async () => {
      const { encryption } = await encryptMemo();
      await screen.findByText('K7M2Q1');
      encryption.endLast('expired');
      await pass(encryptionCheckIntervalMs);
      await screen.findByText('This code has expired.');

      expect(screen.queryByText('K7M2Q1')).toBeNull();
    });

    it('gives a new code after the old one expired', async () => {
      const { encryption } = await encryptMemo();
      await screen.findByText('K7M2Q1');
      encryption.endLast('expired');
      await pass(encryptionCheckIntervalMs);
      await press('New code');

      expect(await screen.findByText('K7M2Q2')).toBeTruthy();
    });

    it('cancels the request when the pop-over is closed', async () => {
      const { encryption } = await encryptMemo();
      await screen.findByText('K7M2Q1');
      fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Close' }));

      await waitFor(() => expect(encryption.requests[0]?.state).toBe('cancelled'));
    });

    it('cancels the request when the player leaves the page', async () => {
      const { encryption } = await encryptMemo();
      await screen.findByText('K7M2Q1');
      cleanup();

      await waitFor(() => expect(encryption.requests[0]?.state).toBe('cancelled'));
    });

    it('drops a file removed before the approval once the pop-over is closed', async () => {
      const { storage, encryption } = await encryptMemo();
      await screen.findByText('K7M2Q1');
      storage.changeElsewhere(() => []);
      encryption.approveLast(2);
      await pass(encryptionCheckIntervalMs);
      await screen.findByText('The requested information could not be found.');
      fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Close' }));

      await waitFor(() => expect(screen.queryAllByText('Memo')).toEqual([]));
    });

    it('lets a skilled owner approve it on the same device', async () => {
      const { storage } = await encryptMemo({ canApproveOwn: true, level: 2 });
      await press('Approve it myself');
      await press('Start encryption');
      await playMinigame();
      await press('Confirm encryption');

      await waitFor(() => expect(itemNamed(storage, 'Memo')?.encryptionLevel).toBe(2));
    });

    it('saves the lower level a skilled owner chose', async () => {
      const { storage } = await encryptMemo({ canApproveOwn: true, level: 4 });
      await press('Approve it myself');
      fireEvent.change(await screen.findByRole('combobox'), { target: { value: '2' } });
      await press('Start encryption');
      await playMinigame();
      await press('Confirm encryption');

      await waitFor(() => expect(itemNamed(storage, 'Memo')?.encryptionLevel).toBe(2));
    });

    it('moves the focus to the choice of the level', async () => {
      await encryptMemo({ canApproveOwn: true });
      await press('Approve it myself');
      const level = await screen.findByRole('combobox');

      await waitFor(() => expect(document.activeElement).toBe(level));
    });

    it('can open an own request again after a lost answer', async () => {
      const { encryption } = await encryptMemo({ canApproveOwn: true });
      encryption.interrupt('POST /computer/encryption-requests', 'answerLost');
      await press('Approve it myself');
      await screen.findByRole('alert');
      await press('Approve it myself');

      expect(await screen.findByRole('combobox')).toBeTruthy();
    });

    it.each([
      ['had arrived', 'answerLost'],
      ['had not arrived', 'requestLost'],
    ] as const)('says encrypted after a lost own approval that %s', async (_, lost) => {
      const { encryption } = await encryptMemo({ canApproveOwn: true });
      encryption.interrupt('POST /computer/encryption-requests/:id/approval', lost);
      await press('Approve it myself');
      await press('Start encryption');
      await playMinigame();
      await press('Try again');

      expect(await screen.findByText('ENCRYPTED')).toBeTruthy();
    });
  });

  describe('request a helper has opened', () => {
    async function encryptMemo(locale: TestLocale = 'en') {
      const world = openPage([sampleFile()], {}, locale);
      await press('Memo');
      await press(locale === 'en' ? 'Encrypt' : 'Cifra');
      await screen.findByText('K7M2Q1');
      return world;
    }

    async function closePopOver(name = 'Close') {
      fireEvent.click(within(screen.getAllByRole('dialog').at(-1)!).getByRole('button', { name }));
    }

    it.each([
      ['en', 'Close', 'Encryption in progress'],
      ['it', 'Chiudi', 'Cifratura in corso'],
    ] as const)('is in progress in %s once its pop-over is closed', async (locale, close, text) => {
      const { encryption } = await encryptMemo(locale);
      encryption.startLast();
      await pass(encryptionCheckIntervalMs);
      await closePopOver(close);

      expect(await screen.findByText(text)).toBeTruthy();
    });

    it('is not cancelled when its pop-over is closed', async () => {
      const { encryption } = await encryptMemo();
      encryption.startLast();
      await pass(encryptionCheckIntervalMs);
      await closePopOver();
      await screen.findByText('Encryption in progress');

      expect(encryption.requests[0]?.state).toBe('open');
    });

    it('is kept when the helper opened it just before the pop-over is closed', async () => {
      const { encryption } = await encryptMemo();
      encryption.startLast();
      await closePopOver();

      expect(await screen.findByText('Encryption in progress')).toBeTruthy();
    });

    it.each(['requestLost', 'answerLost'] as const)(
      'is not cancelled when the check on closing ends with %s',
      async (lost) => {
        const { encryption } = await encryptMemo();
        encryption.startLast();
        encryption.interrupt('GET /encryption-requests/:id', lost);
        await closePopOver();
        await pass(100);

        expect(encryption.requests[0]?.state).toBe('open');
      },
    );

    it('can still be found when the check on closing got no answer', async () => {
      const { encryption } = await encryptMemo();
      encryption.startLast();
      encryption.interrupt('GET /encryption-requests/:id', 'requestLost');
      await closePopOver();

      expect(await screen.findByRole('button', { name: 'Continue: Memo' })).toBeTruthy();
    });

    it('can be gone on with', async () => {
      const { encryption } = await encryptMemo();
      encryption.startLast();
      await pass(encryptionCheckIntervalMs);
      await closePopOver();
      await press('Continue: Memo');

      expect(await screen.findByText('K7M2Q1')).toBeTruthy();
    });

    it('is not cancelled when it is closed again before it could be read', async () => {
      const { encryption } = await encryptMemo();
      encryption.startLast();
      await pass(encryptionCheckIntervalMs);
      await closePopOver();
      const goOn = await screen.findByRole('button', { name: 'Continue: Memo' });
      const release = encryption.holdAnswer('GET /encryption-requests/:id');
      fireEvent.click(goOn);
      await screen.findByRole('heading', { name: 'Encrypt: Memo' });
      await closePopOver();
      release();
      await pass(100);

      expect(encryption.requests[0]?.state).toBe('open');
    });

    it('can be confirmed after it was gone on with', async () => {
      const { storage, encryption } = await encryptMemo();
      encryption.startLast();
      await pass(encryptionCheckIntervalMs);
      await closePopOver();
      encryption.approveLast(2);
      await press('Continue: Memo');
      await press('Confirm encryption');

      await waitFor(() => expect(itemNamed(storage, 'Memo')?.encryptionLevel).toBe(2));
    });

    it.each([
      ['en', 'Close', 1_800, 'Your helper has finished. Confirm within 30 min.'],
      ['en', 'Close', 239, 'Your helper has finished. Confirm within 3 min.'],
      ['en', 'Close', 59, 'Your helper has finished. Confirm now: less than a minute is left.'],
      ['it', 'Chiudi', 239, 'Il tuo aiutante ha finito. Conferma entro 3 min.'],
      ['it', 'Chiudi', 59, 'Il tuo aiutante ha finito. Conferma subito: manca meno di un minuto.'],
    ] as const)(
      'says in %s after %s how long the owner can confirm with %i seconds left',
      async (locale, close, secondsLeft, text) => {
        const { encryption } = await encryptMemo(locale);
        encryption.startLast();
        await pass(encryptionCheckIntervalMs);
        await closePopOver(close);
        encryption.approveLast(2, secondsLeft);
        await pass(encryptionCheckIntervalMs);

        expect(await screen.findByText(text)).toBeTruthy();
      },
    );

    it.each([
      ['en', 'Close', 'Cancel', "This encryption stops and your helper's work is lost."],
      [
        'it',
        'Chiudi',
        'Annulla',
        'Questa cifratura si interrompe e il lavoro di chi ti aiuta va perso.',
      ],
    ] as const)('asks in %s before it is cancelled', async (locale, close, cancel, text) => {
      const { encryption } = await encryptMemo(locale);
      encryption.startLast();
      await pass(encryptionCheckIntervalMs);
      await closePopOver(close);
      await press(`${cancel}: Memo`);

      expect(await screen.findByText(text)).toBeTruthy();
    });

    it('stays when the player does not want to stop it', async () => {
      const { encryption } = await encryptMemo();
      encryption.startLast();
      await pass(encryptionCheckIntervalMs);
      await closePopOver();
      await press('Cancel: Memo');
      await press('Keep it');
      await pass(100);

      expect(encryption.requests[0]?.state).toBe('open');
    });

    it('can be cancelled', async () => {
      const { encryption } = await encryptMemo();
      encryption.startLast();
      await pass(encryptionCheckIntervalMs);
      await closePopOver();
      await press('Cancel: Memo');
      await press('Stop the encryption');

      await waitFor(() => expect(encryption.requests[0]?.state).toBe('cancelled'));
    });

    it('offers to encrypt again once it has run out', async () => {
      const { encryption } = await encryptMemo();
      encryption.startLast();
      await pass(encryptionCheckIntervalMs);
      await closePopOver();
      await screen.findByText('Encryption in progress');
      encryption.endLast('expired');
      await pass(encryptionCheckIntervalMs);

      expect(await screen.findByRole('button', { name: 'Encrypt' })).toBeTruthy();
    });

    describe('that is over while its pop-over is closed', () => {
      const ranOut = {
        en: 'This encryption ran out before it was confirmed. Nothing was saved.',
        it: 'Questa cifratura è scaduta prima della conferma. Non è stato salvato nulla.',
      } as const;

      async function endWhileClosed(state: 'expired' | 'cancelled', locale: TestLocale = 'en') {
        const { encryption } = await encryptMemo(locale);
        encryption.startLast();
        await pass(encryptionCheckIntervalMs);
        await closePopOver(locale === 'en' ? 'Close' : 'Chiudi');
        await screen.findByText(locale === 'en' ? 'Encryption in progress' : 'Cifratura in corso');
        encryption.endLast(state);
        await pass(encryptionCheckIntervalMs);
        await screen.findByRole('button', { name: locale === 'en' ? 'Encrypt' : 'Cifra' });
      }

      it.each(['en', 'it'] as const)('says in %s that it ran out', async (locale) => {
        await endWhileClosed('expired', locale);

        expect(screen.getByText(ranOut[locale])).toBeTruthy();
      });

      it('says nothing when it was ended on purpose in another tab', async () => {
        await endWhileClosed('cancelled');

        expect(screen.queryByText(ranOut.en)).toBeNull();
      });

      it('says it until the player closes the notice', async () => {
        await endWhileClosed('expired');
        await press('Close: Memo');

        expect(screen.queryByText(ranOut.en)).toBeNull();
      });

      it('says it no more once the player encrypts again', async () => {
        await endWhileClosed('expired');
        await press('Encrypt');
        await screen.findByText('K7M2Q2');
        await closePopOver();
        await waitFor(() => expect(screen.queryByText('K7M2Q2')).toBeNull());

        expect(screen.queryByText(ranOut.en)).toBeNull();
      });
    });

    it('is still in progress after a reload', async () => {
      const { storage, encryption } = await encryptMemo();
      encryption.startLast();
      await pass(encryptionCheckIntervalMs);
      cleanup();
      showPage(storage, encryption);
      await press('Memo');

      expect(await screen.findByText('Encryption in progress')).toBeTruthy();
    });

    it('is still in progress after a reload when another tab kept a request too', async () => {
      const { storage, encryption } = openPage([
        sampleFile(),
        sampleFile({ itemId: 'file-plan', name: 'Plan' }),
      ]);
      const keepRequestFor = async (name: string, whileOpen = () => {}) => {
        await press(name);
        await press('Encrypt');
        await screen.findByText(/^K7M2Q\d$/);
        whileOpen();
        encryption.startLast();
        await pass(encryptionCheckIntervalMs);
        await closePopOver();
        await screen.findByText('Encryption in progress');
      };
      await keepRequestFor('Memo');
      const keptByOtherTab = Object.entries(window.localStorage);
      cleanup();
      window.localStorage.clear();
      showPage(storage, encryption);
      await keepRequestFor('Plan', () =>
        keptByOtherTab.forEach(([key, value]) => window.localStorage.setItem(key, value)),
      );
      cleanup();
      showPage(storage, encryption);
      await press('Memo');

      expect(await screen.findByText('Encryption in progress')).toBeTruthy();
    });
  });

  describe('confirmation', () => {
    async function encrypt(
      items: readonly FakeStorageItem[],
      helperLevel: number,
      locale: TestLocale = 'en',
    ) {
      const world = openPage(items, { helperLevel }, locale);
      if (items.length > 1) {
        await press('Notes');
      }
      await press('Memo');
      await press(locale === 'en' ? 'Encrypt' : 'Cifra');
      return world;
    }

    it.each([
      ['en', 'This encryption raises the level from 0 to 2.'],
      ['it', 'Questa cifratura alza il livello da 0 a 2.'],
    ] as const)('says in %s that a first level at the top raises it', async (locale, text) => {
      await encrypt([sampleFile()], 2, locale);

      expect(await screen.findByText(text)).toBeTruthy();
    });

    it.each([
      ['en', 'This encryption lowers the level from 3 to 2. Hackers could open it more easily.'],
      [
        'it',
        'Questa cifratura abbassa il livello da 3 a 2. Gli hacker potrebbero aprirlo più facilmente.',
      ],
    ] as const)(
      'says in %s that a level-3 file in a level-2 folder goes down to 2',
      async (locale, text) => {
        await encrypt([lockedFolder, { ...fileInside, encryptionLevel: 3 }], 2, locale);

        expect(await screen.findByText(text)).toBeTruthy();
      },
    );

    it('compares an item with the folders above it', async () => {
      await encrypt([lockedFolder, fileInside], 1);

      expect(
        await screen.findByText('This encryption has no effect: the level stays 2.'),
      ).toBeTruthy();
    });

    it('asks to encrypt anyway when the level goes down', async () => {
      await encrypt([sampleFile({ encryptionLevel: 3 })], 1);

      expect(await screen.findByRole('button', { name: 'Encrypt anyway' })).toBeTruthy();
    });

    it('saves nothing before the owner confirms', async () => {
      const { storage } = await encrypt([sampleFile()], 2);
      await screen.findByRole('button', { name: 'Confirm encryption' });

      expect(itemNamed(storage, 'Memo')?.encryptionLevel).toBeUndefined();
    });

    it('says that the file is encrypted once it is saved', async () => {
      await encrypt([sampleFile()], 2);
      await press('Confirm encryption');

      expect(await screen.findByText('Encrypted at level 2.')).toBeTruthy();
    });

    it('marks an encrypted file with its level', async () => {
      openPage([sampleFile({ encryptionLevel: 3 })]);

      expect(await screen.findByText('Encrypted, level 3')).toBeTruthy();
    });

    it('encrypts a folder', async () => {
      const { storage } = openPage([sampleFolder()], { helperLevel: 2 });
      await press('Folder actions: Notes');
      await press('Encrypt');
      await press('Confirm encryption');

      await waitFor(() => expect(itemNamed(storage, 'Notes')?.encryptionLevel).toBe(2));
    });

    it('shows the new comparison when the item changed meanwhile', async () => {
      const { storage } = await encrypt([sampleFile()], 2);
      const confirm = await screen.findByRole('button', { name: 'Confirm encryption' });
      storage.changeElsewhere((items) =>
        items.map((item) => ({ ...item, encryptionLevel: 3, version: item.version + 100 })),
      );
      fireEvent.click(confirm);

      expect(
        await screen.findByText(/This encryption lowers the level from 3 to 2\./),
      ).toBeTruthy();
    });

    it('confirms the new comparison with the same approval', async () => {
      const { storage } = await encrypt([sampleFile()], 2);
      const confirm = await screen.findByRole('button', { name: 'Confirm encryption' });
      storage.changeElsewhere((items) =>
        items.map((item) => ({ ...item, encryptionLevel: 3, version: item.version + 100 })),
      );
      fireEvent.click(confirm);
      await press('Encrypt anyway');

      await waitFor(() => expect(itemNamed(storage, 'Memo')?.encryptionLevel).toBe(2));
    });

    it('says in it that it now takes longer', async () => {
      const { storage } = await encrypt([sampleFile()], 2, 'it');
      storage.interrupt('POST /files/:id/encryption', {
        status: 409,
        code: 'errors.encryptionContentGrew',
      });
      await press('Conferma la cifratura');

      expect(
        await screen.findByText(
          'Ora serve una cifratura più lunga di quando è iniziata. Annulla ciò che è cambiato, o chiedi di nuovo.',
        ),
      ).toBeTruthy();
    });

    describe('when it now takes longer', () => {
      async function refused() {
        const world = await encrypt([sampleFile()], 2);
        world.storage.interrupt('POST /files/:id/encryption', {
          status: 409,
          code: 'errors.encryptionContentGrew',
        });
        await press('Confirm encryption');
        await screen.findByText(
          'This now needs a longer encryption than when it started. Undo what changed, or ask again.',
        );
        return world;
      }

      it('can be confirmed again with the same approval', async () => {
        const { storage } = await refused();
        await press('Confirm encryption');

        await waitFor(() => expect(itemNamed(storage, 'Memo')?.encryptionLevel).toBe(2));
      });

      it('asks for a new code again when the first try got no answer', async () => {
        const { storage, encryption } = await refused();
        storage.interrupt('POST /files/:id/encryption-requests', 'requestLost');
        await press('New code');
        await press('Retry');

        await waitFor(() =>
          expect(encryption.requests.map(({ state }) => state)).toEqual(['cancelled', 'approved']),
        );
      });

      it('can ask for a new code', async () => {
        const { encryption } = await refused();
        await press('New code');

        await waitFor(() =>
          expect(encryption.requests.map(({ state }) => state)).toEqual(['cancelled', 'approved']),
        );
      });
    });

    it('says that a removed file is gone', async () => {
      const { storage } = await encrypt([sampleFile()], 2);
      const confirm = await screen.findByRole('button', { name: 'Confirm encryption' });
      storage.changeElsewhere(() => []);
      fireEvent.click(confirm);

      expect(await screen.findByText('The requested information could not be found.')).toBeTruthy();
    });

    it.each(['answerLost', 'requestLost'] as const)(
      'saves once when a confirmation is repeated (%s)',
      async (lost) => {
        const { storage, requests } = await encrypt([sampleFile()], 2);
        storage.interrupt('POST /files/:id/encryption', lost);
        await press('Confirm encryption');
        await screen.findByRole('alert');
        await press('Confirm encryption');
        await screen.findByText('Encrypted at level 2.');
        const ids = sent(requests, 'POST', /\/encryption$/).map(
          ({ body }) => (body as { requestId: string }).requestId,
        );

        expect([ids.length, new Set(ids).size]).toEqual([2, 1]);
      },
    );

    it('keeps the confirmation while its answer is missing', async () => {
      const { storage } = await encrypt([sampleFile()], 2);
      storage.interrupt('POST /files/:id/encryption', 'answerLost');
      await press('Confirm encryption');
      await screen.findByRole('alert');
      await pass(3 * encryptionCheckIntervalMs);

      expect(screen.queryByText('This code has expired.')).toBeNull();
    });

    it('offers a new code when the approval ran out before the confirmation', async () => {
      const { encryption } = await encrypt([sampleFile()], 2);
      const confirm = await screen.findByRole('button', { name: 'Confirm encryption' });
      encryption.endLast('expired');
      fireEvent.click(confirm);

      expect(await screen.findByRole('button', { name: 'New code' })).toBeTruthy();
    });

    it('drops the old refusal once a new code is asked for', async () => {
      const { encryption } = await encrypt([sampleFile()], 2);
      const confirm = await screen.findByRole('button', { name: 'Confirm encryption' });
      encryption.endLast('expired');
      fireEvent.click(confirm);
      await screen.findByText(proofInvalid);
      await press('New code');
      await screen.findByRole('button', { name: 'Confirm encryption' });

      expect(screen.queryByText(proofInvalid)).toBeNull();
    });

    it('does not cancel a confirmation on its way when the player leaves the page', async () => {
      const { storage, requests } = await encrypt([sampleFile()], 2);
      storage.holdAnswer('POST /files/:id/encryption');
      await press('Confirm encryption');
      await waitFor(() => expect(sent(requests, 'POST', /\/encryption$/)).toHaveLength(1));
      cleanup();
      await pass(0);

      expect(sent(requests, 'DELETE', /encryption-requests/)).toEqual([]);
    });

    it('does not cancel a confirmation without an answer when the player leaves the page', async () => {
      const { storage, requests } = await encrypt([sampleFile()], 2);
      storage.interrupt('POST /files/:id/encryption', 'answerLost');
      await press('Confirm encryption');
      await screen.findByRole('alert');
      cleanup();
      await pass(0);

      expect(sent(requests, 'DELETE', /encryption-requests/)).toEqual([]);
    });
  });

  describe('move', () => {
    async function moveOut(locale: TestLocale = 'en', items = [lockedFolder, fileInside]) {
      const world = openPage(items, {}, locale);
      await press('Notes');
      await press('Memo');
      await press(locale === 'en' ? 'Move file' : 'Sposta file');
      fireEvent.change(await screen.findByRole('combobox'), { target: { value: '' } });
      await press(locale === 'en' ? 'Move' : 'Sposta');
      return world;
    }

    it.each([
      [
        'en',
        'Moving it here lowers its protection from level 2 to level 0. Hackers could open it more easily.',
      ],
      [
        'it',
        'Spostandolo qui la protezione scende dal livello 2 al livello 0. Gli hacker potrebbero aprirlo più facilmente.',
      ],
    ] as const)('says in %s what leaving an encrypted folder does', async (locale, text) => {
      await moveOut(locale);

      expect(await screen.findByText(text)).toBeTruthy();
    });

    it('moves nothing until the player confirms', async () => {
      const { storage } = await moveOut();
      await screen.findByRole('button', { name: 'Move anyway' });

      expect(itemNamed(storage, 'Memo')?.parentFolderId).toBe('folder-notes');
    });

    it('moves the file once the player confirms', async () => {
      const { storage } = await moveOut();
      await press('Move anyway');

      await waitFor(() => expect(itemNamed(storage, 'Memo')?.parentFolderId).toBeNull());
    });

    it('asks nothing when the file keeps its own level', async () => {
      const { storage } = await moveOut('en', [
        lockedFolder,
        { ...fileInside, encryptionLevel: 2 },
      ]);

      await waitFor(() => expect(itemNamed(storage, 'Memo')?.parentFolderId).toBeNull());
    });

    describe('into an encrypted folder', () => {
      const words = {
        en: { move: 'Move file', submit: 'Move', encrypt: 'Encrypt and move' },
        it: { move: 'Sposta file', submit: 'Sposta', encrypt: 'Cifra e sposta' },
      } as const;

      async function moveIn(
        options: FakeEncryptionOptions = {},
        file = sampleFile(),
        locale: TestLocale = 'en',
      ) {
        const world = openPage([lockedFolder, file], options, locale);
        await press('Memo');
        await press(words[locale].move);
        fireEvent.change(await screen.findByRole('combobox'), {
          target: { value: 'folder-notes' },
        });
        await press(words[locale].submit);
        return world;
      }

      it.each([
        [
          'en',
          'This folder is encrypted at level 2. Encrypt this at the same level to move it there.',
        ],
        [
          'it',
          'Questa cartella è cifrata al livello 2. Cifra questo elemento allo stesso livello per spostarlo lì.',
        ],
      ] as const)('says in %s that the file must be encrypted', async (locale, text) => {
        await moveIn({}, sampleFile(), locale);

        expect(await screen.findByText(text)).toBeTruthy();
      });

      it('asks a helper for the level of the folder', async () => {
        const { encryption } = await moveIn();
        await press(words.en.encrypt);
        await screen.findByText('K7M2Q1');

        expect(encryption.requests[0]?.move).toEqual({ parentFolderId: 'folder-notes', level: 2 });
      });

      it('leaves the file where it is until the owner confirms', async () => {
        const { storage } = await moveIn({ helperLevel: 2 });
        await press(words.en.encrypt);
        await screen.findByRole('button', { name: 'Confirm and move' });

        expect(itemNamed(storage, 'Memo')?.parentFolderId).toBeNull();
      });

      it('moves the file once the owner confirms', async () => {
        const { storage } = await moveIn({ helperLevel: 2 });
        await press(words.en.encrypt);
        await press('Confirm and move');

        await waitFor(() =>
          expect(itemNamed(storage, 'Memo')?.parentFolderId).toBe('folder-notes'),
        );
      });

      it('says that it was moved', async () => {
        await moveIn({ helperLevel: 2 });
        await press(words.en.encrypt);
        await press('Confirm and move');

        expect(await screen.findByText('Encrypted and moved.')).toBeTruthy();
      });

      it('goes on with the same move after its pop-over was closed', async () => {
        const { storage, encryption } = await moveIn();
        await press(words.en.encrypt);
        await screen.findByText('K7M2Q1');
        encryption.startLast();
        await pass(encryptionCheckIntervalMs);
        fireEvent.click(
          within(screen.getAllByRole('dialog').at(-1)!).getByRole('button', { name: 'Close' }),
        );
        encryption.approveLast(2);
        await press('Continue: Memo');
        await press('Confirm and move');

        await waitFor(() =>
          expect(itemNamed(storage, 'Memo')?.parentFolderId).toBe('folder-notes'),
        );
      });

      it('says to an owner who helps themselves why there is only one level', async () => {
        await moveIn({ canApproveOwn: true, level: 3 });
        await press(words.en.encrypt);
        await press('Approve it myself');

        expect(
          await screen.findByText('This goes into an encrypted folder, so its level is fixed.'),
        ).toBeTruthy();
      });

      describe('while a helper encrypts the file where it is', () => {
        const stops = {
          en: "An encryption of this is already in progress. If you go on, it stops and your helper's work is lost.",
          it: 'Una cifratura di questo elemento è già in corso. Se continui, si interrompe e il lavoro di chi ti aiuta va perso.',
        } as const;
        const moveEncryption = 'POST /files/:id/move/encryption-requests';

        function closePopOver(name = 'Close') {
          fireEvent.click(
            within(screen.getAllByRole('dialog').at(-1)!).getByRole('button', { name }),
          );
        }

        async function moveStarted(locale: TestLocale = 'en') {
          const world = openPage([lockedFolder, sampleFile()], {}, locale);
          await press('Memo');
          await press(locale === 'en' ? 'Encrypt' : 'Cifra');
          await screen.findByText('K7M2Q1');
          world.encryption.startLast();
          await pass(encryptionCheckIntervalMs);
          closePopOver(locale === 'en' ? 'Close' : 'Chiudi');
          await press(words[locale].move);
          fireEvent.change(await screen.findByRole('combobox'), {
            target: { value: 'folder-notes' },
          });
          await press(words[locale].submit);
          await screen.findByRole('button', { name: words[locale].encrypt });
          return world;
        }

        it.each(['en', 'it'] as const)('says in %s that going on stops it', async (locale) => {
          await moveStarted(locale);

          expect(await screen.findByText(stops[locale])).toBeTruthy();
        });

        it('stops it once there is a new request', async () => {
          const { encryption } = await moveStarted();
          await press(words.en.encrypt);
          await screen.findByText('K7M2Q2');

          await waitFor(() =>
            expect(encryption.requests.map(({ state }) => state)).toEqual(['cancelled', 'open']),
          );
        });

        it('leaves it alone when the new request is refused', async () => {
          const { storage, encryption } = await moveStarted();
          storage.interrupt(moveEncryption, {
            status: 409,
            code: 'errors.storageNameUsedInFolder',
          });
          await press(words.en.encrypt);
          await pass(100);

          expect(encryption.requests.map(({ state }) => state)).toEqual(['open']);
        });

        it('leaves it alone when the player closes before there is a new request', async () => {
          const { storage, encryption } = await moveStarted();
          const release = storage.holdAnswer(moveEncryption);
          await press(words.en.encrypt);
          await screen.findByRole('heading', { name: 'Encrypt and move: Memo' });
          closePopOver();
          release();
          await pass(100);

          expect(encryption.requests.map(({ state }) => state)).toEqual(['open', 'cancelled']);
        });
      });

      it('does not warn about the same move that is already in progress', async () => {
        const { encryption } = await moveIn();
        await press(words.en.encrypt);
        await screen.findByText('K7M2Q1');
        encryption.startLast();
        await pass(encryptionCheckIntervalMs);
        fireEvent.click(
          within(screen.getAllByRole('dialog').at(-1)!).getByRole('button', { name: 'Close' }),
        );
        await press(words.en.move);
        fireEvent.change(await screen.findByRole('combobox'), {
          target: { value: 'folder-notes' },
        });
        await press(words.en.submit);
        await screen.findByRole('button', { name: words.en.encrypt });

        expect(screen.queryByText(/already in progress/)).toBeNull();
      });

      describe('that is removed meanwhile', () => {
        async function goOnWithoutTheFolder(locale: TestLocale = 'en') {
          const world = await moveIn({}, sampleFile(), locale);
          await press(words[locale].encrypt);
          await screen.findByText('K7M2Q1');
          world.encryption.startLast();
          await pass(encryptionCheckIntervalMs);
          fireEvent.click(
            within(screen.getAllByRole('dialog').at(-1)!).getByRole('button', {
              name: locale === 'en' ? 'Close' : 'Chiudi',
            }),
          );
          world.storage.changeElsewhere((items) => items.filter(({ kind }) => kind !== 'folder'));
          world.encryption.approveLast(2);
          await press(locale === 'en' ? 'Continue: Memo' : 'Continua: Memo');
          return world;
        }

        it.each([
          ['en', 'This, or the folder it was to go into, is no longer there.'],
          ['it', "Questo elemento, o la cartella in cui doveva andare, non c'è più."],
        ] as const)('says so in %s', async (locale, text) => {
          await goOnWithoutTheFolder(locale);

          expect(await screen.findByText(text)).toBeTruthy();
        });

        it('lets the file be encrypted again', async () => {
          await goOnWithoutTheFolder();
          await screen.findByText(/is no longer there/);
          fireEvent.click(
            within(screen.getAllByRole('dialog').at(-1)!).getByRole('button', { name: 'Close' }),
          );

          expect(await screen.findByRole('button', { name: 'Encrypt' })).toBeTruthy();
        });
      });

      it('leaves no name of a folder in the browser', async () => {
        const { encryption } = await moveIn();
        await press(words.en.encrypt);
        await screen.findByText('K7M2Q1');
        encryption.startLast();
        await pass(encryptionCheckIntervalMs);

        expect(JSON.stringify({ ...window.localStorage })).not.toContain('Notes');
      });

      it('asks nothing of a file that already has the level', async () => {
        const { storage } = await moveIn({}, sampleFile({ encryptionLevel: 2 }));

        await waitFor(() =>
          expect(itemNamed(storage, 'Memo')?.parentFolderId).toBe('folder-notes'),
        );
      });

      it('asks for the encryption when the folder was encrypted meanwhile', async () => {
        const { storage } = openPage([sampleFolder(), sampleFile()]);
        await press('Memo');
        await press(words.en.move);
        fireEvent.change(await screen.findByRole('combobox'), {
          target: { value: 'folder-notes' },
        });
        storage.changeElsewhere((items) =>
          items.map((item) => (item.kind === 'folder' ? { ...item, encryptionLevel: 4 } : item)),
        );
        await press(words.en.submit);

        expect(await screen.findByText(/This folder is encrypted at level 4/)).toBeTruthy();
      });

      describe('of a folder', () => {
        const moved = sampleFolder({ itemId: 'folder-plans', name: 'Plans' });

        async function moveFolderIn(files: readonly FakeStorageItem[]) {
          const world = openPage([lockedFolder, moved, ...files]);
          await press('Folder actions: Plans');
          await press('Move folder');
          fireEvent.change(await screen.findByRole('combobox'), {
            target: { value: 'folder-notes' },
          });
          await press('Move');
          return world;
        }

        it('asks for the encryption when it holds a file', async () => {
          await moveFolderIn([sampleFile({ parentFolderId: 'folder-plans' })]);

          expect(await screen.findByRole('button', { name: words.en.encrypt })).toBeTruthy();
        });

        it('asks nothing when it is empty', async () => {
          const { storage } = await moveFolderIn([]);

          await waitFor(() =>
            expect(itemNamed(storage, 'Plans')?.parentFolderId).toBe('folder-notes'),
          );
        });
      });
    });

    describe('of a new file written for an encrypted folder', () => {
      const vault = sampleFolder({ itemId: 'folder-vault', name: 'Vault', encryptionLevel: 3 });

      async function writeInFolder(
        options: FakeEncryptionOptions = {},
        folders: readonly FakeStorageItem[] = [lockedFolder],
      ) {
        const world = openPage(folders, options);
        await press('New file');
        fireEvent.change(await screen.findByLabelText('Title', { selector: 'input' }), {
          target: { value: 'Plans' },
        });
        fireEvent.change(screen.getByLabelText('Folder'), { target: { value: 'folder-notes' } });
        fireEvent.change(screen.getByLabelText('Text', { selector: 'textarea' }), {
          target: { value: 'At dawn.' },
        });
        await press('Save');
        return world;
      }

      function closePopOver() {
        fireEvent.click(
          within(screen.getAllByRole('dialog').at(-1)!).getByRole('button', { name: 'Close' }),
        );
      }

      async function moveTo(folderId: string) {
        await press('Move file');
        fireEvent.change(await screen.findByRole('combobox'), { target: { value: folderId } });
        await press('Move');
      }

      /** Gives the first request up, then asks for the encryption that moves the file into another folder. */
      async function chooseVault() {
        const world = await writeInFolder({}, [lockedFolder, vault]);
        await screen.findByText('K7M2Q1');
        closePopOver();
        await moveTo('folder-vault');
        await press('Encrypt and move');
        await screen.findByText('K7M2Q2');
        return world;
      }

      async function cancelAnEdit() {
        await press('Edit file');
        await press('Cancel');
        await screen.findByRole('button', { name: 'Move file' });
        await pass(100);
      }

      it('is not told to encrypt again once it has the level of the folder', async () => {
        const { encryption } = await writeInFolder();
        await screen.findByText('K7M2Q1');
        closePopOver();
        await press('Encrypt');
        await screen.findByText('K7M2Q2');
        encryption.approveLast(2);
        await pass(encryptionCheckIntervalMs);
        await press('Confirm encryption');
        await screen.findByText('Encrypted at level 2.');

        expect(screen.queryByText(/Encrypt it to move it into/)).toBeNull();
      });

      it('can go into another encrypted folder instead', async () => {
        const { storage, encryption } = await chooseVault();
        encryption.approveLast(3);
        await pass(encryptionCheckIntervalMs);
        await press('Confirm and move');

        await waitFor(() =>
          expect(itemNamed(storage, 'Plans')?.parentFolderId).toBe('folder-vault'),
        );
      });

      it('leaves a helper at work when an edit is cancelled', async () => {
        const { encryption } = await chooseVault();
        encryption.startLast();
        await pass(encryptionCheckIntervalMs);
        closePopOver();
        await cancelAnEdit();

        expect(encryption.requests[1]?.state).toBe('open');
      });

      it('does not ask again by itself when an edit is cancelled', async () => {
        const { encryption } = await writeInFolder();
        await screen.findByText('K7M2Q1');
        closePopOver();
        await cancelAnEdit();

        expect(encryption.requests).toHaveLength(1);
      });

      it('asks for nothing when it is moved to the top from a folder that took it', async () => {
        const { storage, encryption } = await writeInFolder({}, [sampleFolder()]);
        await moveTo('');
        await waitFor(() => expect(itemNamed(storage, 'Plans')?.parentFolderId).toBeNull());
        await screen.findByRole('button', { name: 'Move file' });
        await pass(100);

        expect(encryption.requests).toEqual([]);
      });

      it('says that it is in the top folder', async () => {
        await writeInFolder();

        expect(
          (await screen.findAllByText('Saved in the top folder. Encrypt it to move it into Notes.'))
            .length,
        ).toBeGreaterThan(0);
      });

      it('asks for the encryption by itself', async () => {
        const { encryption } = await writeInFolder();

        await waitFor(() =>
          expect(encryption.requests[0]?.move).toEqual({
            parentFolderId: 'folder-notes',
            level: 2,
          }),
        );
      });

      it('keeps the file at the top when the player gives up', async () => {
        const { storage } = await writeInFolder();
        await screen.findByText('K7M2Q1');
        fireEvent.click(
          within(screen.getAllByRole('dialog').at(-1)!).getByRole('button', { name: 'Close' }),
        );

        expect(itemNamed(storage, 'Plans')?.parentFolderId).toBeNull();
      });

      it('moves it once the owner confirms', async () => {
        const { storage } = await writeInFolder({ helperLevel: 2 });
        await press('Confirm and move');

        await waitFor(() =>
          expect(itemNamed(storage, 'Plans')?.parentFolderId).toBe('folder-notes'),
        );
      });
    });

    it('asks again with the levels as they are now', async () => {
      const { storage } = openPage([sampleFolder(), fileInside]);
      await press('Notes');
      await press('Memo');
      await press('Move file');
      fireEvent.change(await screen.findByRole('combobox'), { target: { value: '' } });
      storage.changeElsewhere((items) =>
        items.map((item) => (item.kind === 'folder' ? { ...item, encryptionLevel: 4 } : item)),
      );
      await press('Move');

      expect(await screen.findByText(/from level 4 to level 0/)).toBeTruthy();
    });
  });
});
