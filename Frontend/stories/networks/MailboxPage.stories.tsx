import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, waitFor, within } from 'storybook/test';
import type { MessageKey } from '../../src/i18n/messages';
import { MailboxPage } from '../../src/mailbox/MailboxPage';
import { networkSelectionPath } from '../../src/networks/deviceNetworks';
import {
  failure,
  type FakeEncryptionScenario,
  type FakeMailboxScenario,
  type FakeNetwork,
} from '../fakeApi/FakeApiScenario';
import { contactsFeature, sampleContact, type FakeContact } from '../fakeApi/fakeContacts';
import {
  mailboxFeature,
  receivedMessage,
  sentMessage,
  type FakeMessage,
} from '../fakeApi/fakeMailbox';
import { sampleFile, storageFeature, type FakeStorageItem } from '../fakeApi/fakeStorage';
import { playerStory, storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Mailbox',
  component: MailboxPage,
} satisfies Meta<typeof MailboxPage>;

export default meta;
type Story = StoryObj<typeof meta>;

const publicNet: FakeNetwork = { code: 'public', name: 'Public Net' };

const supplyRun = receivedMessage({
  body: '## Plan\nMeet at the **dock** at dawn.\n- Bring the crates\n- Come *alone*',
  attachments: [
    { attachmentId: 'attachment-map', title: 'Dock map', body: 'Pier **7**, behind the cranes.' },
  ],
});

const inbox: readonly FakeMessage[] = [
  supplyRun,
  receivedMessage({
    messageId: 'message-old',
    title: 'Old news with a title long enough to fill the whole row of the list',
    senderAddress: '#an-inbox-name-that-is-rather-long@a-network-code-that-is-long',
    senderInboxName: 'an-inbox-name-that-is-rather-long',
    sentAtUtc: '2026-05-20T18:00:00Z',
    isRead: true,
  }),
];

const sent: readonly FakeMessage[] = [
  sentMessage(),
  sentMessage({
    messageId: 'message-sent-many',
    title: 'Crew call',
    recipientAddresses: ['#zed@public', '#vex@public', '#ori@medbay'],
    sentAtUtc: '2026-05-28T07:15:00Z',
  }),
];

const manyMessages = Array.from({ length: 45 }, (_, index) =>
  receivedMessage({
    messageId: `message-${index}`,
    title: `Report ${index + 1}`,
    sentAtUtc: new Date(Date.UTC(2026, 4, 1, 8, index)).toISOString(),
    isRead: index % 3 !== 0,
  }),
);

const linkedZed: FakeContact = sampleContact({
  contactId: 'contact-zed',
  name: 'Zed',
  address: '#zed@public',
  linkVersion: 3,
});

/** Vex added by hand, at the address the Supply run came from. */
const handVex: FakeContact = sampleContact();

interface Place {
  readonly mailbox?: FakeMailboxScenario;
  readonly contacts?: readonly FakeContact[];
  readonly files?: readonly FakeStorageItem[];
  readonly encryption?: FakeEncryptionScenario;
  readonly search?: string;
  readonly hasInbox?: boolean;
}

function at({
  mailbox = {},
  contacts = [],
  files = [],
  encryption = {},
  search = '',
  hasInbox = true,
}: Place) {
  return playerStory({
    route: {
      path: `${networkSelectionPath}/:code/mailbox`,
      isSignedInPage: true,
      url: `${networkSelectionPath}/${publicNet.code}/mailbox`,
      search,
    },
    fakeApi: {
      device: [publicNet],
      session: {
        title: 'Captain',
        name: 'Kira',
        ...(hasInbox
          ? {
              inboxAddress: '#kira@public',
              features: [mailboxFeature, contactsFeature, storageFeature],
            }
          : {}),
      },
      mailbox,
      contacts: { stored: contacts },
      storage: { stored: files },
      encryption,
    },
  });
}

const openSupplyRun = `?view=inbox&page=1&message=${supplyRun.messageId}`;

/** The whole document, since the message, the compose panel and their pickers open in front of the page. */
function page(context: StoryContext) {
  return within(context.canvasElement.ownerDocument.body);
}

/** Looks the text up on every try: the first live signal reads the page again, which draws the same text anew. */
async function expectText(context: StoryContext, key: MessageKey) {
  await waitFor(() => expect(page(context).getByText(storyText(context, key))).toBeVisible());
}

async function press(context: StoryContext, key: MessageKey) {
  await userEvent.click(
    await page(context).findByRole('button', { name: storyText(context, key) }),
  );
}

async function field(context: StoryContext, label: string) {
  return page(context).findByLabelText(label, {
    selector: 'input, textarea, [contenteditable]',
  });
}

/** Opens a new message and types a whole draft to one address. */
async function writeDraft(context: StoryContext, to = '#zed@public') {
  await press(context, 'mailbox.write');
  await userEvent.type(
    await field(context, storyText(context, 'mailbox.recipientAddress').replace('{0}', '1')),
    to,
  );
  await userEvent.type(await field(context, storyText(context, 'messages.title')), 'Status');
  await userEvent.type(await field(context, storyText(context, 'messages.body')), 'All quiet.');
}

