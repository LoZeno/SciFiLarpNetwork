import type { Meta, StoryObj } from '@storybook/react-vite';
import { expect, within } from 'storybook/test';
import { RemoteHackingPage } from '../../src/breaches/RemoteHackingPage';
import { failure, type FakeBreachesScenario } from '../fakeApi/FakeApiScenario';
import { computerFeature } from '../fakeApi/fakeEncryption';
import { expectText, identifyCardStory, press } from '../support/identifyCardStory';

const meta = {
  title: 'Player/Remote hacking',
  component: RemoteHackingPage,
} satisfies Meta<typeof RemoteHackingPage>;

export default meta;
type Story = StoryObj<typeof meta>;

const enemyNet = { networkId: 'enemy', name: 'Enemy Net' };
const computerPath = '/networks/public/computer';

function at(breaches: FakeBreachesScenario = {}) {
  return identifyCardStory('remote-hacking', [computerFeature], {
    encryption: { skills: ['hacking', 'remoteHacking'] },
    breaches: { remoteNetworks: [enemyNet], remoteSession: enemyNet.networkId, ...breaches },
  });
}

/** The look and the name are those of the breached network, not of the one the hacker is signed in to. */
export const Breached: Story = {
  parameters: at({
    nodes: [
      { nodeId: 'inbox-rook', kind: 'inbox', label: 'rook@enemy' },
      { nodeId: 'storage-vex', kind: 'storage', label: 'vex@enemy', level: 3 },
    ],
  }),
  play: (context) => expectText(context, 'breach.leave'),
};

/** **Leave** goes to the Computer screen, and the hacker stays signed in. */
export const Leave: Story = {
  parameters: at(),
  play: async (context) => {
    await press(context, 'breach.leave');
    await expect(await within(context.canvasElement).findByText(computerPath)).toBeVisible();
  },
};

/** **Back** goes to the Computer screen, because this screen has no Navigation pane. */
export const NotLoaded: Story = {
  parameters: at({
    interruptions: { 'GET /hacking-session': failure(500, 'errors.requestFailed') },
  }),
  play: async (context) => {
    await expectText(context, 'errors.requestFailed');
    await press(context, 'common.back');
    await expect(await within(context.canvasElement).findByText(computerPath)).toBeVisible();
  },
};
