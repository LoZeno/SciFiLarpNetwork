import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, within } from 'storybook/test';
import type { MessageKey } from '../../src/i18n/messages';
import { networkSelectionPath } from '../../src/networks/deviceNetworks';
import { StoragePage } from '../../src/storage/StoragePage';
import type {
  FakeEncryptionScenario,
  FakeNetwork,
  FakeStorageScenario,
} from '../fakeApi/FakeApiScenario';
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

const encrypted = [
  sampleFolder({ encryptionLevel: 2 }),
  sampleFile({ parentFolderId: 'folder-notes', encryptionLevel: 3 }),
];

function at(storage: FakeStorageScenario, encryption: FakeEncryptionScenario = {}) {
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
      encryption,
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

/** Opens the encryption of a file, whose pop-over is in front of the page. */
async function encryptFile(context: StoryContext, name: string) {
  await press(context, name);
  await press(context, storyText(context, 'encryption.encrypt'));
}

function inFront(context: StoryContext) {
  return within(context.canvasElement.ownerDocument.body);
}

export const NotProtected: Story = {
  parameters: at({ stored }),
  play: (context) => expectText(context, 'encryption.notProtectedHelp'),
};

export const Protected: Story = {
  parameters: at({ stored, protectionLevel: 3 }),
  play: async (context) => {
    const mark = storyText(context, 'encryption.lockLevel').replace('{0}', '3');
    await expect(await within(context.canvasElement).findByText(mark)).toBeVisible();
  },
};

export const EncryptingTheStorage: Story = {
  parameters: at({ stored }, { helperLevel: 2 }),
  play: async (context) => {
    const encrypt = `${storyText(context, 'encryption.encrypt')}: ${storyText(context, 'encryption.storage')}`;
    await press(context, encrypt);
    await expect(
      await inFront(context).findByRole('button', {
        name: storyText(context, 'encryption.confirm'),
      }),
    ).toBeVisible();
  },
};

export const EncryptedItems: Story = {
  parameters: at({ stored: encrypted }),
  play: async (context) => {
    await press(context, 'Notes');
    const mark = storyText(context, 'encryption.lockLevel').replace('{0}', '3');
    await expect(await within(context.canvasElement).findByText(mark)).toBeInTheDocument();
  },
};

export const EncryptionCode: Story = {
  parameters: at({ stored }, { canApproveOwn: true }),
  play: async (context) => {
    await encryptFile(context, 'Supply run');
    await expect(await inFront(context).findByText('K7M2Q1')).toBeVisible();
  },
};

export const EncryptionRaisesLevel: Story = {
  parameters: at({ stored }, { helperLevel: 2 }),
  play: async (context) => {
    await encryptFile(context, 'Supply run');
    await expect(
      await inFront(context).findByRole('button', {
        name: storyText(context, 'encryption.confirm'),
      }),
    ).toBeVisible();
  },
};

export const EncryptionLowersLevel: Story = {
  parameters: at({ stored: encrypted }, { helperLevel: 2 }),
  play: async (context) => {
    await press(context, 'Notes');
    await encryptFile(context, 'Memo');
    await expect(
      await inFront(context).findByRole('button', {
        name: storyText(context, 'encryption.confirmAnyway'),
      }),
    ).toBeVisible();
  },
};

/** Closes the pop-over in front of the file, once its code shows. */
async function closeEncryption(context: StoryContext) {
  await inFront(context).findByText('K7M2Q1');
  const popOver = (await inFront(context).findAllByRole('dialog')).at(-1)!;
  await userEvent.click(
    within(popOver).getByRole('button', { name: storyText(context, 'common.close') }),
  );
}

/** A helper has opened the request, so closing its pop-over only hides it (SPEC-73). */
export const EncryptionInProgress: Story = {
  parameters: at({ stored }, { helperStarts: true }),
  play: async (context) => {
    await encryptFile(context, 'Supply run');
    await closeEncryption(context);
    await expect(
      await inFront(context).findByText(storyText(context, 'encryption.inProgress')),
    ).toBeVisible();
  },
};

export const StoppingAnEncryption: Story = {
  parameters: at({ stored }, { helperStarts: true }),
  play: async (context) => {
    await encryptFile(context, 'Supply run');
    await closeEncryption(context);
    await press(context, `${storyText(context, 'encryption.cancel')}: Supply run`);
    await expect(
      await inFront(context).findByText(storyText(context, 'encryption.stopQuestion')),
    ).toBeVisible();
  },
};

export const StorageEncryptionInProgress: Story = {
  parameters: at({ stored }, { helperStarts: true }),
  play: async (context) => {
    const encrypt = `${storyText(context, 'encryption.encrypt')}: ${storyText(context, 'encryption.storage')}`;
    await press(context, encrypt);
    await closeEncryption(context);
    await expect(
      await inFront(context).findByText(storyText(context, 'encryption.inProgress')),
    ).toBeVisible();
  },
};

export const EncryptionRanOut: Story = {
  parameters: at({ stored }, { helperStarts: true, runsOut: true }),
  play: async (context) => {
    await encryptFile(context, 'Supply run');
    await closeEncryption(context);
    await expect(
      await inFront(context).findByText(storyText(context, 'encryption.ranOut')),
    ).toBeVisible();
  },
};

export const StorageEncryptionRanOut: Story = {
  parameters: at({ stored }, { helperStarts: true, runsOut: true }),
  play: async (context) => {
    const encrypt = `${storyText(context, 'encryption.encrypt')}: ${storyText(context, 'encryption.storage')}`;
    await press(context, encrypt);
    await closeEncryption(context);
    await expect(
      await inFront(context).findByText(storyText(context, 'encryption.ranOut')),
    ).toBeVisible();
  },
};

/** The first answer already says that the code has expired. */
export const EncryptionCodeExpired: Story = {
  parameters: at(
    { stored },
    { interruptions: { 'GET /encryption-requests/:id': { status: 404, code: 'errors.notFound' } } },
  ),
  play: async (context) => {
    await encryptFile(context, 'Supply run');
    await expect(
      await inFront(context).findByRole(
        'button',
        { name: storyText(context, 'encryption.newCode') },
        { timeout: 10_000 },
      ),
    ).toBeVisible();
  },
};

const lockedFolder = [sampleFolder({ encryptionLevel: 2 }), sampleFile()];

async function moveIntoLockedFolder(context: StoryContext) {
  await press(context, 'Memo');
  await moveOpenFileIntoLockedFolder(context);
}

async function moveOpenFileIntoLockedFolder(context: StoryContext) {
  await press(context, storyText(context, 'storage.moveFile'));
  await userEvent.selectOptions(await inFront(context).findByRole('combobox'), 'folder-notes');
  await press(context, storyText(context, 'storage.move'));
}

/** A file enters an encrypted folder only after the game is played again (SPEC-73). */
export const MoveNeedsEncryption: Story = {
  parameters: at({ stored: lockedFolder }),
  play: async (context) => {
    await moveIntoLockedFolder(context);
    await expect(
      await inFront(context).findByRole('button', {
        name: storyText(context, 'encryption.encryptAndMove'),
      }),
    ).toBeVisible();
  },
};

/** An item has one request at a time, so this one would stop the game of a helper (SPEC-73). */
export const MoveStopsAnEncryption: Story = {
  parameters: at({ stored: lockedFolder }, { helperStarts: true }),
  play: async (context) => {
    await encryptFile(context, 'Memo');
    await closeEncryption(context);
    await moveOpenFileIntoLockedFolder(context);
    await expect(
      await inFront(context).findByText(storyText(context, 'encryption.moveStopsOther')),
    ).toBeVisible();
  },
};

export const ConfirmingAMove: Story = {
  parameters: at({ stored: lockedFolder }, { helperLevel: 2 }),
  play: async (context) => {
    await moveIntoLockedFolder(context);
    await press(context, storyText(context, 'encryption.encryptAndMove'));
    await expect(
      await inFront(context).findByRole('button', {
        name: storyText(context, 'encryption.confirmMove'),
      }),
    ).toBeVisible();
  },
};

/** A new file for an encrypted folder is saved at the top first, so its text is never lost (SPEC-73). */
export const NewFileForAnEncryptedFolder: Story = {
  parameters: at({ stored: lockedFolder }),
  play: async (context) => {
    await press(context, storyText(context, 'storage.addFile'));
    const form = within(await inFront(context).findByRole('dialog'));
    await userEvent.type(form.getByLabelText(storyText(context, 'storage.fileTitle')), 'Plans');
    await userEvent.selectOptions(form.getByRole('combobox'), 'folder-notes');
    await userEvent.type(
      form.getByLabelText(storyText(context, 'storage.body'), { selector: 'textarea' }),
      'At dawn.',
    );
    await press(context, storyText(context, 'common.save'));
    await expect(await inFront(context).findByText('K7M2Q1')).toBeVisible();
  },
};

export const MoveLowersProtection: Story = {
  parameters: at({
    stored: [sampleFolder({ encryptionLevel: 2 }), sampleFile({ parentFolderId: 'folder-notes' })],
  }),
  play: async (context) => {
    await press(context, 'Notes');
    await press(context, 'Memo');
    await press(context, storyText(context, 'storage.moveFile'));
    await userEvent.selectOptions(await inFront(context).findByRole('combobox'), '');
    await press(context, storyText(context, 'storage.move'));
    await expect(
      await inFront(context).findByRole('button', {
        name: storyText(context, 'encryption.moveAnyway'),
      }),
    ).toBeVisible();
  },
};
