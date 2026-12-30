import { act, cleanup, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { receivedMessage } from '../../stories/fakeApi/fakeMailbox';
import { sampleFile, sampleFolder } from '../../stories/fakeApi/fakeStorage';
import {
  createWorld,
  mailboxPagePath,
  openApp,
  openMessage,
  press,
  requestsTo,
  settle,
  type,
  valueOf,
  writeDraft,
  type MailboxWorld,
  type WorldOptions,
} from '../mailbox/openMailbox';

const storagePagePath = '/networks/public/storage';

interface ProtectedPage {
  readonly name: 'Inbox' | 'Storage';
  readonly path: string;
  readonly encrypt: string;
  readonly confirmation: string;
  readonly at: (level: number) => WorldOptions;
  readonly part: (world: MailboxWorld) => { setLevel(level: number): void };
  readonly signal: (world: MailboxWorld) => void;
}

const pages: readonly ProtectedPage[] = [
  {
    name: 'Inbox',
    path: mailboxPagePath,
    encrypt: 'Encrypt: Inbox',
    confirmation: 'POST /inbox/encryption',
    at: (level) => ({ inboxLevel: level }),
    part: ({ mailbox }) => mailbox,
    signal: ({ live }) => live.signalInboxChanged(),
  },
  {
    name: 'Storage',
    path: storagePagePath,
    encrypt: 'Encrypt: Storage',
    confirmation: 'POST /encryption',
    at: (level) => ({ storageLevel: level }),
    part: ({ storage }) => storage,
    signal: ({ live }) => live.signalStorageChanged(),
  },
];

function levels({ mailbox, storage }: MailboxWorld) {
  return { Inbox: mailbox.protectionLevel, Storage: storage.protectionLevel };
}

async function open(path: string, options: WorldOptions = {}, locale = 'en') {
  const world = createWorld(options);
  openApp(world, path, locale);
  await settle();
  return world;
}

describe('Protection of the inbox and the Storage (SPEC-69)', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  describe.each(pages)('$name', ({ name, path, encrypt, confirmation, at, part, signal }) => {
    it.each([
      ['en', 'Not protected'],
      ['it', 'Non protetto'],
    ])('says in %s that level 0 is not protected', async (locale, text) => {
      await open(path, {}, locale);

      expect(await screen.findByText(text)).toBeTruthy();
    });

    it.each([
      ['en', 'A hacker who enters this network can open this freely.'],
      ['it', 'Un hacker che entra in questa rete può aprire tutto questo liberamente.'],
    ])('explains it in %s', async (locale, text) => {
      await open(path, {}, locale);

      expect(await screen.findByText(text)).toBeTruthy();
    });

    it('shows a lock with its level once it has one', async () => {
      await open(path, at(3));

      expect(await screen.findByText('Encrypted, level 3')).toBeTruthy();
    });

    it('is no longer called not protected once it has a level', async () => {
      await open(path, at(3));
      await screen.findByText('Encrypted, level 3');

      expect(screen.queryByText('Not protected')).toBeNull();
    });

    it('gets the level of the helper and leaves the other alone', async () => {
      const world = await open(path, { encryption: { helperLevel: 2 } });
      await press(encrypt);
      await press('Confirm encryption');
      await screen.findByText('Encrypted at level 2.');

      expect(levels(world)).toEqual({ Inbox: 0, Storage: 0, [name]: 2 });
    });

    it('shows its new level after the encryption', async () => {
      await open(path, { encryption: { helperLevel: 2 } });
      await press(encrypt);
      await press('Confirm encryption');

      expect(await screen.findByText('Encrypted, level 2')).toBeTruthy();
    });

    it('can be approved by a skilled owner', async () => {
      await open(path, { encryption: { canApproveOwn: true } });
      await press(encrypt);

      expect(await screen.findByRole('button', { name: 'Approve it myself' })).toBeTruthy();
    });

    it('says when the level goes down', async () => {
      await open(path, { ...at(3), encryption: { helperLevel: 1 } });
      await press(encrypt);

      expect(
        await screen.findByText(
          'This encryption lowers the level from 3 to 1. Hackers could open it more easily.',
        ),
      ).toBeTruthy();
    });

    it('keeps its level until a lower one is confirmed', async () => {
      const world = await open(path, { ...at(3), encryption: { helperLevel: 1 } });
      await press(encrypt);
      await screen.findByRole('button', { name: 'Encrypt anyway' });

      expect(levels(world)[name]).toBe(3);
    });

    it('compares again when a game master changed the level meanwhile', async () => {
      const world = await open(path, { encryption: { helperLevel: 2 } });
      await press(encrypt);
      await screen.findByRole('button', { name: 'Confirm encryption' });
      part(world).setLevel(5);
      await press('Confirm encryption');

      expect(await screen.findByText(/lowers the level from 5 to 2/)).toBeTruthy();
    });

    it.each([['answerLost'], ['requestLost']] as const)(
      'is encrypted once when the confirmation is sent again after %s',
      async (lost) => {
        const world = await open(path, { encryption: { helperLevel: 2 } });
        (name === 'Inbox' ? world.mailbox : world.storage).interrupt(confirmation, lost);
        await press(encrypt);
        await press('Confirm encryption');
        await screen.findByRole('alert');
        await press('Confirm encryption');
        await screen.findByText('Encrypted at level 2.');

        expect(levels(world)[name]).toBe(2);
      },
    );

    it('follows a level set by a game master while the page is open', async () => {
      const world = await open(path);
      await screen.findByText('Not protected');
      part(world).setLevel(4);
      act(() => signal(world));

      expect(await screen.findByText('Encrypted, level 4')).toBeTruthy();
    });

    it('is called not protected again when a game master clears the level', async () => {
      const world = await open(path, at(4));
      await screen.findByText('Encrypted, level 4');
      part(world).setLevel(0);
      act(() => signal(world));

      expect(await screen.findByText('Not protected')).toBeTruthy();
    });
  });

  describe('live change', () => {
    it('keeps the text typed for a new file', async () => {
      const world = await open(storagePagePath);
      await press('New file');
      await screen.findByLabelText('Title', { selector: 'input' });
      type('Title', 'Plans');
      world.storage.setLevel(4);
      act(() => world.live.signalStorageChanged());
      await screen.findByText('Encrypted, level 4');

      expect(await valueOf('Title')).toBe('Plans');
    });

    it('keeps the message being written', async () => {
      const world = await open(mailboxPagePath);
      await writeDraft({ title: 'Plans' });
      world.mailbox.setLevel(4);
      act(() => world.live.signalInboxChanged());
      await screen.findByText('Encrypted, level 4');

      expect(await valueOf('Title')).toBe('Plans');
    });

    it('keeps the files in view when reading them again fails', async () => {
      const world = await open(storagePagePath, { files: [sampleFile()] });
      await screen.findByText('Memo');
      world.storage.interrupt('GET', { status: 503, code: 'errors.requestFailed' });
      act(() => world.live.signalStorageChanged());
      await screen.findByRole('button', { name: 'Retry' });

      expect(screen.queryByText('Memo')).toBeTruthy();
    });
  });

  describe('levels inside the Storage', () => {
    it('says that a level below the level of the Storage has no effect', async () => {
      await open(storagePagePath, {
        storageLevel: 3,
        files: [sampleFile()],
        encryption: { helperLevel: 2 },
      });
      await press('Memo');
      await press('Encrypt');

      expect(
        await screen.findByText('This encryption has no effect: the level stays 3.'),
      ).toBeTruthy();
    });

    it('asks nothing when a file leaves a lower folder for the top', async () => {
      const world = await open(storagePagePath, {
        storageLevel: 3,
        files: [
          sampleFolder({ encryptionLevel: 2 }),
          sampleFile({ parentFolderId: 'folder-notes' }),
        ],
      });
      await press('Notes');
      await press('Memo');
      await press('Move file');
      const destination = await screen.findByRole<HTMLSelectElement>('combobox');
      act(() => {
        destination.value = '';
        destination.dispatchEvent(new Event('change', { bubbles: true }));
      });
      await press('Move');

      await waitFor(() =>
        expect(world.storage.items.find(({ kind }) => kind === 'file')?.parentFolderId).toBeNull(),
      );
    });
  });

  describe('Save to Storage of a message', () => {
    async function openSupplyRun(message: number, inbox: number, storage: number) {
      const world = await open(mailboxPagePath, {
        inboxLevel: inbox,
        storageLevel: storage,
        messages: [receivedMessage({ encryptionLevel: message })],
      });
      await openMessage('Supply run');
      return world;
    }

    it.each([
      [3, 0, 5],
      [0, 0, 0],
      [2, 2, 2],
    ])('asks nothing from message %i, inbox %i to Storage %i', async (message, inbox, storage) => {
      const world = await openSupplyRun(message, inbox, storage);
      await press('Save to Storage');

      await waitFor(() => expect(world.storage.items).toHaveLength(1));
    });

    it.each([
      [3, 0, 2, 'level 2 instead of level 3'],
      [0, 5, 0, 'level 0 instead of level 5'],
      [1, 4, 2, 'level 2 instead of level 4'],
    ])(
      'warns from message %i, inbox %i to Storage %i',
      async (message, inbox, storage, expected) => {
        await openSupplyRun(message, inbox, storage);
        await press('Save to Storage');

        expect(await screen.findByText(new RegExp(expected))).toBeTruthy();
      },
    );

    it('saves nothing before the player confirms', async () => {
      const world = await openSupplyRun(3, 0, 2);
      await press('Save to Storage');
      await screen.findByRole('button', { name: 'Save anyway' });

      expect(world.storage.items).toEqual([]);
    });

    it('no longer warns once a game master protected the Storage enough', async () => {
      const world = await openSupplyRun(3, 0, 0);
      const reads = () => requestsTo(world, 'GET', /\/inbox\/message-supply$/).length;
      const before = reads();
      world.storage.setLevel(3);
      act(() => world.live.signalStorageChanged());
      await waitFor(() => expect(reads()).toBeGreaterThan(before));
      await settle();
      await press('Save to Storage');

      await waitFor(() => expect(world.storage.items).toHaveLength(1));
    });

    it('warns once a game master protected the inbox meanwhile', async () => {
      const world = await openSupplyRun(0, 0, 0);
      const reads = () => requestsTo(world, 'GET', /\/inbox\/message-supply$/).length;
      const before = reads();
      world.mailbox.setLevel(2);
      act(() => world.live.signalInboxChanged());
      await waitFor(() => expect(reads()).toBeGreaterThan(before));
      await settle();
      await press('Save to Storage');

      expect(await screen.findByText(/level 0 instead of level 2/)).toBeTruthy();
    });

    describe('after a level changed while the server could not be reached', () => {
      const unreachable = { status: 503, code: 'errors.requestFailed' };

      async function openAndLoseTheChange() {
        const world = await openSupplyRun(3, 0, 3);
        const reads = () => requestsTo(world, 'GET', /\/inbox\/message-supply$/).length;
        const before = reads();
        world.storage.setLevel(1);
        world.mailbox.interrupt('GET /inbox/:id', unreachable);
        act(() => world.live.signalStorageChanged());
        await waitFor(() => expect(reads()).toBeGreaterThan(before));
        await settle();
        return world;
      }

      /** Both the page and the count of new messages read the mailbox after the signal. */
      async function openAndLoseTheInbox() {
        const world = await openSupplyRun(0, 0, 0);
        await settle();
        const reads = () => requestsTo(world, 'GET', /\/mailbox$/).length;
        const before = reads();
        world.mailbox.setLevel(5);
        world.mailbox.interrupt('GET', unreachable).interrupt('GET', unreachable);
        act(() => world.live.signalInboxChanged());
        await waitFor(() => expect(reads()).toBe(before + 2));
        await settle();
        return world;
      }

      it('warns once the server answers again', async () => {
        await openAndLoseTheChange();
        await press('Save to Storage');

        expect(await screen.findByText(/level 1 instead of level 3/)).toBeTruthy();
      });

      it('saves nothing before the player confirms', async () => {
        const world = await openAndLoseTheChange();
        await press('Save to Storage');
        await screen.findByRole('button', { name: 'Save anyway' });

        expect(world.storage.items).toEqual([]);
      });

      it('saves nothing while the server still cannot be reached', async () => {
        const world = await openAndLoseTheChange();
        world.mailbox.interrupt('GET /inbox/:id', unreachable);
        await press('Save to Storage');
        await screen.findByText('The request could not be completed.');

        expect(world.storage.items).toEqual([]);
      });

      it('warns when only the change of the inbox was lost', async () => {
        const world = await openAndLoseTheInbox();
        await press('Save to Storage');
        await screen.findByText(/level 0 instead of level 5/);

        expect(world.storage.items).toEqual([]);
      });

      it('saves nothing when neither the inbox nor the message can be read', async () => {
        const world = await openAndLoseTheInbox();
        world.mailbox.interrupt('GET /inbox/:id', unreachable);
        await press('Save to Storage');
        await screen.findByText('The request could not be completed.');

        expect(world.storage.items).toEqual([]);
      });
    });
  });
});
