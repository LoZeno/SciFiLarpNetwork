import { act, cleanup, fireEvent, screen, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { sampleContact, type FakeContact } from '../../stories/fakeApi/fakeContacts';
import { receivedMessage } from '../../stories/fakeApi/fakeMailbox';
import { sampleFile } from '../../stories/fakeApi/fakeStorage';
import { successNoticeDurationMs } from '../../src/hud/SuccessNotice';
import {
  follow,
  openMailbox,
  openMessage,
  press,
  settle,
  requestsTo,
  sends,
  sentTitles,
  texts,
  type,
  valueOf,
  writeDraft,
  type MailboxWorld,
} from './openMailbox';

const linkedZed: FakeContact = sampleContact({
  contactId: 'contact-zed',
  name: 'Zed',
  address: '#zed@public',
  linkVersion: 3,
});
const handVex: FakeContact = sampleContact();

async function reply(title = 'Supply run') {
  const world = await openMailbox({ messages: [receivedMessage({ title })] });
  await openMessage(title);
  await press('Reply');
  await screen.findByRole('heading', { name: 'Reply to message' });
  type('Text', 'On my way.');
  return world;
}

async function chooseContact(name: string) {
  await press('Choose contact');
  const picker = await screen.findByRole('dialog', { name: 'Choose contact' });
  fireEvent.click(await within(picker).findByRole('button', { name: new RegExp(`^${name}`) }));
}

async function attachFile(title: string) {
  await press('Attach file');
  const picker = await screen.findByRole('dialog', { name: 'Choose a file' });
  fireEvent.click(await within(picker).findByRole('button', { name: title }));
  await screen.findByRole('button', { name: `Remove attachment: ${title}` });
}

async function sendAndWait(text = 'Your message was sent.') {
  await press('Send');
  await screen.findByText(text);
}

describe('Writing a message (WEBFORM-33)', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
  });

  describe('compose', () => {
    it('sends the typed message', async () => {
      const world = await openMailbox();
      await writeDraft({ title: 'Status' });
      await sendAndWait();

      expect(sentTitles(world)).toEqual(['Status']);
    });

    it('sends typed addresses as typed', async () => {
      const world = await openMailbox();
      await writeDraft({ to: 'zed@public' });
      await sendAndWait();

      expect(sends(world)[0]?.addresses).toEqual(['#zed@public']);
    });

    it('sends to more than one address', async () => {
      const world = await openMailbox();
      await writeDraft();
      await press('Add recipient');
      type('Address 2', '#vex@public');
      await sendAndWait();

      expect(sends(world)[0]?.addresses).toEqual(['#zed@public', '#vex@public']);
    });

    it('marks an address the server refused', async () => {
      await openMailbox();
      await writeDraft({ to: '#zed' });
      await press('Send');
      await screen.findByText('Write each address as #account@network, without spaces.');

      expect(screen.getByLabelText('Address 1').getAttribute('aria-invalid')).toBe('true');
    });

    it('says which address to check', async () => {
      await openMailbox();
      await writeDraft({ to: '#zed' });
      await press('Send');

      expect(await screen.findByText('Check this address.')).toBeDefined();
    });

    it('sends the attached files', async () => {
      const world = await openMailbox({ files: [sampleFile()] });
      await writeDraft();
      await attachFile('Memo');
      await sendAndWait();

      expect(sends(world)[0]?.attachmentFileIds).toEqual(['file-memo']);
    });

    it('attaches at most 5 files', async () => {
      const files = Array.from({ length: 6 }, (_, index) =>
        sampleFile({ itemId: `file-${index}`, name: `File ${index}` }),
      );
      await openMailbox({ files });
      await writeDraft();
      for (let index = 0; index < 5; index++) {
        await attachFile(`File ${index}`);
      }

      expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Attach file' }).disabled).toBe(
        true,
      );
    });

    it('marks a file that was removed before the send, and keeps the draft', async () => {
      const world = await openMailbox({ files: [sampleFile()] });
      await writeDraft({ title: 'Plans' });
      await attachFile('Memo');
      world.storage.changeElsewhere(() => []);
      await press('Send');
      await screen.findByText('An attached file no longer exists. Remove it and send again.');

      expect(
        [screen.queryByText('This file no longer exists.'), await valueOf('Title')].map(String),
      ).toEqual(['[object HTMLParagraphElement]', 'Plans']);
    });

    it('cannot attach a folder', async () => {
      await openMailbox({
        files: [{ ...sampleFile(), kind: 'folder', itemId: 'folder-1', name: 'Notes' }],
      });
      await writeDraft();
      await press('Attach file');
      const picker = await screen.findByRole('dialog', { name: 'Choose a file' });
      fireEvent.click(await within(picker).findByRole('button', { name: /Notes/ }));

      expect(screen.queryByRole('button', { name: /Remove attachment/ })).toBeNull();
    });
  });

  describe('the sent notice', () => {
    afterEach(() => {
      vi.useRealTimers();
    });

    it('closes by itself after a while', async () => {
      vi.useFakeTimers({ shouldAdvanceTime: true });
      await openMailbox();
      await writeDraft({ title: 'Status' });
      await sendAndWait();
      await act(async () => {
        await vi.advanceTimersByTimeAsync(successNoticeDurationMs);
      });

      expect(screen.queryByText('Your message was sent.')).toBeNull();
    });

    it('closes when the player opens the Sent view', async () => {
      await openMailbox();
      await writeDraft({ title: 'Status' });
      await sendAndWait();
      await follow('Sent');
      await screen.findByRole('link', { name: /Status/ });

      expect(screen.queryByText('Your message was sent.')).toBeNull();
    });

    it('closes when the player opens a message', async () => {
      await openMailbox({ messages: [receivedMessage({ title: 'Supply run' })] });
      await writeDraft({ title: 'Status' });
      await sendAndWait();
      await openMessage('Supply run');

      expect(screen.queryByText('Your message was sent.')).toBeNull();
    });

    it('does not come back when the player closes the message', async () => {
      await openMailbox({ messages: [receivedMessage({ title: 'Supply run' })] });
      await writeDraft({ title: 'Status' });
      await sendAndWait();
      await openMessage('Supply run');
      await press('Close');
      await settle();

      expect(screen.queryByText('Your message was sent.')).toBeNull();
    });
  });

  describe('picked contacts', () => {
    it('sends a contact that follows an inbox as the contact, with its link version', async () => {
      const world = await openMailbox({ contacts: [linkedZed] });
      await press(texts.write);
      await chooseContact('Zed');
      type('Title', 'Status');
      type('Text', 'All quiet.');
      await sendAndWait();

      expect([sends(world)[0]?.contacts, sends(world)[0]?.addresses]).toEqual([
        [{ contactId: 'contact-zed', linkVersion: 3 }],
        undefined,
      ]);
    });

    it('sends a contact added by hand as its address', async () => {
      const world = await openMailbox({ contacts: [handVex] });
      await press(texts.write);
      await chooseContact('Vex');
      type('Title', 'Status');
      type('Text', 'All quiet.');
      await sendAndWait();

      expect([sends(world)[0]?.addresses, sends(world)[0]?.contacts]).toEqual([
        ['#vex@public'],
        undefined,
      ]);
    });

    it('marks a contact that changed before the send, and keeps the draft', async () => {
      const world = await openMailbox({ contacts: [linkedZed] });
      await press(texts.write);
      await chooseContact('Zed');
      type('Title', 'Status');
      type('Text', 'All quiet.');
      world.contacts.changeElsewhere(() => [{ ...linkedZed, linkVersion: 4 }]);
      await press('Send');
      await screen.findByText(
        'A chosen contact has changed or no longer exists. Remove it and choose again.',
      );

      expect(
        [
          screen.queryByText('This contact has changed or no longer exists.'),
          await valueOf('Title'),
        ].map(String),
      ).toEqual(['[object HTMLParagraphElement]', 'Status']);
    });

    it('sends to the contact as it is now once chosen again', async () => {
      const world = await openMailbox({ contacts: [linkedZed] });
      await press(texts.write);
      await chooseContact('Zed');
      type('Title', 'Status');
      type('Text', 'All quiet.');
      world.contacts.changeElsewhere(() => [{ ...linkedZed, linkVersion: 4 }]);
      await press('Send');
      await screen.findByText('This contact has changed or no longer exists.');
      await chooseContact('Zed');
      await sendAndWait();

      expect(sends(world).at(-1)?.contacts).toEqual([{ contactId: 'contact-zed', linkVersion: 4 }]);
    });
  });

  describe('reply', () => {
    it('fills in the sender', async () => {
      await reply();

      expect(await valueOf('Address 1')).toBe('#vex@public');
    });

    it.each([
      ['Supply run', 'Re: Supply run'],
      ['Re: Supply run', 'Re: Supply run'],
      ['RE: Supply run', 'RE: Supply run'],
      ['re:Supply run', 're:Supply run'],
    ])('fills in the title of %s as %s', async (title, expected) => {
      await reply(title);

      expect(await valueOf('Title')).toBe(expected);
    });

    it('cuts a long title to 128 characters', async () => {
      await reply('x'.repeat(128));

      expect(await valueOf('Title')).toBe(`Re: ${'x'.repeat(124)}`);
    });

    it('sends no address for a sender it did not edit', async () => {
      const world = await reply();
      await sendAndWait();

      expect([sends(world)[0]?.toReplySender, sends(world)[0]?.addresses]).toEqual([
        true,
        undefined,
      ]);
    });

    it('confirms the reply inside the message it answers', async () => {
      await reply();
      await sendAndWait();

      expect(
        within(screen.getByRole('dialog', { name: 'Messages' })).getByText(
          'Your message was sent.',
        ),
      ).toBeDefined();
    });

    it('names the answered message', async () => {
      const world = await reply();
      await sendAndWait();

      expect(sends(world)[0]?.replyToMessageId).toBe('message-supply');
    });

    it('sends an edited recipient as typed', async () => {
      const world = await reply();
      type('Address 1', '#vex2@public');
      await sendAndWait();

      expect([sends(world)[0]?.toReplySender, sends(world)[0]?.addresses]).toEqual([
        false,
        ['#vex2@public'],
      ]);
    });

    it('lets the title be edited', async () => {
      const world = await reply();
      type('Title', 'About the run');
      await sendAndWait();

      expect(sentTitles(world)).toEqual(['About the run']);
    });

    it('does not ask before it takes the place of a reply the player did not change', async () => {
      await openMailbox({ messages: [receivedMessage()] });
      await openMessage('Supply run');
      await press('Reply');
      await screen.findByRole('heading', { name: 'Reply to message' });
      await press('Close');
      await settle();
      await press('Reply');
      await screen.findByRole('heading', { name: 'Reply to message' });

      expect(
        screen.queryByText('You have an unsent message. Discard it and write the reply?'),
      ).toBeNull();
    });

    it('asks before it takes the place of a reply whose title was changed', async () => {
      await openMailbox({ messages: [receivedMessage()] });
      await openMessage('Supply run');
      await press('Reply');
      type('Title', 'About the run');
      await press('Close');
      await settle();
      await press('Reply');

      expect(
        await screen.findByText('You have an unsent message. Discard it and write the reply?'),
      ).toBeDefined();
    });

    it('asks before it takes the place of an unsent message', async () => {
      await openMailbox({ messages: [receivedMessage()] });
      await writeDraft();
      await press('Close');
      await openMessage('Supply run');
      await press('Reply');

      expect(
        await screen.findByText('You have an unsent message. Discard it and write the reply?'),
      ).toBeDefined();
    });
  });

  describe('after a send with no answer', () => {
    const changes: readonly [string, (world: MailboxWorld) => void][] = [
      ['an unchanged draft', () => undefined],
      ['a changed text', () => type('Text', 'Changed my mind.')],
      [
        'an edited attached file',
        (world) =>
          world.storage.changeElsewhere((items) =>
            items.map((item) => ({ ...item, body: 'Edited', version: item.version + 1 })),
          ),
      ],
      [
        'an edited contact address',
        (world) =>
          world.contacts.changeElsewhere((contacts) =>
            contacts.map(({ linkVersion: _link, ...contact }) => ({
              ...contact,
              address: '#zed2@public',
            })),
          ),
      ],
    ];

    /** A draft to a linked contact with an attached file, whose first send lost its answer or never arrived. */
    async function loseSend(loss: 'answerLost' | 'requestLost') {
      const world = await openMailbox({ contacts: [linkedZed], files: [sampleFile()] });
      world.mailbox.interrupt('POST /sent', loss);
      await press(texts.write);
      await chooseContact('Zed');
      type('Title', 'Status');
      type('Text', 'All quiet.');
      await attachFile('Memo');
      await press('Send');
      await screen.findByText('The request could not be completed.');
      return world;
    }

    it.each(changes)('asks when the first one had been sent, with %s', async (_change, change) => {
      const world = await loseSend('answerLost');
      change(world);
      await press('Send');

      expect(await screen.findByText(texts.alreadySent)).toBeDefined();
    });

    it.each(changes)(
      'sends nothing more before the player decides, with %s',
      async (_change, change) => {
        const world = await loseSend('answerLost');
        change(world);
        await press('Send');
        await screen.findByText(texts.alreadySent);

        expect(sentTitles(world)).toHaveLength(1);
      },
    );

    it('closes the first request before anything else', async () => {
      const world = await loseSend('answerLost');
      await press('Send');
      await screen.findByText(texts.alreadySent);

      expect(
        requestsTo(world, 'POST', /mailbox\/closed-requests$/).map(({ body }) => ({
          ...(body as object),
          requestId: 'id',
        })),
      ).toEqual([{ requestId: 'id', action: 'send' }]);
    });

    it('sends this one too when the player says so', async () => {
      const world = await loseSend('answerLost');
      type('Text', 'And one more thing.');
      await press('Send');
      await screen.findByText(texts.alreadySent);
      await press('Send this one too');
      await screen.findByText('Your message was sent.');

      expect(world.mailbox.messages.map(({ body }) => body)).toEqual([
        'All quiet.',
        'And one more thing.',
      ]);
    });

    it('drops the draft when the player says no', async () => {
      await loseSend('answerLost');
      await press('Send');
      await screen.findByText(texts.alreadySent);
      await press('Discard message');

      expect(await screen.findByRole('button', { name: texts.write })).toBeDefined();
    });

    it.each([
      [changes[0]!, ['All quiet.', 'Meet at the **dock**.']],
      [changes[1]!, ['Changed my mind.', 'Meet at the **dock**.']],
      [changes[2]!, ['All quiet.', 'Edited']],
    ] as const)(
      'sends the draft once, as it is now, when the first one never arrived, with %s',
      async ([, change], sent) => {
        const world = await loseSend('requestLost');
        change(world);
        await sendAndWait();

        expect(
          world.mailbox.messages.map(({ body, attachments }) => [body, attachments[0]?.body]),
        ).toEqual([sent]);
      },
    );

    it('refuses the draft to a contact whose address was edited, until it is chosen again', async () => {
      const world = await loseSend('requestLost');
      changes[3]![1](world);
      await press('Send');

      expect(
        await screen.findByText('This contact has changed or no longer exists.'),
      ).toBeDefined();
    });

    it('sends to the edited contact once it is chosen again', async () => {
      const world = await loseSend('requestLost');
      changes[3]![1](world);
      await press('Send');
      await screen.findByText('This contact has changed or no longer exists.');
      await chooseContact('Zed');
      await sendAndWait();

      expect(world.mailbox.messages.map(({ recipientAddresses }) => recipientAddresses)).toEqual([
        ['#zed2@public'],
      ]);
    });

    it('sends nothing when closing the first request gets no answer either', async () => {
      const world = await loseSend('requestLost');
      world.mailbox.interrupt('POST /closed-requests', 'requestLost');
      await press('Send');
      await screen.findByText('The request could not be completed.');

      expect(sends(world)).toHaveLength(1);
    });

    it('tries closing again on the next Send', async () => {
      const world = await loseSend('answerLost');
      world.mailbox.interrupt('POST /closed-requests', 'requestLost');
      await press('Send');
      await screen.findByText('The request could not be completed.');
      await press('Send');

      expect(await screen.findByText(texts.alreadySent)).toBeDefined();
    });
  });
});
