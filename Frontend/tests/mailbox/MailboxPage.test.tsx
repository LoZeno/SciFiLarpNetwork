import { act, cleanup, fireEvent, screen, within } from '@testing-library/react';
import { successNoticeDurationMs } from '../../src/hud/SuccessNotice';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { contactsFeature, sampleContact } from '../../stories/fakeApi/fakeContacts';
import { receivedMessage, sentMessage, type FakeMessage } from '../../stories/fakeApi/fakeMailbox';
import { sampleFile, storageFeature } from '../../stories/fakeApi/fakeStorage';
import {
  createWorld,
  follow,
  mailboxPagePath,
  openApp,
  openMailbox,
  openMessage,
  press,
  requestsTo,
  settle,
  texts,
  type,
  valueOf,
  writeDraft,
} from './openMailbox';

/** While `held` is a list, a place the player goes to waits there instead of reaching the address. */
const address = vi.hoisted((): { held: (() => void)[] | null } => ({ held: null }));

vi.mock('react-router-dom', async (importActual) => {
  const actual = await importActual<typeof import('react-router-dom')>();
  return {
    ...actual,
    useSearchParams: (): ReturnType<typeof actual.useSearchParams> => {
      const [search, setSearch] = actual.useSearchParams();
      return [
        search,
        (next, options) => {
          if (address.held !== null && options?.replace !== true) {
            address.held.push(() => setSearch(next, options));
          } else {
            setSearch(next, options);
          }
        },
      ];
    },
  };
});

const plans = { attachmentId: 'attachment-plans', title: 'Plans', body: '## Deck plans' };

function manyMessages(count: number): readonly FakeMessage[] {
  return Array.from({ length: count }, (_, index) =>
    receivedMessage({
      messageId: `message-${index + 1}`,
      title: `Report ${index + 1}`,
      sentAtUtc: new Date(Date.UTC(2026, 5, 1, 0, index)).toISOString(),
      isRead: true,
    }),
  );
}

/** Presses Hide on the message, then Hide in the question. */
async function confirmHide() {
  await press('Hide');
  await screen.findByText(
    'Hide this message? It disappears from this list, and this cannot be undone.',
  );
  fireEvent.click(
    within(screen.getAllByRole('dialog').at(-1)!).getByRole('button', { name: 'Hide' }),
  );
}

function rows(): readonly string[] {
  return within(screen.getByRole('list', { name: /Inbox|Sent/ }))
    .getAllByRole('link')
    .map((row) => row.textContent ?? '');
}

