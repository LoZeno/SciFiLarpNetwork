import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, within } from 'storybook/test';
import { ContactsPage } from '../../src/contacts/ContactsPage';
import type { MessageKey } from '../../src/i18n/messages';
import { networkSelectionPath } from '../../src/networks/deviceNetworks';
import type { FakeContactsScenario, FakeNetwork } from '../fakeApi/FakeApiScenario';
import { contactsFeature, sampleContact } from '../fakeApi/fakeContacts';
import { playerStory, storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Contacts',
  component: ContactsPage,
} satisfies Meta<typeof ContactsPage>;

export default meta;
type Story = StoryObj<typeof meta>;

const publicNet: FakeNetwork = { code: 'public', name: 'Public Net' };

const stored = [
  sampleContact({
    notes:
      '## Debts\nOwes me **200 credits** since *spring*.\n- Pays in parts\n- Never in advance\n1. Ask twice\n2. Then call Zed',
  }),
  sampleContact({
    contactId: 'contact-zed',
    name: 'Zed',
    address: '#zed@medbay',
    notes: 'Fixes anything, asks nothing, and talks for hours about engines nobody else remembers.',
  }),
  sampleContact({
    contactId: 'contact-long',
    name: 'A contact with a very long name that fills the row',
    address: '#an-inbox-name-that-is-rather-long@a-network-code-that-is-long',
  }),
];

const manyContacts = Array.from({ length: 40 }, (_, index) =>
  sampleContact({
    contactId: `contact-${index}`,
    name: `Crew member ${index + 1}`,
    address: `#crew-${index + 1}@public`,
  }),
);

function at(contacts: FakeContactsScenario, hasInbox = true) {
  return playerStory({
    route: {
      path: `${networkSelectionPath}/:code/contacts`,
      isSignedInPage: true,
      url: `${networkSelectionPath}/${publicNet.code}/contacts`,
    },
    fakeApi: {
      device: [publicNet],
      session: {
        title: 'Captain',
        name: 'Kira',
        ...(hasInbox ? { inboxAddress: '#kira@public', features: [contactsFeature] } : {}),
      },
      contacts,
    },
  });
}

async function expectText(context: StoryContext, key: MessageKey) {
  await expect(
    await within(context.canvasElement).findByText(storyText(context, key)),
  ).toBeVisible();
}

async function press(context: StoryContext, key: MessageKey) {
  await userEvent.click(
    await within(context.canvasElement).findByRole('button', { name: storyText(context, key) }),
  );
}

async function field(context: StoryContext, key: MessageKey) {
  return within(context.canvasElement).findByLabelText(storyText(context, key), {
    selector: 'input, textarea',
  });
}

async function openVex(context: StoryContext) {
  await userEvent.click(await within(context.canvasElement).findByRole('button', { name: /^Vex/ }));
}

export const ListLoading: Story = {
  parameters: at({ pending: true }),
  play: (context) => expectText(context, 'common.loading'),
};

export const ListFailed: Story = {
  parameters: at({ interruptions: { GET: { status: 500, code: 'errors.requestFailed' } } }),
  play: (context) => expectText(context, 'errors.requestFailed'),
};

export const NoContacts: Story = {
  parameters: at({}),
  play: (context) => expectText(context, 'contacts.empty'),
};

export const NoInbox: Story = {
  parameters: at({}, false),
  play: (context) => expectText(context, 'errors.noSenderInbox'),
};

export const List: Story = {
  parameters: at({ stored }),
  play: async (context) => {
    await expect(await within(context.canvasElement).findByText('Zed')).toBeVisible();
  },
};

/** Only the list scrolls: Add contact stays in view, above the Navigation button. */
export const LongList: Story = {
  parameters: at({ stored: manyContacts }),
  play: async (context) => {
    const canvas = within(context.canvasElement);
    const add = await canvas.findByRole('button', { name: storyText(context, 'contacts.add') });
    const navigation = canvas.getByRole('button', {
      name: storyText(context, 'navigation.heading'),
    });
    await expect(add.getBoundingClientRect().bottom).toBeLessThanOrEqual(
      navigation.getBoundingClientRect().top,
    );
  },
};

