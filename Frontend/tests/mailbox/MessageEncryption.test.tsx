import { cleanup, fireEvent, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { encryptionCheckIntervalMs } from '../../src/encryption/useEncryptionRequest';
import { receivedMessage } from '../../stories/fakeApi/fakeMailbox';
import { sampleFile, sampleFolder } from '../../stories/fakeApi/fakeStorage';
import { playMinigame } from '../encryption/playMinigame';
import {
  mailboxPagePath,
  openMailbox,
  openMessage,
  press,
  requestsTo,
  sends,
  sentTitles,
  settle,
  texts,
  type,
  valueOf,
  writeDraft,
  type MailboxWorld,
} from './openMailbox';

const encryptAndSend = 'Encrypt and send';
const messageLevel = 'This message will be encrypted at level 2.';
const proofInvalid = 'This check is no longer valid. Ask your helper to check again.';
const lockedFolder = sampleFolder({ encryptionLevel: 3 });
const fileInside = sampleFile({ parentFolderId: 'folder-notes' });

/** The last button with this name: the one in the pop-over, which comes after the one in the message. */
async function pressLast(name: string) {
  const buttons = await screen.findAllByRole('button', { name });
  fireEvent.click(buttons.at(-1)!);
  await settle();
}

function sentMessages(world: MailboxWorld) {
  return world.mailbox.messages.filter(({ view }) => view === 'sent');
}

async function attachMemo() {
  await press('Attach file');
  await press(/Notes/);
  await press(/Memo/);
}

/** Dismisses the panel and answers a received message, whose reply takes the place of the draft. */
async function replaceWithReply() {
  fireEvent.keyDown(document.body, { key: 'Escape' });
  await settle();
  await openMessage('Supply run');
  await press('Reply');
  await screen.findByText('You have an unsent message. Discard it and write the reply?');
  fireEvent.click(
    within(screen.getAllByRole('dialog').at(-1)!).getByRole('button', { name: 'Discard message' }),
  );
  await screen.findByRole('heading', { name: 'Reply to message' });
}

/** Writes a message and asks for its encryption, which a helper approves at once at level 2. */
async function writeApproved(options: Parameters<typeof openMailbox>[0] = {}) {
  const world = await openMailbox({ encryption: { helperLevel: 2 }, ...options });
  await writeDraft();
  await press(encryptAndSend);
  await screen.findByText(messageLevel);
  return world;
}

describe('Encrypted messages (WEBFORM-33, WEBFORM-22)', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  describe('Encrypt and send', () => {
    it('sends nothing until the sender confirms the level', async () => {
      const world = await writeApproved();

      expect(sends(world)).toEqual([]);
    });

    it('sends the message with the level of the helper', async () => {
      const world = await writeApproved();
      await pressLast(encryptAndSend);

      await waitFor(() => expect(sentMessages(world)[0]?.encryptionLevel).toBe(2));
    });

    it('lets a skilled sender do it all on one device', async () => {
      const world = await openMailbox({ encryption: { canApproveOwn: true, level: 2 } });
      await writeDraft();
      await press(encryptAndSend);
      await press('Approve it myself');
      await press('Start encryption');
      await playMinigame();
      await screen.findByText(messageLevel);
      await pressLast(encryptAndSend);

      await waitFor(() => expect(sentMessages(world)[0]?.encryptionLevel).toBe(2));
    });

    it('asks no helper for a message that cannot be sent', async () => {
      const world = await openMailbox();
      await writeDraft({ to: 'nobody' });
      await press(encryptAndSend);
      await screen.findAllByRole('alert');

      expect(world.encryption.requests).toEqual([]);
    });

    it('names an attachment above the approved level', async () => {
      await openMailbox({
        files: [lockedFolder, fileInside],
        encryption: { helperLevel: 2 },
      });
      await writeDraft();
      await attachMemo();
      await press(encryptAndSend);

      expect(await screen.findByText('Memo (level 3)')).toBeTruthy();
    });

    it('keeps the draft when the pop-over is closed', async () => {
      await writeApproved();
      await pressLast('Close');

      expect(await valueOf('Title')).toBe('Status');
    });

    it('sends nothing when the pop-over is closed', async () => {
      const world = await writeApproved();
      await pressLast('Close');

      expect(sends(world)).toEqual([]);
    });

    it('cancels the request when the pop-over is closed', async () => {
      const world = await writeApproved();
      await pressLast('Close');

      await waitFor(() => expect(world.encryption.requests[0]?.state).toBe('cancelled'));
    });

    it('keeps the approval when the sender goes back to the message', async () => {
      const world = await writeApproved();
      await pressLast('Back to message');
      await waitFor(() => expect(screen.queryByText(messageLevel)).toBeNull());
      type('Title', 'Changed');
      await press(encryptAndSend);
      await screen.findByText(messageLevel);
      await pressLast(encryptAndSend);

      await waitFor(() =>
        expect([sentTitles(world), world.encryption.requests.length]).toEqual([['Changed'], 1]),
      );
    });

    it('offers a new code when the approval has run out', async () => {
      const world = await writeApproved();
      world.encryption.endLast('expired');
      await pressLast(encryptAndSend);

      expect(await screen.findByRole('button', { name: 'New code' })).toBeTruthy();
    });

    it('drops the old refusal once a new code is asked for', async () => {
      const world = await writeApproved();
      world.encryption.endLast('expired');
      await pressLast(encryptAndSend);
      await screen.findAllByText(proofInvalid);
      await press('New code');
      await screen.findByText(messageLevel);

      expect(screen.queryAllByText(proofInvalid)).toEqual([]);
    });

    describe('an approval kept with the message', () => {
      async function keepApproval() {
        const world = await writeApproved({ messages: [receivedMessage()] });
        await pressLast('Back to message');
        await waitFor(() => expect(screen.queryByText(messageLevel)).toBeNull());
        return world;
      }

      it.each([
        ['is sent without encryption', () => press('Send')],
        ['is discarded', () => press('Discard message')],
        ['is replaced by a reply', replaceWithReply],
      ])('is cancelled when the message %s', async (_, giveUp) => {
        const world = await keepApproval();
        await giveUp();

        await waitFor(() => expect(world.encryption.requests[0]?.state).toBe('cancelled'));
      });
    });

    it('does not cancel a send on its way when a reply replaces the message', async () => {
      const world = await writeApproved({ messages: [receivedMessage()] });
      world.mailbox.holdAnswer('POST /sent');
      await pressLast(encryptAndSend);
      world.navigate('/networks/public/contacts');
      await screen.findByRole('button', { name: 'Add contact' });
      world.navigate(mailboxPagePath);
      await screen.findByRole('heading', { name: 'New message' });
      await replaceWithReply();

      expect(requestsTo(world, 'DELETE', /encryption-requests/)).toEqual([]);
    });

    it('confirms the draft as it is now when the first message had not arrived', async () => {
      const world = await writeApproved();
      world.mailbox.interrupt('POST /sent', 'requestLost');
      await pressLast(encryptAndSend);
      await screen.findAllByRole('alert');
      await pressLast('Back to message');
      await waitFor(() => expect(screen.queryByText(messageLevel)).toBeNull());
      type('Title', 'Changed');
      await press(encryptAndSend);
      await screen.findByText(messageLevel);
      await pressLast(encryptAndSend);

      await waitFor(() =>
        expect(
          sentMessages(world).map(({ title, encryptionLevel }) => [title, encryptionLevel]),
        ).toEqual([['Changed', 2]]),
      );
    });

    it('asks first when the message without an answer had been sent', async () => {
      const world = await writeApproved();
      world.mailbox.interrupt('POST /sent', 'answerLost');
      await pressLast(encryptAndSend);
      await screen.findAllByRole('alert');
      await pressLast('Back to message');
      await waitFor(() => expect(screen.queryByText(messageLevel)).toBeNull());
      await press(encryptAndSend);
      await screen.findByText(texts.alreadySent);

      expect(sentTitles(world)).toEqual(['Status']);
    });

    it('needs a new approval to send a second message', async () => {
      const world = await writeApproved();
      world.mailbox.interrupt('POST /sent', 'answerLost');
      await pressLast(encryptAndSend);
      await screen.findAllByRole('alert');
      await pressLast(encryptAndSend);
      await screen.findByText(texts.alreadySent);
      await press('Send this one too');
      await screen.findByText(messageLevel);

      expect([world.encryption.requests.length, sentTitles(world).length]).toEqual([2, 1]);
    });

    it('says in Italian what level the message gets', async () => {
      await openMailbox({ locale: 'it', encryption: { helperLevel: 2 } });
      await press('Scrivi messaggio');
      type(/^Indirizzo 1$/, '#zed@public');
      type('Titolo', 'Stato');
      type('Testo', 'Tutto tranquillo.');
      await press('Cifra e invia');

      expect(await screen.findByText('Questo messaggio sarà cifrato al livello 2.')).toBeTruthy();
    });
  });

  describe('Send without encryption', () => {
    async function sendWithMemo() {
      const world = await openMailbox({ files: [lockedFolder, fileInside] });
      await writeDraft();
      await attachMemo();
      await press('Send');
      return world;
    }

    it('warns about a file from an encrypted folder', async () => {
      await sendWithMemo();

      expect(await screen.findByText('Memo (level 3)')).toBeTruthy();
    });

    it('sends nothing before the warning is confirmed', async () => {
      const world = await sendWithMemo();
      await screen.findByText('Memo (level 3)');

      expect(sends(world)).toEqual([]);
    });

    it('sends the message once the warning is confirmed', async () => {
      const world = await sendWithMemo();
      await press('Send anyway');

      await waitFor(() => expect(sentTitles(world)).toEqual(['Status']));
    });

    it('warns about a file that was encrypted after it was attached', async () => {
      const world = await openMailbox({ files: [sampleFolder(), fileInside] });
      await writeDraft();
      await attachMemo();
      world.storage.changeElsewhere((items) =>
        items.map((item) => (item.kind === 'file' ? { ...item, encryptionLevel: 4 } : item)),
      );
      await press('Send');

      expect(await screen.findByText('Memo (level 4)')).toBeTruthy();
    });

    it('asks nothing about files that are not encrypted', async () => {
      const world = await openMailbox({ files: [sampleFolder(), fileInside] });
      await writeDraft();
      await attachMemo();
      await press('Send');

      await waitFor(() => expect(sentTitles(world)).toEqual(['Status']));
    });
  });

  describe('Received', () => {
    const encrypted = receivedMessage({
      encryptionLevel: 3,
      attachments: [{ attachmentId: 'a-1', title: 'Map', body: 'North.' }],
    });

    it('marks an encrypted message in the list', async () => {
      await openMailbox({ messages: [encrypted] });

      expect(await screen.findByText('Encrypted, level 3')).toBeTruthy();
    });

    it.each([['Save to Storage'], ['Save to Storage: Map']])(
      'warns before a copy is made with %s',
      async (button) => {
        const world = await openMailbox({ messages: [encrypted] });
        await openMessage('Supply run');
        await press(button);
        await screen.findByRole('button', { name: 'Save anyway' });

        expect(world.storage.items).toEqual([]);
      },
    );

    it.each([
      ['Save to Storage', 'Supply run'],
      ['Save to Storage: Map', 'Map'],
    ])('saves the copy of %s once the player confirms', async (button, name) => {
      const world = await openMailbox({ messages: [encrypted] });
      await openMessage('Supply run');
      await press(button);
      await press('Save anyway');

      await waitFor(() => expect(world.storage.items.map((item) => item.name)).toEqual([name]));
    });
  });

  it('notices by itself that a helper has approved', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    const world = await openMailbox();
    await writeDraft();
    await press(encryptAndSend);
    await screen.findByText('K7M2Q1');
    world.encryption.approveLast(2);
    await vi.advanceTimersByTimeAsync(encryptionCheckIntervalMs);

    expect(await screen.findByText(messageLevel)).toBeTruthy();
  });
});
