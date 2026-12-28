import type { Meta, StoryContext, StoryObj } from '@storybook/react-vite';
import { expect, fireEvent, userEvent, waitFor, within } from 'storybook/test';
import type { MessageKey } from '../../src/i18n/messages';
import type { FakeHackingChallengesScenario } from '../fakeApi/FakeApiScenario';
import { fakeHitKey } from '../fakeApi/fakeHackingChallenges';
import { HackingTargetPage, sampleTarget } from '../support/HackingTargetPage';
import { expectText, identifyCardStory, press } from '../support/identifyCardStory';
import { storyText } from '../support/playerStory';
import { scannerReading } from '../support/scannerReading';

const plugCode = 'K7M2-QX4P';

const meta = {
  title: 'Player/Hacking challenge',
  component: HackingTargetPage,
} satisfies Meta<typeof HackingTargetPage>;

export default meta;
type Story = StoryObj<typeof meta>;

function at(hackingChallenges: FakeHackingChallengesScenario = {}) {
  return identifyCardStory('target', [], { hackingChallenges });
}

async function openStart({ canvasElement }: StoryContext) {
  await userEvent.click(await within(canvasElement).findByRole('button', { name: 'Hack' }));
}

async function start(context: StoryContext) {
  await openStart(context);
  await press(context, 'hacking.startNow');
}

function plugField(context: StoryContext) {
  return within(context.canvasElement).findByLabelText(storyText(context, 'hacking.plugCode'));
}

function terminal(context: StoryContext) {
  return within(context.canvasElement).findByRole('group', {
    name: storyText(context, 'hacking.terminal'),
  });
}

/** Presses the hit key until the server has counted `hits`; it lets no keys in at the very start. */
async function makeHits(context: StoryContext, hits: number) {
  const game = await terminal(context);
  const progress = within(context.canvasElement).getByRole<HTMLProgressElement>('progressbar');
  for (let hit = 0; hit < hits; hit += 1) {
    await fireEvent.keyDown(game, { key: fakeHitKey });
  }
  await waitFor(() => expect(progress.value).toBe(hits), { timeout: 5_000 });
}

/** The end takes the focus, once it shows. */
async function expectEnd(context: StoryContext, word: MessageKey) {
  await waitFor(
    () =>
      expect(
        within(context.canvasElement).getByRole('heading', { name: storyText(context, word) }),
      ).toHaveFocus(),
    { timeout: 5_000 },
  );
}

export const StartPanel: Story = {
  parameters: at(),
  play: async (context) => {
    await openStart(context);
    await waitFor(async () => expect(await plugField(context)).toHaveFocus());
  },
};

export const StartPanelWithoutPlugField: Story = {
  args: { target: { ...sampleTarget, takesPlug: false } },
  parameters: at(),
  play: async (context) => {
    await openStart(context);
    await expectText(context, 'hacking.startNow');
  },
};

export const LevelShownToHackers: Story = {
  args: { target: { ...sampleTarget, level: 4 } },
  parameters: at(),
  play: async (context) => {
    await openStart(context);
    await expectText(context, 'hacking.level');
  },
};

export const PlugScanner: Story = {
  args: { scanner: scannerReading(null) },
  parameters: at(),
  play: async (context) => {
    await openStart(context);
    await press(context, 'hacking.scanPlug');
    await expectText(context, 'scanner.stopCamera');
  },
};

export const PlugScanned: Story = {
  args: { scanner: scannerReading(plugCode) },
  parameters: at({ plugs: { [plugCode]: 'works' } }),
  play: async (context) => {
    await openStart(context);
    await press(context, 'hacking.scanPlug');
    await waitFor(async () => expect(await plugField(context)).toHaveValue(plugCode));
  },
};

export const PlugRefused: Story = {
  parameters: at({ plugs: { [plugCode]: 'errors.plugExhausted' } }),
  play: async (context) => {
    await openStart(context);
    await userEvent.type(await plugField(context), plugCode);
    await press(context, 'hacking.startNow');
    await expectText(context, 'errors.plugExhausted');
  },
};

