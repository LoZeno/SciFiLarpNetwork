import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, within } from 'storybook/test';
import { ComputerPage } from '../../src/computer/ComputerPage';
import type { FakeApiScenario } from '../fakeApi/FakeApiScenario';
import { failure } from '../fakeApi/FakeApiScenario';
import {
  datapadFile,
  datapadFolder,
  datapadsFeature,
  sampleDatapad,
  type FakeDatapad,
} from '../fakeApi/fakeDatapads';
import { computerFeature } from '../fakeApi/fakeEncryption';
import { expectText, identifyCardStory, press } from '../support/identifyCardStory';
import { playEncryptionMinigame } from '../support/playEncryptionMinigame';
import { storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Computer/Encrypt a datapad',
  component: ComputerPage,
} satisfies Meta<typeof ComputerPage>;

export default meta;
type Story = StoryObj<typeof meta>;

const datapadName = "Captain's log";

const items = [
  datapadFolder(),
  datapadFolder({ itemId: 'folder-vault', name: 'Vault', isLocked: true, level: 4 }),
  datapadFile({ itemId: 'file-orders', name: 'Standing orders' }),
  datapadFile(),
];

/** A character of level 3, with a minigame of half a second for each level. */
function at(
  datapad: Partial<FakeDatapad> = {},
  interruptions: NonNullable<FakeApiScenario['datapads']>['interruptions'] = {},
) {
  return identifyCardStory('computer', [datapadsFeature, computerFeature], {
    encryption: {
      skills: ['cybersecurity'],
      level: 3,
      maxKeystrokesPerSecond: 8,
      encryptionSecondsPerLevel: 0.5,
    },
    datapads: {
      stored: [sampleDatapad({ items, isReadWrite: true, ...datapad })],
      interruptions,
    },
  });
}

function page(context: StoryContext) {
  return within(context.canvasElement.ownerDocument.body);
}

async function openDatapad(context: StoryContext) {
  await press(context, 'networkSignIn.typeCode');
  await userEvent.type(
    await page(context).findByLabelText(storyText(context, 'datapads.accessCode')),
    'LOG123',
  );
  await press(context, 'datapadReader.open');
  await page(context).findByRole('heading', { name: datapadName });
}

async function choose(context: StoryContext, name: string) {
  await openDatapad(context);
  await userEvent.click(
    await page(context).findByRole('button', {
      name: storyText(context, 'computer.encryptItem').replace('{0}', name),
    }),
  );
}

async function encrypt(context: StoryContext) {
  await choose(context, 'Day one');
  await userEvent.selectOptions(
    await page(context).findByLabelText(storyText(context, 'computer.newLevel')),
    '1',
  );
  await press(context, 'computer.start');
  await playEncryptionMinigame(context);
}

export const Ready: Story = {
  parameters: at(),
  play: (context) => expectText(context, 'computer.encryptDatapad'),
};

export const DatapadOpened: Story = {
  parameters: at(),
  play: async (context) => {
    await openDatapad(context);
    await expectText(context, 'computer.encryptLocked');
  },
};

export const ReadOnlyDatapad: Story = {
  parameters: at({ isReadWrite: false }),
  play: async (context) => {
    await openDatapad(context);
    await expectText(context, 'datapadReader.readOnly');
  },
};

export const ProtectedDatapad: Story = {
  parameters: at({ isProtected: true }),
  play: async (context) => {
    await openDatapad(context);
    await expectText(context, 'computer.encryptLocked');
  },
};

export const EmptyDatapad: Story = {
  parameters: at({ items: [] }),
  play: async (context) => {
    await openDatapad(context);
    await expectText(context, 'datapadReader.empty');
  },
};

export const LevelOfAFile: Story = {
  parameters: at(),
  play: async (context) => {
    await choose(context, 'Day one');
    await expect(
      await page(context).findByLabelText(storyText(context, 'computer.newLevel')),
    ).toHaveValue('3');
  },
};

export const NoHigherLevel: Story = {
  parameters: at({ level: 3 }),
  play: async (context) => {
    await choose(context, datapadName);
    await expectText(context, 'computer.noHigherLevel');
  },
};

export const Minigame: Story = {
  parameters: at(),
  play: async (context) => {
    await choose(context, 'Reports');
    await press(context, 'computer.start');
    await expectText(context, 'encryption.minigame');
  },
};

export const Encrypted: Story = {
  parameters: at(),
  play: async (context) => {
    await encrypt(context);
    await expectText(context, 'encryption.complete');
  },
};

export const NoAnswer: Story = {
  parameters: at({}, { 'POST /to-encrypt/:id/items/:id/encryption': 'answerLost' }),
  play: async (context) => {
    await encrypt(context);
    await expectText(context, 'encryption.noAnswer');
  },
};

export const FilesAddedMeanwhile: Story = {
  parameters: at(
    {},
    {
      'POST /to-encrypt/:id/items/:id/encryption': failure(409, 'errors.encryptionContentGrew'),
    },
  ),
  play: async (context) => {
    await encrypt(context);
    await expectText(context, 'errors.encryptionContentGrew');
  },
};

export const ChangedMeanwhile: Story = {
  parameters: at(
    {},
    {
      'POST /to-encrypt/:id/items/:id/encryption': failure(409, 'errors.changedOnAnotherDevice'),
    },
  ),
  play: async (context) => {
    await encrypt(context);
    await expectText(context, 'computer.changedMeanwhile');
  },
};
