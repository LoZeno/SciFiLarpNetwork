import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, waitFor, within } from 'storybook/test';
import { DatapadsPage } from '../../src/datapads/DatapadsPage';
import type { MessageKey } from '../../src/i18n/messages';
import { networkSelectionPath } from '../../src/networks/deviceNetworks';
import { failure, type FakeDatapadsScenario, type FakeNetwork } from '../fakeApi/FakeApiScenario';
import {
  datapadFile,
  datapadFolder,
  datapadsFeature,
  itemQrCode,
  sampleDatapad,
  sampleQrCode,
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

function deleteLabel(context: StoryContext, name: string) {
  return storyText(context, 'datapadReader.deleteItem').replace('{0}', name);
}

async function openWith(context: StoryContext, code = 'LOG123') {
  await press(context, storyText(context, 'networkSignIn.typeCode'));
  await userEvent.type(
    await page(context).findByLabelText(storyText(context, 'datapads.accessCode')),
    code,
  );
  await press(context, storyText(context, 'datapadReader.open'));
}

/** Scanning the card first, typing its access code below. */
export const Choices: Story = {
  parameters: at(),
  play: async (context) => {
    await expectText(context, 'datapadReader.scan');
    await expectText(context, 'networkSignIn.typeCode');
  },
};

export const ScannerOpen: Story = {
  parameters: at(),
  play: async (context) => {
    await press(context, storyText(context, 'datapadReader.scan'));
    await expect(
      await page(context).findByRole('heading', { name: storyText(context, 'scanner.heading') }),
    ).toBeVisible();
  },
};

/** An item card, read by a scanner that types its QR code into the access code field. */
export const NotADatapad: Story = {
  parameters: at(),
  play: async (context) => {
    await openWith(context, itemQrCode);
    await expectText(context, 'errors.notADatapad');
  },
};

export const DeactivatedCard: Story = {
  parameters: at({ isCardActive: false }),
  play: async (context) => {
    await openWith(context, sampleQrCode);
    await expectText(context, 'errors.datapadNoLongerWorks');
  },
};

/** The scanner types the next code, and Enter, straight over the refused one. */
export const ScannerTypesAgainAfterAWrongCard: Story = {
  parameters: at(),
  play: async (context) => {
    await openWith(context, itemQrCode);
    await expectText(context, 'errors.notADatapad');
    await userEvent.keyboard(`${sampleQrCode}{Enter}`);
    await expect(await page(context).findByRole('button', { name: 'Reports' })).toBeVisible();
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

function middleOf(box: DOMRect) {
  return (box.top + box.bottom) / 2;
}

function textBox(element: Element) {
  const text = document.createRange();
  text.selectNodeContents(element.lastChild ?? element);
  return text.getBoundingClientRect();
}

/**
 * The word next to the lock sits on the same line as the name of the locked folder. The panel may still
 * be growing open, so the gaps are compared with the height of the text at that moment, not with pixels.
 */
export const LockedInLine: Story = {
  parameters: at(),
  play: async (context) => {
    await openWith(context);
    const name = await page(context).findByText('Vault');
    const lock = name.closest('li')!.querySelector('.lock-mark')!;
    const word = textBox(lock);
    await expect(Math.abs(word.top - textBox(name).top)).toBeLessThanOrEqual(word.height * 0.03);
  },
};

export const LockIconInLine: Story = {
  parameters: at(),
  play: async (context) => {
    await openWith(context);
    const name = await page(context).findByText('Vault');
    const lock = name.closest('li')!.querySelector('.lock-mark')!;
    const icon = lock.querySelector('svg')!.getBoundingClientRect();
    const word = textBox(lock);
    await expect(Math.abs(middleOf(icon) - middleOf(word))).toBeLessThanOrEqual(word.height * 0.1);
  },
};

/** A read-only datapad says so and offers no **Delete** (SPEC-66). */
export const ReadOnly: Story = {
  parameters: at(),
  play: async (context) => {
    await openWith(context);
    await expectText(context, 'datapadReader.readOnly');
  },
};

/** A read-write datapad has **Delete** on each open folder and in each open file. */
export const ReadWrite: Story = {
  parameters: at({ isReadWrite: true }),
  play: async (context) => {
    await openWith(context);
    await expect(
      await page(context).findByRole('button', { name: deleteLabel(context, 'Reports') }),
    ).toBeVisible();
  },
};

export const DeleteQuestion: Story = {
  parameters: at({ isReadWrite: true }),
  play: async (context) => {
    await openWith(context);
    await press(context, 'Reports');
    await press(context, 'Day one');
    await press(context, storyText(context, 'datapadReader.delete'));
    await expect(await page(context).findByRole('alert')).toBeVisible();
  },
};

export const DeletedFile: Story = {
  parameters: at({ isReadWrite: true }),
  play: async (context) => {
    await openWith(context);
    await press(context, 'Reports');
    await press(context, 'Day one');
    await press(context, storyText(context, 'datapadReader.delete'));
    await userEvent.click(
      await within(await page(context).findByRole('alert')).findByRole('button', {
        name: storyText(context, 'datapadReader.delete'),
      }),
    );
    await expectText(context, 'datapadReader.deleted');
  },
};

export const FolderNotEmpty: Story = {
  parameters: at({ isReadWrite: true }),
  play: async (context) => {
    await openWith(context);
    await press(context, deleteLabel(context, 'Reports'));
    await press(context, storyText(context, 'datapadReader.delete'));
    await expectText(context, 'errors.datapadFolderNotEmpty');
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

/** The first time a hacked file is read, its text decodes from scrambled signs (SPEC-37). */
export const HackedFileDecodes: Story = {
  parameters: at({}, { hacked: ['file-orders'] }),
  play: async (context) => {
    await openWith(context);
    await press(context, 'Sealed orders');
    if (navigator.userAgent.includes('jsdom')) {
      // jsdom animates nothing, so there the text shows at once.
      await expect(
        await page(context).findByRole('button', { name: storyText(context, 'common.close') }),
      ).toBeVisible();
      return;
    }
    const { body } = context.canvasElement.ownerDocument;
    await waitFor(() => expect(body.querySelector('.content-signs')).toBeVisible());
    await waitFor(() => expect(body.querySelector('.content-signs')).toBeNull(), {
      timeout: 5_000,
    });
  },
};

export const CopyOfAHackedFile: Story = {
  parameters: at({}, { hacked: ['file-orders'] }),
  play: async (context) => {
    await openWith(context);
    await press(context, 'Sealed orders');
    await press(context, storyText(context, 'storage.saveToStorage'));
    await expectText(context, 'encryption.copyAnyway');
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
