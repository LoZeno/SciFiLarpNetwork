import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, fireEvent, userEvent, within } from 'storybook/test';
import type { BreachFinding } from '../../src/breachAlerts/breachAlerts';
import { ComputerPage } from '../../src/computer/ComputerPage';
import { failure, type FakeHackingChallengesScenario } from '../fakeApi/FakeApiScenario';
import {
  breachAlert,
  breachAlertsFeature,
  finding,
  remoteAlert,
  type FakeBreachAlert,
} from '../fakeApi/fakeBreachAlerts';
import { computerFeature } from '../fakeApi/fakeEncryption';
import { fakeHitKey } from '../fakeApi/fakeHackingChallenges';
import { expectText, identifyCardStory, press } from '../support/identifyCardStory';
import { storyText } from '../support/playerStory';

const meta = {
  title: 'Player/Computer/Breach alerts',
  component: ComputerPage,
} satisfies Meta<typeof ComputerPage>;

export default meta;
type Story = StoryObj<typeof meta>;

function at(
  stored: readonly FakeBreachAlert[],
  hackingChallenges: FakeHackingChallengesScenario = {},
) {
  return identifyCardStory('computer', [computerFeature, breachAlertsFeature], {
    encryption: { skills: ['cybersecurity'] },
    breachAlerts: { stored },
    hackingChallenges: { requiredHits: 3, ...hackingChallenges },
  });
}

const earlier = breachAlert({
  alertId: 'alert-0',
  terminalName: 'Bridge',
  raisedAtUtc: '2026-06-01T09:05:00Z',
  isNew: false,
  findings: [
    finding({
      actions: [
        { action: 'opened', lastAtUtc: '2026-06-01T09:01:00Z' },
        { action: 'copied', lastAtUtc: '2026-06-01T09:02:00Z' },
      ],
    }),
    finding({ target: 'storage', nodeLabel: null, name: '#raven@public' }),
  ],
});

/** A finding of each kind, as the server names it. */
const findings: Readonly<Record<string, Partial<BreachFinding>>> = {
  inbox: { target: 'inbox', nodeLabel: null, name: '#raven@public' },
  storage: { target: 'storage', nodeLabel: null, name: '#raven@public' },
  message: {
    target: 'message',
    name: '← #vex@public · 2026-06-01 08:40',
    actions: [
      { action: 'opened', lastAtUtc: '2026-06-01T10:20:00Z' },
      { action: 'attachmentCopied', lastAtUtc: '2026-06-01T10:21:00Z' },
    ],
  },
  folder: { target: 'personalFolder', name: 'Cargo lists' },
  file: {
    actions: [
      { action: 'opened', lastAtUtc: '2026-06-01T10:20:00Z' },
      { action: 'copied', lastAtUtc: '2026-06-01T10:21:00Z' },
    ],
  },
  story: {
    target: 'newsStory',
    nodeLabel: null,
    name: 'The fleet comes home',
    actions: [{ action: 'changed', lastAtUtc: '2026-06-01T10:25:00Z' }],
  },
  plantedStory: {
    target: 'plantedStory',
    nodeLabel: null,
    name: 'The harbour is closed',
    actions: [{ action: 'planted', lastAtUtc: '2026-06-01T10:25:00Z' }],
  },
};

function found(kind: string): Story {
  const shown = finding(findings[kind]);
  return {
    parameters: at([breachAlert({ isNew: false, findings: [shown] })]),
    play: async (context) => {
      await expect(await within(context.canvasElement).findByText(shown.name)).toBeVisible();
    },
  };
}

function page(context: StoryContext) {
  return within(context.canvasElement.ownerDocument.body);
}

async function win(context: StoryContext) {
  await press(context, 'hacking.startNow');
  const terminal = await page(context).findByRole('group', {
    name: storyText(context, 'hacking.terminal'),
  });
  for (let hit = 0; hit < 3; hit += 1) {
    await fireEvent.keyDown(terminal, { key: fakeHitKey });
  }
}