async function chooseContact(context: StoryContext, name: string) {
  await press(context, 'mailbox.chooseContact');
  const picker = await page(context).findByRole('dialog', {
    name: storyText(context, 'mailbox.chooseContact'),
  });
  await userEvent.click(
    await within(picker).findByRole('button', { name: new RegExp(`^${name}`) }),
  );
}

async function attachFile(context: StoryContext, title: string) {
  await press(context, 'mailbox.attachFile');
  const picker = await page(context).findByRole('dialog', {
    name: storyText(context, 'mailbox.chooseFile'),
  });
  await userEvent.click(await within(picker).findByRole('button', { name: title }));
}

export const Loading: Story = {
  parameters: at({ mailbox: { pending: true } }),
  play: (context) => expectText(context, 'common.loading'),
};

export const Failed: Story = {
  parameters: at({ mailbox: { failure: failure(500, 'errors.requestFailed') } }),
  play: (context) => expectText(context, 'errors.requestFailed'),
};

export const NoInbox: Story = {
  parameters: at({ hasInbox: false }),
  play: (context) => expectText(context, 'errors.noSenderInbox'),
};

export const EmptyInbox: Story = {
  parameters: at({}),
  play: (context) => expectText(context, 'mailbox.emptyInbox'),
};

export const EmptySent: Story = {
  parameters: at({ search: '?view=sent&page=1' }),
  play: (context) => expectText(context, 'mailbox.emptySent'),
};

export const Inbox: Story = {
  parameters: at({ mailbox: { messages: inbox } }),
  play: async (context) => {
    await expect(
      await page(context).findByRole('link', {
        name: storyText(context, 'mailbox.inboxUnread').replace('{0}', '1'),
      }),
    ).toBeVisible();
  },
};

/** Only the list scrolls; the pages links stay below it. */
export const LongInbox: Story = {
  parameters: at({ mailbox: { messages: manyMessages } }),
  play: (context) =>
    expect(
      page(context).findByText(
        storyText(context, 'mailbox.pageOf').replace('{0}', '1').replace('{1}', '3'),
      ),
    ).resolves.toBeVisible(),
};

export const LastPage: Story = {
  parameters: at({ mailbox: { messages: manyMessages }, search: '?view=inbox&page=3' }),
  play: async (context) => {
    await expect(await page(context).findByText('Report 1')).toBeVisible();
  },
};

export const Sent: Story = {
  parameters: at({ mailbox: { messages: sent }, search: '?view=sent&page=1' }),
  play: async (context) => {
    await expect(await page(context).findByText('Crew call')).toBeVisible();
  },
};

export const OpenMessage: Story = {
  parameters: at({ mailbox: { messages: inbox }, search: openSupplyRun }),
  play: async (context) => {
    await expect(await page(context).findByText('7', { selector: 'strong' })).toBeVisible();
  },
};

export const OpenSentMessage: Story = {
  parameters: at({
    mailbox: { messages: sent },
    search: '?view=sent&page=1&message=message-sent-many',
  }),
  play: async (context) => {
    await expect(
      await page(context).findByRole('heading', {
        name: 'Crew call',
      }),
    ).toBeVisible();
  },
};

export const HideQuestion: Story = {
  parameters: at({ mailbox: { messages: inbox }, search: openSupplyRun }),
  play: async (context) => {
    await press(context, 'mailbox.hide');
    await expectText(context, 'mailbox.hideConfirmation');
  },
};

export const SavedToStorage: Story = {
  parameters: at({ mailbox: { messages: inbox }, search: openSupplyRun }),
  play: async (context) => {
    await press(context, 'storage.saveToStorage');
    await expectText(context, 'storage.savedToStorage');
  },
};

export const AddingToContacts: Story = {
  parameters: at({ mailbox: { messages: inbox }, search: openSupplyRun }),
  play: async (context) => {
    await press(context, 'mailbox.addToContacts');
    await expect(await field(context, storyText(context, 'contacts.name'))).toHaveValue('vex');
  },
};

export const LinkOffer: Story = {
  parameters: at({ mailbox: { messages: inbox }, contacts: [handVex], search: openSupplyRun }),
  play: async (context) => {
    await press(context, 'mailbox.addToContacts');
    await press(context, 'common.save');
    await expectText(context, 'errors.contactCanBeLinked');
  },
};

export const Composing: Story = {
  parameters: at({ contacts: [linkedZed], files: [sampleFile()] }),
  play: async (context) => {
    await writeDraft(context);
    await chooseContact(context, 'Zed');
    await attachFile(context, 'Memo');
    await expect(
      await page(context).findByRole('button', {
        name: `${storyText(context, 'mailbox.removeAttachment')}: Memo`,
      }),
    ).toBeVisible();
  },
};

export const Replying: Story = {
  parameters: at({ mailbox: { messages: inbox }, search: openSupplyRun }),
  play: async (context) => {
    await press(context, 'mailbox.reply');
    await expect(await field(context, storyText(context, 'messages.title'))).toHaveValue(
      'Re: Supply run',
    );
  },
};

