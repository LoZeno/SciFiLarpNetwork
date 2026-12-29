import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, fireEvent, userEvent, waitFor, within } from 'storybook/test';
import { HackingAccessPage } from '../../src/breaches/HackingAccessPage';
import type { MessageKey } from '../../src/i18n/messages';
import {
  hackingAccessPath,
  networkSelectionPath,
  networkSignInPath,
} from '../../src/networks/deviceNetworks';
import type {
  FakeBreachesScenario,
  FakeHackingChallengesScenario,
  FakeNetwork,
} from '../fakeApi/FakeApiScenario';
import { fakeHitKey } from '../fakeApi/fakeHackingChallenges';
import { BreachTestPlace } from '../support/BreachTestPlace';
import { expectText, press } from '../support/identifyCardStory';
import { playerStory, storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Hacking access',
  component: HackingAccessPage,
} satisfies Meta<typeof HackingAccessPage>;

export default meta;
type Story = StoryObj<typeof meta>;

const enemyNet: FakeNetwork = { code: 'enemy', name: 'Enemy Net' };
const datapadName = "Captain's log";
const identified = { networkId: enemyNet.code };
const breached = { networkId: enemyNet.code, isBreached: true };

function at(
  breaches: FakeBreachesScenario = {},
  hackingChallenges: FakeHackingChallengesScenario = {},
) {
  return playerStory({
    route: {
      path: `${networkSelectionPath}/:code/hacking-access`,
      url: hackingAccessPath(enemyNet.code),
    },
    fakeApi: {
      device: [enemyNet],
      breaches: { datapads: { 'PAD-7': datapadName }, ...breaches },
      hackingChallenges: { requiredHits: 3, ...hackingChallenges },
    },
  });
}

function page({ canvasElement }: StoryContext) {
  return within(canvasElement);
}

async function typeInto(context: StoryContext, field: MessageKey, text: string) {
  await userEvent.type(await page(context).findByLabelText(storyText(context, field)), text);
}

async function identify(context: StoryContext) {
  await press(context, 'networkSignIn.typeCode');
  await typeInto(context, 'networkSignIn.accessCode', 'QX7-41P');
  await press(context, 'breach.connect');
}

async function chooseDatapad(context: StoryContext, code: string) {
  await press(context, 'networkSignIn.typeCode');
  await typeInto(context, 'breach.datapadCode', code);
  await press(context, 'breach.chooseDatapad');
}

async function startChallenge(context: StoryContext) {
  await press(context, 'hacking.startChallenge');
  await press(context, 'hacking.startNow');
  return page(context).findByRole('group', { name: storyText(context, 'hacking.terminal') });
}

async function expectSignInScreen(context: StoryContext) {
  await expect(
    await page(context).findByText(networkSignInPath(enemyNet.code), { selector: 'code' }),
  ).toBeVisible();
}

function refused(status: number, code: MessageKey): Story {
  return {
    parameters: at({ interruptions: { 'POST /hacking-access': { status, code } } }),
    play: async (context) => {
      await identify(context);
      await expect(await page(context).findByRole('alert')).toHaveTextContent(
        `${storyText(context, 'networkSignIn.refused')}${storyText(context, code)}`,
      );
    },
  };
}

export const Identification: Story = {
  parameters: at(),
  play: async (context) => {
    await expectText(context, 'networkSignIn.scan');
    await expectText(context, 'networkSignIn.typeCode');
    await expectText(context, 'networkSignIn.usePassword');
  },
};

export const Connecting: Story = {
  parameters: at({ accessPending: true }),
  play: async (context) => {
    await identify(context);
    await expect(
      page(context).getByRole('button', { name: storyText(context, 'breach.connect') }),
    ).toBeDisabled();
  },
};

export const NotRecognised = refused(401, 'errors.signInNotRecognised');
export const HackingNotAllowed = refused(403, 'errors.hackingNotAllowed');

export const ProtectedNetwork: Story = {
  parameters: at(),
  play: async (context) => {
    await identify(context);
    await expectText(context, 'breach.protected');
  },
};