async function winAndClose(context: StoryContext) {
  await win(context);
  await page(context).findByRole(
    'heading',
    { name: storyText(context, 'breachAlerts.trackSucceeded') },
    { timeout: 5_000 },
  );
  await press(context, 'common.close');
}

export const List: Story = {
  parameters: at([breachAlert(), earlier]),
  play: (context) => expectText(context, 'breachAlerts.isNew'),
};

export const NoAlerts: Story = {
  parameters: at([]),
  play: (context) => expectText(context, 'breachAlerts.none'),
};

export const RemoteBreach: Story = {
  parameters: at([remoteAlert()]),
  play: (context) => expectText(context, 'breachAlerts.trackOrigin'),
};

export const LongNames: Story = {
  parameters: at([
    breachAlert({
      terminalName:
        'Outer-Rim-Harbour-Authority-and-Free-Traders-Exchange-Loading-Dock-Terminal-14',
      findings: [
        finding({
          nodeLabel: '#outer-rim-harbour-authority-and-free-traders-exchange@public',
          name: 'Inventory-of-the-goods-that-came-in-from-the-outer-rim-between-March-and-June',
        }),
      ],
    }),
  ]),
  play: (context) => expectText(context, 'breachAlerts.found'),
};

export const FoundInbox = found('inbox');
export const FoundStorage = found('storage');
export const FoundMessage = found('message');
export const FoundFolder = found('folder');
export const FoundFile = found('file');
export const FoundStory = found('story');
export const FoundPlantedStory = found('plantedStory');

export const TrackingWon: Story = {
  parameters: at([breachAlert({ traces: [finding(findings.file)] })]),
  play: async (context) => {
    await press(context, 'breachAlerts.track');
    await winAndClose(context);
    await expect(await within(context.canvasElement).findByText('Dock codes')).toBeVisible();
  },
};

export const OriginFound: Story = {
  parameters: at([remoteAlert()]),
  play: async (context) => {
    await press(context, 'breachAlerts.trackOrigin');
    await winAndClose(context);
    await expect(await within(context.canvasElement).findByText(/Hangar 7/)).toBeVisible();
  },
};

export const NothingLeft: Story = {
  parameters: at([breachAlert()], {
    interruptions: { POST: failure(409, 'errors.nothingToTrack') },
  }),
  play: async (context) => {
    await press(context, 'breachAlerts.track');
    await press(context, 'hacking.startNow');
    await expectText(context, 'errors.nothingToTrack');
  },
};

/** A colleague found the last thing while this character was playing. */
export const NothingLeftAfterTheGame: Story = {
  parameters: at([breachAlert()], {
    interruptions: { 'POST /:id/keys': failure(409, 'errors.nothingToTrack') },
  }),
  play: async (context) => {
    await press(context, 'breachAlerts.track');
    await win(context);
    await expectText(context, 'errors.nothingToTrack');
  },
};

export const TrackingLost: Story = {
  parameters: at([breachAlert({ alertId: 'alert-2', terminalName: 'Bridge' }), breachAlert()]),
  play: async (context) => {
    const [first] = await page(context).findAllByRole('button', {
      name: storyText(context, 'breachAlerts.track'),
    });
    await userEvent.click(first!);
    await press(context, 'hacking.startNow');
    await press(context, 'hacking.giveUp');
    const question = await page(context).findByText(storyText(context, 'hacking.leaveQuestion'));
    await userEvent.click(
      within(question.closest<HTMLElement>('[role="dialog"], [role="alertdialog"]')!).getByRole(
        'button',
        { name: storyText(context, 'hacking.giveUp') },
      ),
    );
    await page(context).findByRole('heading', {
      name: storyText(context, 'breachAlerts.trackFailed'),
    });
    await press(context, 'common.close');
    await expect(await within(context.canvasElement).findAllByRole('timer')).toHaveLength(2);
  },
};