export const ReplyOverDraft: Story = {
  parameters: at({ mailbox: { messages: inbox } }),
  play: async (context) => {
    await writeDraft(context);
    await press(context, 'common.close');
    await userEvent.click(await page(context).findByRole('link', { name: /Supply run/ }));
    await press(context, 'mailbox.reply');
    await expectText(context, 'mailbox.replaceDraft');
  },
};

export const MessageSent: Story = {
  parameters: at({}),
  play: async (context) => {
    await writeDraft(context);
    await press(context, 'mailbox.send');
    await expectText(context, 'mailbox.messageSent');
  },
};

export const InvalidAddress: Story = {
  parameters: at({}),
  play: async (context) => {
    await writeDraft(context, '#zed');
    await press(context, 'mailbox.send');
    await expectText(context, 'mailbox.checkAddress');
  },
};

export const ContactChanged: Story = {
  parameters: at({
    contacts: [linkedZed],
    mailbox: {
      interruptions: {
        'POST /sent': {
          status: 409,
          code: 'errors.contactNotFound',
          errors: { contactIds: ['contact-zed'] },
        },
      },
    },
  }),
  play: async (context) => {
    await press(context, 'mailbox.write');
    await chooseContact(context, 'Zed');
    await userEvent.type(await field(context, storyText(context, 'messages.title')), 'Status');
    await press(context, 'mailbox.send');
    await expectText(context, 'mailbox.contactChanged');
  },
};

export const FileMissing: Story = {
  parameters: at({
    files: [sampleFile()],
    mailbox: {
      interruptions: {
        'POST /sent': {
          status: 409,
          code: 'errors.attachmentNotFound',
          errors: { fileIds: ['file-memo'] },
        },
      },
    },
  }),
  play: async (context) => {
    await writeDraft(context);
    await attachFile(context, 'Memo');
    await press(context, 'mailbox.send');
    await expectText(context, 'mailbox.fileMissing');
  },
};

export const AlreadySent: Story = {
  parameters: at({ mailbox: { interruptions: { 'POST /sent': 'answerLost' } } }),
  play: async (context) => {
    await writeDraft(context);
    await press(context, 'mailbox.send');
    await expectText(context, 'errors.requestFailed');
    await press(context, 'mailbox.send');
    await expectText(context, 'mailbox.alreadySent');
  },
};

/** The code a helper needs, which the sender may also approve on this device. */
export const EncryptionCode: Story = {
  parameters: at({ encryption: { canApproveOwn: true } }),
  play: async (context) => {
    await writeDraft(context);
    await press(context, 'encryption.encryptAndSend');
    await expectText(context, 'encryption.askHelper');
  },
};

export const EncryptionBelowAttachment: Story = {
  parameters: at({
    files: [sampleFile({ encryptionLevel: 3 })],
    encryption: { helperLevel: 2 },
  }),
  play: async (context) => {
    await writeDraft(context);
    await press(context, 'mailbox.attachFile');
    await userEvent.click(await page(context).findByRole('button', { name: /^Memo/ }));
    await press(context, 'encryption.encryptAndSend');
    await expectText(context, 'encryption.attachmentsAbove');
  },
};

export const SendingProtectedFile: Story = {
  parameters: at({ files: [sampleFile({ encryptionLevel: 3 })] }),
  play: async (context) => {
    await writeDraft(context);
    await press(context, 'mailbox.attachFile');
    await userEvent.click(await page(context).findByRole('button', { name: /^Memo/ }));
    await press(context, 'mailbox.send');
    await expectText(context, 'encryption.attachmentsAbove');
  },
};

export const SavingEncryptedMessage: Story = {
  parameters: at({
    mailbox: { messages: [{ ...supplyRun, encryptionLevel: 3 }] },
    search: openSupplyRun,
  }),
  play: async (context) => {
    await press(context, 'storage.saveToStorage');
    await expectText(context, 'encryption.copyAnyway');
  },
};

export const NotProtected: Story = {
  parameters: at({ mailbox: { messages: [supplyRun] } }),
  play: (context) => expectText(context, 'encryption.notProtectedHelp'),
};

export const Protected: Story = {
  parameters: at({ mailbox: { messages: [supplyRun], protectionLevel: 3 } }),
  play: async (context) => {
    const mark = storyText(context, 'encryption.lockLevel').replace('{0}', '3');
    await waitFor(() => expect(page(context).getByText(mark)).toBeVisible());
  },
};

export const EncryptingTheInbox: Story = {
  parameters: at({ mailbox: { messages: [supplyRun] }, encryption: { helperLevel: 2 } }),
  play: async (context) => {
    const encrypt = `${storyText(context, 'encryption.encrypt')}: ${storyText(context, 'encryption.inbox')}`;
    await userEvent.click(await page(context).findByRole('button', { name: encrypt }));
    await expectText(context, 'encryption.confirm');
  },
};