describe('Mailbox page (WEBFORM-33)', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
    address.held = null;
  });

  describe('views', () => {
    it.each([
      ['Inbox', 'No messages have arrived yet.'],
      ['Sent', 'You have not sent any messages yet.'],
    ])('says when %s is empty', async (view, text) => {
      await openMailbox();
      await follow(view);

      expect(await screen.findByText(text)).toBeDefined();
    });

    it('lists received messages newest first, with sender and unread mark', async () => {
      await openMailbox({
        messages: [
          receivedMessage({ messageId: 'old', title: 'Old news', isRead: true }),
          receivedMessage({
            messageId: 'new',
            title: 'Fresh news',
            sentAtUtc: '2026-06-02T09:30:00Z',
          }),
        ],
      });
      await screen.findByText('Fresh news');

      expect(rows().map((row) => row.split('From')[0])).toEqual(['UnreadFresh news', 'Old news']);
    });

    it('counts the unread messages beside Inbox', async () => {
      await openMailbox({ messages: [receivedMessage()] });

      expect(await screen.findByRole('link', { name: 'Inbox · 1 unread' })).toBeDefined();
    });

    it('shows the recipients in the Sent view', async () => {
      await openMailbox({ messages: [sentMessage()] });
      await follow('Sent');

      expect(await screen.findByText('To: #zed@public')).toBeDefined();
    });

    it('shows 20 messages a page', async () => {
      await openMailbox({ messages: manyMessages(21) });
      await screen.findByText('Report 21');

      expect(rows()).toHaveLength(20);
    });

    it('goes to the next page', async () => {
      await openMailbox({ messages: manyMessages(21) });
      await follow('Next page');

      expect(await screen.findByText('Page 2 of 2')).toBeDefined();
    });

    it('shows the oldest message on the last page', async () => {
      await openMailbox({ messages: manyMessages(21) });
      await follow('Next page');
      await screen.findByText('Page 2 of 2');

      expect(rows().map((row) => row.split('From')[0])).toEqual(['Report 1']);
    });

    it('goes back to the previous page', async () => {
      await openMailbox({
        messages: manyMessages(21),
        path: `${mailboxPagePath}?view=inbox&page=2`,
      });
      await follow('Previous page');

      expect(await screen.findByText('Page 1 of 2')).toBeDefined();
    });

    it('is in the Navigation pane', async () => {
      await openMailbox();
      fireEvent.click(screen.getByRole('button', { name: 'Navigation' }));
      const pane = screen.getByRole('navigation', { name: 'Navigation' });

      expect(within(pane).getByRole('link', { name: 'Messages' })).toBeDefined();
    });
  });

  describe('a received message', () => {
    it('shows its sender, time and formatted text', async () => {
      await openMailbox({ messages: [receivedMessage({ body: '## Orders\nMeet at dawn.' })] });
      await openMessage('Supply run');
      const shown = screen.getByRole('dialog', { name: 'Messages' });

      expect(
        [
          within(shown).queryByText('From: #vex@public'),
          within(shown).queryByRole('heading', { name: 'Orders' }),
          shown.querySelector('time')?.getAttribute('dateTime'),
        ].map((part) => (part === null || part === undefined ? 'missing' : 'shown')),
      ).toEqual(['shown', 'shown', 'shown']);
    });

    it('lists its attachments with their formatted text', async () => {
      await openMailbox({ messages: [receivedMessage({ attachments: [plans] })] });
      await openMessage('Supply run');

      expect(await screen.findByRole('heading', { name: 'Deck plans' })).toBeDefined();
    });

    it('never shows its other recipients', async () => {
      await openMailbox({ messages: [receivedMessage({ recipientAddresses: ['#zed@public'] })] });
      await openMessage('Supply run');

      expect(screen.queryByText(/#zed@public/)).toBeNull();
    });

    it('is marked read when opened', async () => {
      const world = await openMailbox({ messages: [receivedMessage()] });
      await openMessage('Supply run');
      await settle();

      expect(world.mailbox.messages[0]?.isRead).toBe(true);
    });

    it('marks it read without a request id', async () => {
      const world = await openMailbox({ messages: [receivedMessage()] });
      await openMessage('Supply run');
      await settle();

      expect(requestsTo(world, 'POST', /\/read$/).map(({ body }) => body)).toEqual([{}]);
    });

    it('takes it out of the unread count once opened', async () => {
      await openMailbox({ messages: [receivedMessage()] });
      await openMessage('Supply run');
      await settle();
      await press('Close');

      expect(await screen.findByRole('link', { name: 'Inbox' })).toBeDefined();
    });

    it('opens again after a reload, with its view and page', async () => {
      const world = createWorld({ messages: manyMessages(21) });
      openApp(world, `${mailboxPagePath}?view=inbox&page=2`);
      await openMessage('Report 1');
      const address = `${world.location().pathname}${world.location().search}`;
      cleanup();
      openApp(world, address);

      expect(
        await Promise.all([
          screen.findByRole('heading', { name: 'Report 1' }),
          screen.findByText('Page 2 of 2'),
        ]),
      ).toHaveLength(2);
    });

    it('closes when the player closes it', async () => {
      await openMailbox({ messages: [receivedMessage()] });
      await openMessage('Supply run');
      await press('Close');
      await settle();

      expect(screen.queryByRole('dialog')).toBeNull();
    });
  });

  describe('hiding', () => {
    it('asks first', async () => {
      await openMailbox({ messages: [receivedMessage()] });
      await openMessage('Supply run');
      await press('Hide');

      expect(
        await screen.findByText(
          'Hide this message? It disappears from this list, and this cannot be undone.',
        ),
      ).toBeDefined();
    });

    it('keeps the message when cancelled', async () => {
      const world = await openMailbox({ messages: [receivedMessage()] });
      await openMessage('Supply run');
      await press('Hide');
      await press('Cancel');
      await settle();

      expect(requestsTo(world, 'POST', /\/hidden$/)).toHaveLength(0);
    });

    it.each([
      [/^Inbox/, receivedMessage()],
      ['Sent', sentMessage({ title: 'Supply run' })],
    ])('takes the message out of %s', async (view, message) => {
      await openMailbox({ messages: [message] });
      await follow(view);
      await openMessage('Supply run');
      await confirmHide();

      expect(await screen.findByText('The message was hidden.')).toBeDefined();
    });

    describe('the only message on the last page', () => {
      async function hideTheLastPagesOnlyMessage() {
        const world = createWorld({ messages: manyMessages(21) });
        openApp(world, `${mailboxPagePath}?view=inbox&page=2`);
        await openMessage('Report 1');
        await confirmHide();
        await screen.findByText('Report 21');
        return world;
      }

      it('shows the page before it', async () => {
        await hideTheLastPagesOnlyMessage();

        expect(rows()).toHaveLength(20);
      });

      it('puts that page in the address', async () => {
        const world = await hideTheLastPagesOnlyMessage();

        expect(new URLSearchParams(world.location().search).get('page')).toBe('1');
      });

      it('still says the message was hidden', async () => {
        await hideTheLastPagesOnlyMessage();

        expect(await screen.findByText('The message was hidden.')).toBeDefined();
      });

      it('stays hidden, and says so, when the list is read before the address changes', async () => {
        const world = createWorld({ messages: manyMessages(21) });
        openApp(world, `${mailboxPagePath}?view=inbox&page=2`);
        await openMessage('Report 1');
        const held: (() => void)[] = [];
        address.held = held;
        await confirmHide();
        await vi.waitFor(() => expect(held).toHaveLength(1));
        await settle();
        address.held = null;
        act(() => held.forEach((change) => change()));
        await screen.findByText('Report 21');
        await settle();

        expect({
          address: world.location().search,
          notice: screen.queryByText('The message was hidden.') !== null,
        }).toEqual({ address: '?view=inbox&page=1', notice: true });
      });
    });

    it('opens the last page there is when the address names one past the end', async () => {
      await openMailbox({
        messages: manyMessages(3),
        path: `${mailboxPagePath}?view=inbox&page=4`,
      });

      expect(await screen.findByText('Report 3')).toBeDefined();
    });

    it('says why hiding failed', async () => {
      const world = await openMailbox({ messages: [receivedMessage()] });
      world.mailbox.interrupt('POST /inbox/:id/hidden', { status: 404, code: 'errors.notFound' });
      await openMessage('Supply run');
      await confirmHide();

      expect(
        await screen.findByText('The requested information could not be found.'),
      ).toBeDefined();
    });

    it('does not repeat a hide that never arrived when the player does something else', async () => {
      const world = await openMailbox({ messages: [receivedMessage()] });
      world.mailbox.interrupt('POST /inbox/:id/hidden', 'requestLost');
      await openMessage('Supply run');
      await confirmHide();
      await screen.findByText('The request could not be completed.');
      await press('Cancel');
      await press('Save to Storage');
      await screen.findByText('A copy was saved at the top of your Storage.');

      expect(requestsTo(world, 'POST', /\/hidden$/)).toHaveLength(1);
    });
  });

  describe('a late answer', () => {
    const second = receivedMessage({
      messageId: 'message-second',
      title: 'Second report',
      sentAtUtc: '2026-06-02T09:30:00Z',
    });

    /** Hides Supply run with its answer held, then lets the player go to `path`. */
    async function hideThenGo(path: string) {
      const world = await openMailbox({ messages: [receivedMessage(), second] });
      const release = world.mailbox.holdAnswer('POST /inbox/:id/hidden');
      await openMessage('Supply run');
      await confirmHide();
      await settle();
      world.navigate(path);
      await settle();
      await act(async () => release());
      await settle();
      return world;
    }

    it('to Hide leaves another message open', async () => {
      const world = await hideThenGo(`${mailboxPagePath}?view=inbox&page=1&message=message-second`);

      expect(new URLSearchParams(world.location().search).get('message')).toBe('message-second');
    });

    it('to Hide leaves the Sent view in place', async () => {
      const world = await hideThenGo(`${mailboxPagePath}?view=sent&page=1`);

      expect(new URLSearchParams(world.location().search).get('view')).toBe('sent');
    });

    it('to Hide leaves another page in place', async () => {
      const world = await hideThenGo('/networks/public/contacts');

      expect(world.location().pathname).toBe('/networks/public/contacts');
    });

    it('to Add to contacts leaves the form for another sender open', async () => {
      const world = await openMailbox({ messages: [receivedMessage(), second] });
      const release = world.contacts.holdAnswer('POST /from-messages');
      await openMessage('Supply run');
      await press('Add to contacts');
      await screen.findByLabelText('Name', { selector: 'input' });
      fireEvent.click(
        within(screen.getAllByRole('dialog').at(-1)!).getByRole('button', { name: 'Save' }),
      );
      await settle();
      fireEvent.keyDown(document.body, { key: 'Escape' });
      await settle();
      world.navigate(`${mailboxPagePath}?view=inbox&page=1&message=message-second`);
      await screen.findByRole('heading', { name: 'Second report' });
      await press('Add to contacts');
      await screen.findByLabelText('Name', { selector: 'input' });
      type('Notes', 'Met at the dock.');
      await act(async () => release());
      await settle();

      expect(await valueOf('Notes')).toBe('Met at the dock.');
    });
  });

  describe('Save to Storage', () => {
    afterEach(() => {
      vi.useRealTimers();
    });

    it('closes the saved notice by itself after a while', async () => {
      vi.useFakeTimers({ shouldAdvanceTime: true });
      await openMailbox({ messages: [receivedMessage()] });
      await openMessage('Supply run');
      await press('Save to Storage');
      await screen.findByText('A copy was saved at the top of your Storage.');
      await act(async () => {
        await vi.advanceTimersByTimeAsync(successNoticeDurationMs);
      });

      expect(screen.queryByText('A copy was saved at the top of your Storage.')).toBeNull();
    });

    it('keeps a failed save on screen', async () => {
      vi.useFakeTimers({ shouldAdvanceTime: true });
      const world = await openMailbox({ messages: [receivedMessage()] });
      world.mailbox.interrupt('POST /inbox/:id/saved-copies', 'requestLost');
      await openMessage('Supply run');
      await press('Save to Storage');
      await screen.findByText('The request could not be completed.');
      await act(async () => {
        await vi.advanceTimersByTimeAsync(successNoticeDurationMs);
      });

      expect(screen.getByText('The request could not be completed.')).toBeDefined();
    });

    it('copies the message to the top of the Storage', async () => {
      const world = await openMailbox({ messages: [receivedMessage()] });
      await openMessage('Supply run');
      await press('Save to Storage');
      await screen.findByText('A copy was saved at the top of your Storage.');

      expect(world.storage.items.map(({ name, parentFolderId }) => [name, parentFolderId])).toEqual(
        [['Supply run', null]],
      );
    });

    it('copies an attachment', async () => {
      const world = await openMailbox({ messages: [receivedMessage({ attachments: [plans] })] });
      await openMessage('Supply run');
      await press('Save to Storage: Plans');
      await screen.findByText('A copy was saved at the top of your Storage.');

      expect(world.storage.items.map(({ body }) => body)).toEqual(['## Deck plans']);
    });

    it('makes a second copy when saved again after an answered save', async () => {
      const world = await openMailbox({ messages: [receivedMessage()] });
      await openMessage('Supply run');
      await press('Save to Storage');
      await screen.findByText('A copy was saved at the top of your Storage.');
      await press('Save to Storage');
      await settle();
      await screen.findByText('A copy was saved at the top of your Storage.');

      expect(world.storage.items.map(({ name }) => name).sort()).toEqual([
        'Supply run',
        'Supply run (2)',
      ]);
    });

    it('copies once when saved again after a lost answer', async () => {
      const world = await openMailbox({ messages: [receivedMessage()] });
      world.mailbox.interrupt('POST /inbox/:id/saved-copies', 'answerLost');
      await openMessage('Supply run');
      await press('Save to Storage');
      await screen.findByText('The request could not be completed.');
      await press('Save to Storage');
      await screen.findByText('A copy was saved at the top of your Storage.');

      expect(world.storage.items).toHaveLength(1);
    });

    it('settles a lost copy through the Storage before another one', async () => {
      const world = await openMailbox({ messages: [receivedMessage({ attachments: [plans] })] });
      world.mailbox.interrupt('POST /inbox/:id/saved-copies', 'requestLost');
      await openMessage('Supply run');
      await press('Save to Storage');
      await screen.findByText('The request could not be completed.');
      await press('Save to Storage: Plans');
      await screen.findByText('A copy was saved at the top of your Storage.');

      expect(
        requestsTo(world, 'POST', /storage\/closed-requests$/).map(
          ({ body }) => (body as { action: string }).action,
        ),
      ).toEqual(['copy']);
    });
  });

  describe('after the first Storage read failed', () => {
    it('reads it again for the next preview', async () => {
      const world = createWorld();
      world.storage.interrupt('GET', 'requestLost');
      openApp(world);
      await screen.findByRole('button', { name: texts.write });
      await writeDraft({ body: 'Pier four.' });

      expect(
        await screen.findByText('Pier four.', { selector: '.content-preview span' }),
      ).toBeDefined();
    });
  });

  describe('Add to contacts', () => {
    async function openSenderForm(
      contacts = [sampleContact({ contactId: 'c-zed', name: 'Zed', address: '#zed@public' })],
    ) {
      const world = await openMailbox({ messages: [receivedMessage()], contacts });
      await openMessage('Supply run');
      await press('Add to contacts');
      await screen.findByLabelText('Name', { selector: 'input' });
      return world;
    }

    it('fills in the inbox name as the name', async () => {
      await openSenderForm();

      expect(screen.getByLabelText<HTMLInputElement>('Name', { selector: 'input' }).value).toBe(
        'vex',
      );
    });

    it('shows the sender address', async () => {
      await openSenderForm();

      expect(screen.getByText('Address: #vex@public')).toBeDefined();
    });

    it('adds a contact that follows the sender', async () => {
      const world = await openSenderForm([]);
      type('Name', 'Vex the trader');
      await press('Save');
      await screen.findByText('The sender was added to your contacts.');

      expect(world.contacts.contacts.map(({ name, linkVersion }) => [name, linkVersion])).toEqual([
        ['Vex the trader', 1],
      ]);
    });

    it('confirms the add inside the open message', async () => {
      await openSenderForm([]);
      await press('Save');
      await screen.findByText('The sender was added to your contacts.');

      expect(
        within(screen.getByRole('dialog', { name: 'Messages' })).getByText(
          'The sender was added to your contacts.',
        ),
      ).toBeDefined();
    });

    it('confirms the link inside the open message', async () => {
      await openSenderForm([sampleContact({ name: 'Old Vex' })]);
      await press('Save');
      await press('Link to this sender');
      await screen.findByText('Your contact now follows this sender.');

      expect(
        within(screen.getByRole('dialog', { name: 'Messages' })).getByText(
          'Your contact now follows this sender.',
        ),
      ).toBeDefined();
    });

    it('sends the message, never an address', async () => {
      const world = await openSenderForm([]);
      await press('Save');
      await screen.findByText('The sender was added to your contacts.');

      expect(Object.keys(requestsTo(world, 'POST', /from-messages$/)[0]?.body as object)).toEqual([
        'messageId',
        'name',
        'notes',
        'requestId',
      ]);
    });

    it('offers to link a contact added by hand with that address', async () => {
      await openSenderForm([sampleContact({ name: 'Old Vex' })]);
      await press('Save');

      expect(await screen.findByRole('button', { name: 'Link to this sender' })).toBeDefined();
    });

    it('links that contact, keeping its name', async () => {
      const world = await openSenderForm([sampleContact({ name: 'Old Vex' })]);
      await press('Save');
      await press('Link to this sender');
      await screen.findByText('Your contact now follows this sender.');

      expect(world.contacts.contacts.map(({ name, linkVersion }) => [name, linkVersion])).toEqual([
        ['Old Vex', 1],
      ]);
    });

    it('says so when a linked contact already has that sender', async () => {
      await openSenderForm([sampleContact({ linkVersion: 1 })]);
      await press('Save');

      expect(await screen.findByText('This address is already in your contacts.')).toBeDefined();
    });

    describe('after a lost answer', () => {
      it('saves a changed name as a change of the contact the add made', async () => {
        const world = await openSenderForm([]);
        world.contacts.interrupt('POST /from-messages', 'answerLost');
        await press('Save');
        await screen.findByText('The request could not be completed.');
        type('Name', 'Vex the trader');
        await press('Save');
        await screen.findByText('The sender was added to your contacts.');

        expect(world.contacts.contacts.map(({ name, linkVersion }) => [name, linkVersion])).toEqual(
          [['Vex the trader', 1]],
        );
      });

      it('keeps the offer to link', async () => {
        const world = await openSenderForm([sampleContact({ name: 'Old Vex' })]);
        await press('Save');
        world.contacts.interrupt('POST /:id/link', 'answerLost');
        await press('Link to this sender');
        await screen.findByText('The request could not be completed.');

        expect(screen.getByRole('button', { name: 'Link to this sender' })).toBeDefined();
      });

      it('finishes a link that was saved', async () => {
        const world = await openSenderForm([sampleContact({ name: 'Old Vex' })]);
        await press('Save');
        world.contacts.interrupt('POST /:id/link', 'answerLost');
        await press('Link to this sender');
        await screen.findByText('The request could not be completed.');
        await press('Link to this sender');
        await screen.findByText('Your contact now follows this sender.');

        expect(world.contacts.contacts.map(({ name, linkVersion }) => [name, linkVersion])).toEqual(
          [['Old Vex', 1]],
        );
      });
    });
  });

  describe('without an open inbox', () => {
    it('says so when the feature is not offered', async () => {
      const world = createWorld({ features: [contactsFeature, storageFeature] });
      openApp(world);

      expect(await screen.findByText(texts.noInbox)).toBeDefined();
    });

    it('says so when the inbox was closed during the session', async () => {
      const world = await openMailbox();
      await settle();
      const closed = { status: 409, code: 'errors.noSenderInbox' };
      world.mailbox.interrupt('GET', closed).interrupt('GET', closed);
      world.live.signalInboxChanged();

      expect(await screen.findByText(texts.noInbox)).toBeDefined();
    });

    it('says so when a save to Storage is refused for it', async () => {
      const world = await openMailbox({ messages: [receivedMessage()] });
      world.mailbox.interrupt('POST /inbox/:id/saved-copies', {
        status: 409,
        code: 'errors.noSenderInbox',
      });
      await openMessage('Supply run');
      await press('Save to Storage');

      expect(await screen.findByText(texts.noInbox)).toBeDefined();
    });

    it('keeps the draft when a send is refused for it', async () => {
      const world = await openMailbox({ files: [sampleFile()] });
      await press(texts.write);
      type('Title', 'Status');
      world.mailbox.interrupt('POST /sent', { status: 409, code: 'errors.noSenderInbox' });
      await press('Send');
      await screen.findByText(texts.noInbox);

      expect(screen.getByLabelText<HTMLInputElement>('Title').value).toBe('Status');
    });
  });
});