export const Cooldown: Story = {
  parameters: at({ startsInCooldown: 150 }),
  play: async (context) => {
    await start(context);
    await waitFor(async () =>
      expect(await within(context.canvasElement).findByRole('timer')).toHaveFocus(),
    );
  },
};

export const Playing: Story = {
  parameters: at({ requiredHits: 8 }),
  play: async (context) => {
    await start(context);
    await makeHits(context, 3);
    await expect(await terminal(context)).toHaveFocus();
  },
};

export const WithKeypad: Story = {
  parameters: at(),
  play: async (context) => {
    await start(context);
    await press(context, 'hacking.showKeypad');
    await expectText(context, 'hacking.hideKeypad');
  },
};

export const WeakSignal: Story = {
  parameters: at({ keysPending: true }),
  play: async (context) => {
    await start(context);
    await fireEvent.keyDown(await terminal(context), { key: fakeHitKey });
    await waitFor(() => expectText(context, 'hacking.weakSignal'), { timeout: 6_000 });
  },
};

export const GivingUp: Story = {
  parameters: at(),
  play: async (context) => {
    await start(context);
    await press(context, 'hacking.giveUp');
    await expectText(context, 'hacking.leaveQuestion');
  },
};

/**
 * Leaving the page would lose the text behind the game too, so that is asked about next. Before the game runs, only the
 * text is asked about, so the story waits for the terminal.
 */
export const GivenUpInFrontOfUnsavedText: Story = {
  args: { hasNote: true },
  parameters: at(),
  play: async (context) => {
    await userEvent.type(await within(context.canvasElement).findByLabelText('Note'), 'Ask Vex');
    await start(context);
    await terminal(context);
    await userEvent.click(
      await within(context.canvasElement).findByRole('link', {
        name: storyText(context, 'about.title'),
      }),
    );
    const question = await within(context.canvasElement).findByRole('dialog', {
      name: storyText(context, 'hacking.leaveQuestion'),
    });
    await userEvent.click(
      within(question).getByRole('button', { name: storyText(context, 'hacking.giveUp') }),
    );
    await expectText(context, 'unsaved.question');
  },
};

export const KeptPlaying: Story = {
  parameters: at(),
  play: async (context) => {
    await start(context);
    await press(context, 'hacking.giveUp');
    await press(context, 'hacking.keepPlaying');
    await waitFor(async () => expect(await terminal(context)).toHaveFocus());
  },
};

export const Success: Story = {
  parameters: at({ plugs: { [plugCode]: 'guarantee' } }),
  play: async (context) => {
    await openStart(context);
    await userEvent.type(await plugField(context), plugCode);
    await press(context, 'hacking.startNow');
    await expectEnd(context, 'hacking.complete');
  },
};

export const Failure: Story = {
  parameters: at({ secondsLeft: 1, cooldownSeconds: 150 }),
  play: async (context) => {
    await start(context);
    await expectEnd(context, 'hacking.denied');
  },
};

/** The end takes the focus once the question in front of it has gone. */
export const FailureBehindQuestion: Story = {
  parameters: at({ secondsLeft: 2, cooldownSeconds: 150 }),
  play: async (context) => {
    await start(context);
    await press(context, 'hacking.giveUp');
    await expectText(context, 'hacking.leaveQuestion');
    await expectEnd(context, 'hacking.denied');
  },
};

export const TargetChanged: Story = {
  parameters: at({ plugs: { [plugCode]: 'guarantee' }, targetChanges: true }),
  play: async (context) => {
    await openStart(context);
    await userEvent.type(await plugField(context), plugCode);
    await press(context, 'hacking.startNow');
    await expectText(context, 'errors.challengeTargetChanged');
  },
};

export const StillRunning: Story = {
  parameters: at({ running: { target: sampleTarget.kind, targetId: sampleTarget.id } }),
  play: (context) => expectText(context, 'hacking.continue'),
};

/** The terminal keeps the focus also when the panel has only then finished opening. */
export const Continued: Story = {
  parameters: at({ running: { target: sampleTarget.kind, targetId: sampleTarget.id } }),
  play: async (context) => {
    await press(context, 'hacking.continue');
    const game = await terminal(context);
    await new Promise((resolve) => setTimeout(resolve, 1_000));
    await expect(game).toHaveFocus();
  },
};
