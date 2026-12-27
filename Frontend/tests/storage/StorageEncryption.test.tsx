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
  const requests = openPlayerPage({
    locale,
    page: 'storage',
    features: [storageFeature],
    server: { storage, encryption },
  });
  return { storage, encryption, requests };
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
