import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, fireEvent, userEvent, waitFor, within } from 'storybook/test';
import { ComputerPage } from '../../src/computer/ComputerPage';
import type { FakeApiScenario, FakeHackingChallengesScenario } from '../fakeApi/FakeApiScenario';
import { failure } from '../fakeApi/FakeApiScenario';
import {
  datapadFile,
  datapadFolder,
  datapadsFeature,
  sampleDatapad,
  type FakeDatapad,
} from '../fakeApi/fakeDatapads';
import { computerFeature, type ComputerSkill } from '../fakeApi/fakeEncryption';
import { fakeHitKey } from '../fakeApi/fakeHackingChallenges';
import { expectText, identifyCardStory, press } from '../support/identifyCardStory';
import { storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Computer/Hack a datapad',
  component: ComputerPage,
} satisfies Meta<typeof ComputerPage>;

export default meta;
type Story = StoryObj<typeof meta>;

const datapadName = "Captain's log";

const items = [
  datapadFolder(),
  datapadFolder({ itemId: 'folder-vault', name: 'Vault', isLocked: true }),
  datapadFile({ parentFolderId: 'folder-vault', itemId: 'file-codes', name: 'Door codes' }),
  datapadFile({ itemId: 'file-orders', name: 'Sealed orders', isLocked: true }),
  datapadFile(),
];

function at(
  datapad: Partial<FakeDatapad> = {},
  hackingChallenges: FakeHackingChallengesScenario = {},
  { skills = ['hacking'], ...scenario }: FakeApiScenario & Skills = {},
) {
  return identifyCardStory('computer', [datapadsFeature, computerFeature], {
    encryption: { skills },
    datapads: { stored: [sampleDatapad({ items, ...datapad })] },
    hackingChallenges: { requiredHits: 3, ...hackingChallenges },
    ...scenario,
  });
}

interface Skills {
  readonly skills?: readonly ComputerSkill[];
}

function page(context: StoryContext) {
  return within(context.canvasElement.ownerDocument.body);
}

async function openDatapad(context: StoryContext, code = 'LOG123') {
  await press(context, 'networkSignIn.typeCode');
  await userEvent.type(
    await page(context).findByLabelText(storyText(context, 'datapads.accessCode')),
    code,
  );
  await press(context, 'datapadReader.open');
}

function padlock(context: StoryContext, name: string) {
  return page(context).findByRole('button', {
    name: storyText(context, 'computer.hackItem').replace('{0}', name),
  });
}

/** Wins the challenge that a padlock starts, and closes its panel. */
async function hack(context: StoryContext, name: string) {
  await userEvent.click(await padlock(context, name));
  await press(context, 'hacking.startNow');
  const terminal = await page(context).findByRole('group', {
    name: storyText(context, 'hacking.terminal'),
  });
  for (let hit = 0; hit < 3; hit += 1) {
    await fireEvent.keyDown(terminal, { key: fakeHitKey });
  }
  await page(context).findByRole(
    'heading',
    { name: storyText(context, 'hacking.complete') },
    { timeout: 5_000 },
  );
  await press(context, 'common.close');
}

export const Ready: Story = {
  parameters: at(),
  play: (context) => expectText(context, 'computer.hackDatapad'),
};

/** A character with both skills sees every section. */
export const BesideEncryptionRequests: Story = {
  parameters: at({}, {}, { skills: ['cybersecurity', 'hacking'] }),
  play: async (context) => {
    await expectText(context, 'computer.encryptionRequests');
    await expectText(context, 'computer.encryptDatapad');
    await expectText(context, 'computer.hackDatapad');
  },
};

export const NotRecognized: Story = {
  parameters: at(),
  play: async (context) => {
    await openDatapad(context, 'NOTHERE');
    await expectText(context, 'errors.codeNotRecognized');
  },
};

export const ProtectedDatapad: Story = {
  parameters: at({ isProtected: true }),
  play: async (context) => {
    await openDatapad(context);
    await expect(await padlock(context, datapadName)).toBeVisible();
  },
};

export const Padlocks: Story = {
  parameters: at(),
  play: async (context) => {
    await openDatapad(context);
    await expect(await padlock(context, 'Vault')).toBeVisible();
    await expect(await padlock(context, 'Sealed orders')).toBeVisible();
  },
};

/** With **Show levels to hackers** on. */
export const PadlocksWithLevels: Story = {
  parameters: at({
    items: items.map((item) => (item.isLocked ? { ...item, level: 4 } : item)),
  }),
  play: async (context) => {
    await openDatapad(context);
    await expect(await padlock(context, 'Vault')).toHaveAccessibleDescription(
      new RegExp(storyText(context, 'encryption.lockLevel').replace('{0}', '4')),
    );
  },
};

export const EmptyDatapad: Story = {
  parameters: at({ items: [] }),
  play: async (context) => {
    await openDatapad(context);
    await expectText(context, 'datapadReader.empty');
  },
};

export const StartOfAChallenge: Story = {
  parameters: at(),
  play: async (context) => {
    await openDatapad(context);
    await userEvent.click(await padlock(context, 'Vault'));
    await expectText(context, 'hacking.startNow');
  },
};

export const DatapadOpened: Story = {
  parameters: at({ isProtected: true }),
  play: async (context) => {
    await openDatapad(context);
    await hack(context, datapadName);
    await expect(await page(context).findByRole('list', { name: datapadName })).toBeVisible();
  },
};

/** The folder is unfolded, with its files to read on the Datapads screen. */
export const FolderOpened: Story = {
  parameters: at(),
  play: async (context) => {
    await openDatapad(context);
    await hack(context, 'Vault');
    await waitFor(async () =>
      expect(
        await page(context).findByRole('button', {
          name: storyText(context, 'computer.readItemInDatapads').replace('{0}', 'Door codes'),
        }),
      ).toBeVisible(),
    );
  },
};

export const StillRunning: Story = {
  parameters: at({}, { running: { target: 'datapadFolder', targetId: 'folder-vault' } }),
  play: async (context) => {
    await openDatapad(context);
    await expect(
      await page(context).findByText(
        storyText(context, 'hacking.stillRunning').replace('{0}', 'Vault'),
      ),
    ).toBeVisible();
  },
};

export const NoLongerWorks: Story = {
  parameters: at(
    {},
    {},
    {
      datapads: {
        stored: [sampleDatapad({ items })],
        interruptions: {
          'GET /computer/openings/:id': failure(410, 'errors.datapadNoLongerWorks'),
        },
      },
    },
  ),
  play: async (context) => {
    await openDatapad(context);
    await hack(context, 'Vault');
    await expectText(context, 'errors.datapadNoLongerWorks');
  },
};
