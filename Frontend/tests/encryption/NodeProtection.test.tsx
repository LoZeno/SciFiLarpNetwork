import { act, cleanup, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { encryptionCheckIntervalMs } from '../../src/encryption/useEncryptionRequest';
import { receivedMessage } from '../../stories/fakeApi/fakeMailbox';
import { sampleFile, sampleFolder } from '../../stories/fakeApi/fakeStorage';
import {
  createWorld,
  follow,
  mailboxPagePath,
  openApp,
  openMessage,
  press,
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

    it('is in progress once a helper is at work and the pop-over is closed', async () => {
      const { encryption } = await open(path);
      await press(encrypt);
      await screen.findByText('K7M2Q1');
      encryption.startLast();
      await press('Close');

      expect(await screen.findByRole('button', { name: `Continue: ${name}` })).toBeTruthy();
    });

    describe('when a helped encryption is over while the pop-over is closed', () => {
      const ranOut = 'This encryption ran out before it was confirmed. Nothing was saved.';

      async function endWhileClosed(state: 'expired' | 'cancelled') {
        const { encryption } = await open(path);
        await press(encrypt);
        await screen.findByText('K7M2Q1');
        encryption.startLast();
        await press('Close');
        await screen.findByRole('button', { name: `Continue: ${name}` });
        encryption.endLast(state);
        await settle(encryptionCheckIntervalMs);
        await screen.findByRole('button', { name: encrypt });
      }

      it('says that it ran out', async () => {
        await endWhileClosed('expired');

        expect(screen.getByText(ranOut)).toBeTruthy();
      });

      it('says nothing when it was ended on purpose in another tab', async () => {
        await endWhileClosed('cancelled');

        expect(screen.queryByText(ranOut)).toBeNull();
      });

      it('says it until the player closes the notice', async () => {
        await endWhileClosed('expired');
        await press(`Close: ${name}`);

        expect(screen.queryByText(ranOut)).toBeNull();
      });

      it('says it no more once the player encrypts again', async () => {
        await endWhileClosed('expired');
        await press(encrypt);
        await screen.findByText('K7M2Q2');

        expect(screen.queryByText(ranOut)).toBeNull();
      });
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
      // The first signal of the connection may still come and have the page read once more.
      world.storage
        .interrupt('GET', { status: 503, code: 'errors.requestFailed' })
        .interrupt('GET', { status: 503, code: 'errors.requestFailed' });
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
        messages: [receivedMessage({ encryptionLevel: message, isRead: true })],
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
      world.storage.setLevel(3);
      await press('Save to Storage');

      await waitFor(() => expect(world.storage.items).toHaveLength(1));
    });

    describe('after a level changed and no signal arrived', () => {
      it('warns that the inbox is now more protected', async () => {
        const world = await openSupplyRun(0, 0, 0);
        world.mailbox.setLevel(2);
        await press('Save to Storage');

        expect(await screen.findByText(/level 0 instead of level 2/)).toBeTruthy();
      });

      it('warns that the Storage is now less protected', async () => {
        const world = await openSupplyRun(3, 0, 3);
        world.storage.setLevel(1);
        await press('Save to Storage');

        expect(await screen.findByText(/level 1 instead of level 3/)).toBeTruthy();
      });

      it('saves nothing before the player confirms', async () => {
        const world = await openSupplyRun(0, 0, 0);
        world.mailbox.setLevel(2);
        await press('Save to Storage');
        await screen.findByRole('button', { name: 'Save anyway' });

        expect(world.storage.items).toEqual([]);
      });

      it('saves nothing while the message cannot be read again', async () => {
        const world = await openSupplyRun(0, 0, 0);
        world.mailbox.setLevel(2);
        world.mailbox.interrupt('GET /inbox/:id', { status: 503, code: 'errors.requestFailed' });
        await press('Save to Storage');
        await screen.findByText('The request could not be completed.');

        expect(world.storage.items).toEqual([]);
      });
    });

    it('warns when the inbox was protected while the message was loading', async () => {
      const world = await open(mailboxPagePath, { messages: [receivedMessage({ isRead: true })] });
      const answer = world.mailbox.holdAnswer('GET /inbox/:id');
      await follow(/Supply run/);
      await settle();
      world.mailbox.setLevel(2);
      act(() => world.live.signalInboxChanged());
      await settle();
      answer();
      await press('Save to Storage');

      expect(await screen.findByText(/level 0 instead of level 2/)).toBeTruthy();
    });

    it('makes one copy when the answer to Save anyway was lost', async () => {
      const world = await openSupplyRun(3, 0, 0);
      await press('Save to Storage');
      await screen.findByRole('button', { name: 'Save anyway' });
      world.mailbox.interrupt('POST /inbox/:id/saved-copies', 'answerLost');
      await press('Save anyway');
      await screen.findByText('The request could not be completed.');
      await press('Save to Storage');
      await screen.findByText('A copy was saved at the top of your Storage.');

      expect(world.storage.items).toHaveLength(1);
    });
  });
});
