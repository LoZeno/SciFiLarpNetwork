import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, userEvent, within } from 'storybook/test';
import { ComputerPage } from '../../src/computer/ComputerPage';
import type { MessageKey } from '../../src/i18n/messages';
import {
  failure,
  type FakeBreachesScenario,
  type FakeHackingChallengesScenario,
} from '../fakeApi/FakeApiScenario';
import { computerFeature } from '../fakeApi/fakeEncryption';
import { expectText, identifyCardStory, press } from '../support/identifyCardStory';
import { storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Computer/Remote hacking',
  component: ComputerPage,
} satisfies Meta<typeof ComputerPage>;

export default meta;
type Story = StoryObj<typeof meta>;

const enemyNet = { networkId: 'enemy', name: 'Enemy Net', level: 4 };

function at(
  breaches: FakeBreachesScenario = {},
  hackingChallenges: FakeHackingChallengesScenario = {},
) {
  return identifyCardStory('computer', [computerFeature], {
    encryption: { skills: ['hacking', 'remoteHacking'] },
    breaches: {
      remoteNetworks: [enemyNet, { networkId: 'vault', name: 'Vault Net', level: 2 }],
      ...breaches,
    },
    hackingChallenges: { requiredHits: 3, ...hackingChallenges },
  });
}

function namedButton(context: StoryContext, key: MessageKey) {
  return within(context.canvasElement).findByRole('button', {
    name: storyText(context, key).replace('{0}', enemyNet.name),
  });
}

export const Networks: Story = {
  parameters: at(),
  play: async (context) => expect(await namedButton(context, 'computer.hackNetwork')).toBeVisible(),
};

export const NoBridge: Story = {
  parameters: at({ remoteNetworks: [] }),
  play: (context) => expectText(context, 'computer.noBridge'),
};

/** With **Show levels to hackers** on. */
export const StartOfAChallenge: Story = {
  parameters: at({ showsLevels: true }),
  play: async (context) => {
    await userEvent.click(await namedButton(context, 'computer.hackNetwork'));
    await expect(
      await within(context.canvasElement.ownerDocument.body).findByRole('button', {
        name: storyText(context, 'hacking.startNow'),
      }),
    ).toBeVisible();
  },
};

/** The breach goes on while the hacker looks at another page of their own network. */
export const BreachStillOpen: Story = {
  parameters: at({ remoteSession: enemyNet.networkId }),
  play: async (context) =>
    expect(await namedButton(context, 'computer.returnToNetwork')).toBeVisible(),
};

export const StillRunning: Story = {
  parameters: at({}, { running: { target: 'network', targetId: enemyNet.networkId } }),
  play: async (context) =>
    expect(
      await within(context.canvasElement).findByText(
        storyText(context, 'hacking.stillRunning').replace('{0}', enemyNet.name),
      ),
    ).toBeVisible(),
};

export const ListNotLoaded: Story = {
  parameters: at({
    interruptions: { 'GET /computer/remote-networks': failure(500, 'errors.requestFailed') },
  }),
  play: async (context) => {
    await expectText(context, 'errors.requestFailed');
    await press(context, 'common.retry');
    await expect(await namedButton(context, 'computer.hackNetwork')).toBeVisible();
  },
};
