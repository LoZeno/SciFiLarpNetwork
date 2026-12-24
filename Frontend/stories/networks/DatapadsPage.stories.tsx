import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, within } from 'storybook/test';
import { DatapadsPage } from '../../src/datapads/DatapadsPage';
import type { MessageKey } from '../../src/i18n/messages';
import { networkSelectionPath } from '../../src/networks/deviceNetworks';
import { failure, type FakeDatapadsScenario, type FakeNetwork } from '../fakeApi/FakeApiScenario';
import {
  datapadFile,
  datapadFolder,
  datapadsFeature,
  sampleDatapad,
  type FakeDatapad,
} from '../fakeApi/fakeDatapads';
import { storageFeature } from '../fakeApi/fakeStorage';
import { playerStory, storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Datapads',
  component: DatapadsPage,
} satisfies Meta<typeof DatapadsPage>;

export default meta;
type Story = StoryObj<typeof meta>;

const publicNet: FakeNetwork = { code: 'public', name: 'Public Net' };

const items = [
  datapadFolder(),
  datapadFolder({ itemId: 'folder-vault', name: 'Vault', isLocked: true }),
  datapadFile({
    parentFolderId: 'folder-reports',
    body: '## Day one\nThe engine is **cold**.\n\n![Engine room](media:m-1)',
  }),
  datapadFile({
    itemId: 'file-orders',
    name: 'Sealed orders',
    createdAtUtc: '2026-05-02T07:00:00Z',
    isLocked: true,
  }),
  datapadFile({
    itemId: 'file-long',
    name: 'A record with a very long title that fills the whole row of the tree',
    createdAtUtc: '2026-04-01T08:00:00Z',
  }),
];

function at(datapad: Partial<FakeDatapad> = {}, scenario: FakeDatapadsScenario = {}) {
  return playerStory({
    route: {
      path: `${networkSelectionPath}/:code/datapads`,
      isSignedInPage: true,
      url: `${networkSelectionPath}/${publicNet.code}/datapads`,
    },
    fakeApi: {
      device: [publicNet],
      session: { title: 'Captain', name: 'Kira', features: [storageFeature, datapadsFeature] },
      datapads: { stored: [sampleDatapad({ items, ...datapad })], ...scenario },
    },
  });
}

/** The whole document, since a file opens in front of the page. */
function page(context: StoryContext) {
  return within(context.canvasElement.ownerDocument.body);
}

async function expectText(context: StoryContext, key: MessageKey) {
  await expect(await page(context).findByText(storyText(context, key))).toBeVisible();
}

async function press(context: StoryContext, name: string) {
  await userEvent.click(await page(context).findByRole('button', { name }));
}

async function openWith(context: StoryContext, code = 'LOG123') {
  await press(context, storyText(context, 'networkSignIn.typeCode'));
  await userEvent.type(
    await page(context).findByLabelText(storyText(context, 'datapads.accessCode')),
    code,
  );
  await press(context, storyText(context, 'datapadReader.open'));
}

export const AccessCode: Story = {
  parameters: at(),
  play: async (context) => {
    const button = await page(context).findByRole('button', {
      name: storyText(context, 'networkSignIn.typeCode'),
    });
    await expect(button).toBeVisible();
  },
};

export const WrongCode: Story = {
  parameters: at(),
  play: async (context) => {
    await openWith(context, 'NOTHERE');
    await expectText(context, 'errors.codeNotRecognized');
  },
};

export const TooManyWrongCodes: Story = {
  parameters: at(
    {},
    { interruptions: { 'POST /openings': failure(429, 'errors.tooManyAccessCodeAttempts') } },
  ),
  play: async (context) => {
    await openWith(context);
    await expectText(context, 'errors.tooManyAccessCodeAttempts');
  },
};

/** A folder that opens, a locked folder and a locked file. */
export const Opened: Story = {
  parameters: at(),
  play: async (context) => {
    await openWith(context);
    await press(context, 'Reports');
    await expect(await page(context).findByRole('button', { name: 'Day one' })).toBeVisible();
  },
};

export const Protected: Story = {
  parameters: at({ isProtected: true }),
  play: async (context) => {
    await openWith(context);
    await expectText(context, 'datapadReader.protected');
  },
};

export const Empty: Story = {
  parameters: at({ items: [] }),
  play: async (context) => {
    await openWith(context);
    await expectText(context, 'datapadReader.empty');
  },
};

export const SavedFile: Story = {
  parameters: at(),
  play: async (context) => {
    await openWith(context);
    await press(context, 'Reports');
    await press(context, 'Day one');
    await press(context, storyText(context, 'storage.saveToStorage'));
    await expectText(context, 'storage.savedToStorage');
  },
};

export const NoLongerWorks: Story = {
  parameters: at(
    {},
    {
      interruptions: { 'GET /openings/:id/files/:id': failure(410, 'errors.datapadNoLongerWorks') },
    },
  ),
  play: async (context) => {
    await openWith(context);
    await press(context, 'Reports');
    await press(context, 'Day one');
    await expectText(context, 'errors.datapadNoLongerWorks');
  },
};
