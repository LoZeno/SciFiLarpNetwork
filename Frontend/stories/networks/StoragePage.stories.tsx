import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, within } from 'storybook/test';
import type { MessageKey } from '../../src/i18n/messages';
import { networkSelectionPath } from '../../src/networks/deviceNetworks';
import { StoragePage } from '../../src/storage/StoragePage';
import type { FakeNetwork, FakeStorageScenario } from '../fakeApi/FakeApiScenario';
import { sampleFile, sampleFolder, storageFeature } from '../fakeApi/fakeStorage';
import { playerStory, storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Storage',
  component: StoragePage,
} satisfies Meta<typeof StoragePage>;

export default meta;
type Story = StoryObj<typeof meta>;

const publicNet: FakeNetwork = { code: 'public', name: 'Public Net' };

const stored = [
  sampleFolder(),
  sampleFolder({ itemId: 'folder-crew', name: 'Crew', createdAtUtc: '2026-05-02T09:00:00Z' }),
  sampleFolder({
    itemId: 'folder-old',
    parentFolderId: 'folder-notes',
    name: 'Old reports',
    createdAtUtc: '2026-04-20T09:00:00Z',
  }),
  sampleFile({ parentFolderId: 'folder-notes' }),
  sampleFile({
    itemId: 'file-supply',
    name: 'Supply run',
    body: '## Supply run\nMeet at the **dock** at *dawn*.\n\n![Dock map](media:m-1)',
    createdAtUtc: '2026-05-03T08:00:00Z',
    changedAtUtc: '2026-05-04T16:20:00Z',
  }),
  sampleFile({
    itemId: 'file-long',
    name: 'A file with a very long title that fills the whole row of the tree',
    createdAtUtc: '2026-04-01T08:00:00Z',
  }),
];

function at(storage: FakeStorageScenario) {
  return playerStory({
    route: {
      path: `${networkSelectionPath}/:code/storage`,
      isSignedInPage: true,
      url: `${networkSelectionPath}/${publicNet.code}/storage`,
    },
    fakeApi: {
      device: [publicNet],
      session: { title: 'Captain', name: 'Kira', features: [storageFeature] },
      storage,
    },
  });
}

async function expectText(context: StoryContext, key: MessageKey) {
  await expect(
    await within(context.canvasElement).findByText(storyText(context, key)),
  ).toBeVisible();
}

async function press(context: StoryContext, name: string | RegExp) {
  await userEvent.click(await within(context.canvasElement).findByRole('button', { name }));
}

async function field(context: StoryContext, key: MessageKey) {
  return within(context.canvasElement).findByLabelText(storyText(context, key), {
    selector: 'input, textarea',
  });
}

export const Empty: Story = {
  parameters: at({}),
  play: (context) => expectText(context, 'storage.empty'),
};

export const Tree: Story = {
  parameters: at({ stored }),
  play: async (context) => {
    await press(context, 'Notes');
    await expect(await within(context.canvasElement).findByText('Old reports')).toBeVisible();
  },
};

export const SortedByCreation: Story = {
  parameters: at({ stored }),
  play: (context) => press(context, storyText(context, 'storage.sortByCreated')),
};

export const SortedByLastChange: Story = {
  parameters: at({ stored }),
  play: (context) => press(context, storyText(context, 'storage.sortByChanged')),
};

export const File: Story = {
  parameters: at({ stored }),
  play: async (context) => {
    await press(context, 'Supply run');
    await expect(
      await within(context.canvasElement).findByRole('img', { name: 'Dock map' }),
    ).toBeVisible();
  },
};

export const NewFile: Story = {
  parameters: at({ stored }),
  play: async (context) => {
    await press(context, storyText(context, 'storage.addFile'));
    await userEvent.type(await field(context, 'storage.fileTitle'), 'Orders');
  },
};

export const FolderActions: Story = {
  parameters: at({ stored }),
  play: (context) => press(context, `${storyText(context, 'storage.folderActions')}: Crew`),
};

export const MoveFile: Story = {
  parameters: at({ stored }),
  play: async (context) => {
    await press(context, 'Supply run');
    await press(context, storyText(context, 'storage.moveFile'));
  },
};

export const RemoveFile: Story = {
  parameters: at({ stored }),
  play: async (context) => {
    await press(context, 'Supply run');
    await press(context, storyText(context, 'storage.removeFile'));
    await expectText(context, 'storage.removeFileConfirmation');
  },
};

/** The file changed on another device after it was opened: the typed text stays, with Reload. */
export const ChangedOnAnotherDevice: Story = {
  parameters: at({ stored, changedOnceOpened: true }),
  play: async (context) => {
    await press(context, 'Supply run');
    await press(context, storyText(context, 'storage.editFile'));
    await userEvent.type(await field(context, 'storage.fileTitle'), ' (mine)');
    await press(context, storyText(context, 'common.save'));
    await expectText(context, 'errors.changedOnAnotherDevice');
  },
};

export const MoveChangedOnAnotherDevice: Story = {
  parameters: at({ stored, changedOnceOpened: true }),
  play: async (context) => {
    await press(context, 'Supply run');
    await press(context, storyText(context, 'storage.moveFile'));
    await press(context, storyText(context, 'storage.move'));
    await expectText(context, 'errors.removalChangedOnAnotherDevice');
  },
};

export const Full: Story = {
  parameters: at({
    stored,
    interruptions: { 'POST /folders': { status: 409, code: 'errors.storageFull' } },
  }),
  play: async (context) => {
    await press(context, storyText(context, 'storage.addFolder'));
    await userEvent.type(await field(context, 'storage.folderName'), 'Plans');
    await press(context, storyText(context, 'common.save'));
    await expectText(context, 'errors.storageFull');
  },
};