export const SearchFindsOne: Story = {
  parameters: at({ stored }),
  play: async (context) => {
    await userEvent.type(await field(context, 'contacts.search'), 'engines');
    await expect(within(context.canvasElement).queryByText('Vex')).toBeNull();
  },
};

export const SearchFindsNothing: Story = {
  parameters: at({ stored }),
  play: async (context) => {
    await userEvent.type(await field(context, 'contacts.search'), 'quartermaster');
    await expectText(context, 'common.noResults');
  },
};

export const Details: Story = {
  parameters: at({ stored }),
  play: async (context) => {
    await openVex(context);
    await expect(
      await within(context.canvasElement).findByRole('heading', { name: 'Debts' }),
    ).toBeVisible();
  },
};

export const Adding: Story = {
  parameters: at({}),
  play: async (context) => {
    await press(context, 'contacts.add');
    await userEvent.type(await field(context, 'contacts.address'), 'vex');
    await expect(await field(context, 'contacts.address')).toHaveValue('#vex');
  },
};

export const InvalidName: Story = {
  parameters: at({}),
  play: async (context) => {
    await press(context, 'contacts.add');
    await press(context, 'common.save');
    await expectText(context, 'errors.invalidName');
  },
};

export const AddressAlreadyUsed: Story = {
  parameters: at({ stored }),
  play: async (context) => {
    await press(context, 'contacts.add');
    await userEvent.type(await field(context, 'contacts.name'), 'Vex');
    await userEvent.type(await field(context, 'contacts.address'), '#vex@public');
    await press(context, 'common.save');
    await expectText(context, 'errors.contactAlreadyExists');
  },
};

export const EditingWithPreview: Story = {
  parameters: at({ stored }),
  play: async (context) => {
    await openVex(context);
    await press(context, 'contacts.edit');
    await expect(await field(context, 'contacts.name')).toHaveValue('Vex');
    await expect(
      await within(context.canvasElement).findByText('200 credits', { selector: 'strong' }),
    ).toBeInTheDocument();
  },
};

export const ChangedOnAnotherDevice: Story = {
  parameters: at({ stored, changedOnceOpened: true }),
  play: async (context) => {
    await openVex(context);
    await press(context, 'contacts.edit');
    await userEvent.type(await field(context, 'contacts.name'), ' the trader');
    await press(context, 'common.save');
    await expectText(context, 'errors.changedOnAnotherDevice');
  },
};

export const AnswerLost: Story = {
  parameters: at({ stored, interruptions: { 'PUT /:id': 'answerLost' } }),
  play: async (context) => {
    await openVex(context);
    await press(context, 'contacts.edit');
    await press(context, 'common.save');
    await expectText(context, 'errors.requestFailed');
  },
};

export const ConfirmingRemoval: Story = {
  parameters: at({ stored }),
  play: async (context) => {
    await openVex(context);
    await press(context, 'contacts.remove');
    await expectText(context, 'contacts.removeConfirmation');
  },
};

export const RemovalRefused: Story = {
  parameters: at({ stored, changedOnceOpened: true }),
  play: async (context) => {
    await openVex(context);
    await press(context, 'contacts.remove');
    await press(context, 'contacts.remove');
    await expectText(context, 'errors.removalChangedOnAnotherDevice');
  },
};

export const Removed: Story = {
  parameters: at({ stored }),
  play: async (context) => {
    await openVex(context);
    await press(context, 'contacts.remove');
    await press(context, 'contacts.remove');
    await expectText(context, 'contacts.removed');
  },
};

export const UnsavedText: Story = {
  parameters: at({ stored }),
  play: async (context) => {
    await openVex(context);
    await press(context, 'contacts.edit');
    await userEvent.type(await field(context, 'contacts.name'), ' the trader');
    await userEvent.keyboard('{Escape}');
    await expectText(context, 'unsaved.question');
  },
};