export const StartPanel: Story = {
  parameters: at({ session: identified }),
  play: async (context) => {
    await press(context, 'hacking.startChallenge');
    await expectText(context, 'hacking.startNow');
  },
};

export const StartPanelWithLevel: Story = {
  parameters: at({ session: identified, level: 3, showsLevels: true }),
  play: async (context) => {
    await press(context, 'hacking.startChallenge');
    await expectText(context, 'hacking.level');
  },
};

export const Playing: Story = {
  parameters: at({ session: identified }),
  play: async (context) => {
    await expect(await startChallenge(context)).toBeVisible();
  },
};

export const LeavingDuringChallenge: Story = {
  parameters: at({ session: identified }),
  play: async (context) => {
    await startChallenge(context);
    await press(context, 'breach.leave');
    await expectText(context, 'hacking.leaveQuestion');
  },
};

export const Cooldown: Story = {
  parameters: at({ session: identified }, { startsInCooldown: 300 }),
  play: async (context) => {
    await press(context, 'hacking.startChallenge');
    await press(context, 'hacking.startNow');
    await expect(await page(context).findByRole('timer')).toBeVisible();
  },
};

export const ChallengeStillRunning: Story = {
  parameters: at(
    { session: identified },
    { running: { target: 'network', targetId: enemyNet.code } },
  ),
  play: (context) => expectText(context, 'hacking.continue'),
};

export const Won: Story = {
  parameters: at({ session: identified }),
  play: async (context) => {
    const terminal = await startChallenge(context);
    for (let hit = 0; hit < 3; hit += 1) {
      await fireEvent.keyDown(terminal, { key: fakeHitKey });
    }
    await page(context).findByRole(
      'heading',
      { name: storyText(context, 'hacking.complete') },
      { timeout: 5_000 },
    );
    await press(context, 'common.close');
    await waitFor(() =>
      expect(
        page(context).getByRole('heading', { name: storyText(context, 'breach.nodes') }),
      ).toBeVisible(),
    );
  },
};

export const WithoutProtection: Story = {
  parameters: at({ level: 0 }),
  play: async (context) => {
    await identify(context);
    await expectText(context, 'breach.nodes');
  },
};

export const Breached: Story = {
  parameters: at({ session: breached }),
  play: async (context) => {
    await expectText(context, 'breach.news');
    await expectText(context, 'breach.nodes');
    await expectText(context, 'breach.datapadForCopies');
  },
};

export const BreachLoadFailed: Story = {
  parameters: at({
    session: breached,
    interruptions: { 'GET /breach': { status: 500, code: 'errors.requestFailed' } },
  }),
  play: (context) => expectText(context, 'errors.requestFailed'),
};

export const DatapadChosen: Story = {
  parameters: at({ session: breached }),
  play: async (context) => {
    await chooseDatapad(context, 'PAD-7');
    await expect(await page(context).findByText(datapadName)).toBeVisible();
  },
};

export const DatapadRefused: Story = {
  parameters: at({
    session: breached,
    datapads: { 'PAD-9': 'errors.datapadEncrypted' },
  }),
  play: async (context) => {
    await chooseDatapad(context, 'PAD-9');
    await expectText(context, 'errors.datapadEncrypted');
  },
};

/** What later features bring is not there yet, so a made-up place stands in for a form. */
export const LeavingUnsavedText: Story = {
  args: { places: (place) => <BreachTestPlace {...place} /> },
  parameters: at({ session: breached }),
  play: async (context) => {
    await userEvent.type(await page(context).findByLabelText('Note'), 'Draft');
    await press(context, 'breach.leave');
    await expectText(context, 'unsaved.question');
  },
};

export const Left: Story = {
  parameters: at({ session: breached }),
  play: async (context) => {
    await expectText(context, 'breach.nodes');
    await press(context, 'breach.leave');
    await expectSignInScreen(context);
  },
};

export const ConnectionClosed: Story = {
  parameters: at({
    session: breached,
    interruptions: { 'POST /breach/datapad': { status: 401, code: 'errors.breachEnded' } },
  }),
  play: async (context) => {
    await chooseDatapad(context, 'PAD-7');
    await expectText(context, 'errors.breachEnded');
  },
};
